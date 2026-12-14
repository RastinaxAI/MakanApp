using System.Security.Cryptography;
using MakanApp.Domain.Organization;

namespace MakanApp.Application.Organization;

public enum SchoolImportRowStatus
{
    Rejected = 1, ReadyForPerson, ReadyForInvitation, PersonCreated, InvitationCreated, AlreadyRegistered, InvitationPending
}

public sealed record SchoolImportRowResult(int RowNumber, Guid? ClientRowId, OrganizationRole? Role,
    SchoolImportRowStatus Status, string? Code = null, Guid? OrganizationPersonId = null, Guid? InvitationId = null);
public sealed record SchoolImportCapacity(int? StudentLimit, int? TeacherLimit, int StudentsUsed, int TeachersUsed);
public sealed record SchoolPeopleImportResult(Guid OrganizationId, Guid? ClientOperationId, bool Replayed,
    SchoolImportCapacity CapacityBefore, IReadOnlyList<SchoolImportRowResult> Rows);

public sealed record SchoolImportRow(int RowNumber, Guid? ClientRowId, string FirstName, string LastName,
    string? Phone, OrganizationRole? Role, string? Error);
public sealed record SchoolImportFile(string RequestHash, IReadOnlyList<SchoolImportRow> Rows);

public interface ISchoolPeopleImportStore
{
    Task<SchoolPeopleImportResult> PreviewAsync(AccessContext actor, SchoolImportFile file, CancellationToken ct);
    Task<SchoolPeopleImportResult> ExecuteAsync(AccessContext actor, SchoolImportFile file, Guid operationId, CancellationToken ct);
}

public static class SchoolImportErrorCodes
{
    public const string InvalidFile = "SCHOOL_IMPORT_INVALID_FILE";
    public const string FileLimit = "SCHOOL_IMPORT_FILE_LIMIT";
    public const string InvalidRow = "SCHOOL_IMPORT_INVALID_ROW";
    public const string InvalidRole = "SCHOOL_IMPORT_INVALID_ROLE";
    public const string DuplicateRow = "SCHOOL_IMPORT_DUPLICATE_ROW";
    public const string InvalidPhone = "SCHOOL_IMPORT_INVALID_PHONE";
    public const string CapacityReached = "SCHOOL_IMPORT_CAPACITY_REACHED";
    public const string OperationConflict = "SCHOOL_IMPORT_OPERATION_CONFLICT";
}

public sealed class SchoolPeopleImportService(SchoolManagementAccessResolver access, ISchoolPeopleImportStore store)
{
    public const int MaximumFileBytes = 64 * 1024;
    public const int MaximumRows = 50;
    public const int MaximumMultipartBytes = 80 * 1024;

    public async Task<SchoolPeopleImportResult> PreviewAsync(Guid userId, Guid sessionId, Stream file, CancellationToken ct)
    {
        var actor = await access.ResolveAsync(userId, sessionId, ct);
        return await store.PreviewAsync(actor, await ReadFileAsync(file, ct), ct);
    }

    public async Task<SchoolPeopleImportResult> ExecuteAsync(Guid userId, Guid sessionId, Stream file, Guid clientOperationId, CancellationToken ct)
    {
        var actor = await access.ResolveAsync(userId, sessionId, ct);
        if (clientOperationId == Guid.Empty)
            throw SchoolOnboardingValidation.Invalid("شناسهٔ عملیات ورود گروهی لازم است.");
        return await store.ExecuteAsync(actor, await ReadFileAsync(file, ct), clientOperationId, ct);
    }

    private static async Task<SchoolImportFile> ReadFileAsync(Stream file, CancellationToken ct)
    {
        var buffer = new byte[MaximumFileBytes + 1];
        var read = await file.ReadAtLeastAsync(buffer, buffer.Length, false, ct);
        if (read > MaximumFileBytes)
            throw new OrganizationException(SchoolImportErrorCodes.FileLimit, "اندازهٔ CSV بیش از ۶۴ کیبی‌بایت است.");
        return new(Convert.ToHexString(SHA256.HashData(buffer.AsSpan(0, read))), SchoolPeopleCsv.Read(buffer.AsSpan(0, read)));
    }
}
