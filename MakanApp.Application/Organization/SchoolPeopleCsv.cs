using System.Text;
using MakanApp.Application.Identity;
using MakanApp.Domain.Organization;
using Microsoft.VisualBasic.FileIO;

namespace MakanApp.Application.Organization;

public static class SchoolPeopleCsv
{
    private static readonly string[] Header = ["clientRowId", "firstName", "lastName", "phone", "role"];

    public static IReadOnlyList<SchoolImportRow> Read(ReadOnlySpan<byte> bytes)
    {
        string csv;
        try { csv = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF'); }
        catch (DecoderFallbackException) { throw InvalidFile(); }

        using var parser = new TextFieldParser(new StringReader(csv))
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        parser.SetDelimiters(",");
        var rows = new List<SchoolImportRow>();
        var rowIds = new HashSet<Guid>();
        var phones = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            if (parser.EndOfData || !Header.SequenceEqual(parser.ReadFields() ?? [], StringComparer.OrdinalIgnoreCase))
                throw InvalidFile();

            while (!parser.EndOfData)
            {
                if (rows.Count == SchoolPeopleImportService.MaximumRows)
                    throw new OrganizationException(SchoolImportErrorCodes.FileLimit, "CSV حداکثر ۵۰ ردیف داده دارد.");
                var fields = parser.ReadFields();
                if (fields?.Length != Header.Length) throw InvalidFile();
                var row = Validate(rows.Count + 2, fields);
                if (row.Error is null)
                {
                    if (rowIds.Contains(row.ClientRowId!.Value) || row.Phone is not null && phones.Contains(row.Phone))
                        row = row with { Error = SchoolImportErrorCodes.DuplicateRow };
                    else
                    {
                        rowIds.Add(row.ClientRowId.Value);
                        if (row.Phone is not null) phones.Add(row.Phone);
                    }
                }
                rows.Add(row);
            }
        }
        catch (MalformedLineException) { throw InvalidFile(); }
        return rows.Count == 0 ? throw InvalidFile() : rows;
    }

    private static SchoolImportRow Validate(int number, string[] fields)
    {
        var rowId = Guid.TryParseExact(fields[0], "D", out var id) && id != Guid.Empty ? (Guid?)id : null;
        var role = fields[4] switch
        {
            "Student" => OrganizationRole.Student,
            "Teacher" => OrganizationRole.Teacher,
            _ => (OrganizationRole?)null
        };
        var first = fields[1];
        var last = fields[2];
        if (!rowId.HasValue || !ValidName(first) || !ValidName(last))
            return new(number, rowId, string.Empty, string.Empty, null, role, SchoolImportErrorCodes.InvalidRow);
        if (!role.HasValue) return new(number, rowId, string.Empty, string.Empty, null, null, SchoolImportErrorCodes.InvalidRole);
        string? normalized = null;
        if (fields[3].Length != 0 && (fields[3].Length > 64 || !PhoneNumberNormalizer.TryNormalize(fields[3], out normalized)))
            return new(number, rowId, string.Empty, string.Empty, null, role, SchoolImportErrorCodes.InvalidPhone);
        return new(number, rowId, first, last, normalized, role, null);
    }

    private static bool ValidName(string value) =>
        value.Length is >= 1 and <= 100 && value[0] is not ('=' or '+' or '-' or '@') && !value.Any(char.IsControl);

    private static OrganizationException InvalidFile() =>
        new(SchoolImportErrorCodes.InvalidFile, "ساختار CSV یا UTF-8 معتبر نیست. از الگوی ورود گروهی استفاده کنید.");
}
