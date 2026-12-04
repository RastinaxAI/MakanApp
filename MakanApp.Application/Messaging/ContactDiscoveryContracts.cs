using MakanApp.Application.Identity;

namespace MakanApp.Application.Messaging;

public sealed record ContactDiscoveryItem(string ClientContactId, IReadOnlyCollection<string?> PhoneNumbers);
public sealed record ResolvePeopleBatchCommand(Guid DeviceId, IReadOnlyCollection<ContactDiscoveryItem> Contacts);
public sealed record ContactAccountMatchResult(Guid UserId, string Username, string DisplayName,
    bool IsSavedContact, bool CanStartDirect, ProfilePhotoResult? ProfilePhoto);
public sealed record ContactDiscoveryItemResult(string ClientContactId,
    IReadOnlyCollection<ContactAccountMatchResult> Matches, int InvalidPhoneCount);
public sealed record PeopleBatchResolveResult(IReadOnlyCollection<ContactDiscoveryItemResult> Results);

// این نوع فقط ورودی موقتِ تطبیق را اعتبارسنجی می‌کند؛ دفترچه، حساب یا رکورد دائمی جدید نیست.
public sealed class ContactDiscoveryBatch
{
    public const int MaximumContacts = 100;
    public const int RequestsPerMinute = 6;
    public const int MaximumPhonesPerContact = 5;
    public const int MaximumPhoneLength = 80;
    public const int MaximumClientContactIdLength = 100;
    public const int MaximumRequestBodyBytes = 64 * 1024;

    private ContactDiscoveryBatch(Guid deviceId, IReadOnlyList<NormalizedContactDiscoveryItem> contacts, string[] phones)
        => (DeviceId, Contacts, PhoneNumbers) = (deviceId, contacts, phones);

    public Guid DeviceId { get; }
    public IReadOnlyList<NormalizedContactDiscoveryItem> Contacts { get; }
    public IReadOnlyCollection<string> PhoneNumbers { get; }

    public static ContactDiscoveryBatch Normalize(ResolvePeopleBatchCommand command)
    {
        if (command.DeviceId == Guid.Empty || command.Contacts is null ||
            command.Contacts.Count is < 1 or > MaximumContacts) throw Invalid();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var allPhones = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<NormalizedContactDiscoveryItem>(command.Contacts.Count);
        foreach (var item in command.Contacts)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.ClientContactId) ||
                item.ClientContactId.Length > MaximumClientContactIdLength || item.ClientContactId.Any(char.IsControl) ||
                !ids.Add(item.ClientContactId) || item.PhoneNumbers is null ||
                item.PhoneNumbers.Count is < 1 or > MaximumPhonesPerContact) throw Invalid();
            var phones = new HashSet<string>(StringComparer.Ordinal);
            var invalid = 0;
            foreach (var value in item.PhoneNumbers)
            {
                if (value?.Length > MaximumPhoneLength || !PhoneNumberNormalizer.TryNormalize(value, out var phone))
                { invalid++; continue; }
                phones.Add(phone);
                allPhones.Add(phone);
            }
            items.Add(new(item.ClientContactId, phones.ToArray(), invalid));
        }
        return new(command.DeviceId, items, allPhones.ToArray());
    }

    private static MessagingException Invalid() => new(MessagingErrorCodes.PeopleResolveInvalid,
        "برای تطبیق، دستگاه دارای رضایت و ۱ تا ۱۰۰ مخاطب با شناسهٔ یکتا و ۱ تا ۵ شماره برای هر مخاطب لازم است.");
}

public sealed record NormalizedContactDiscoveryItem(string ClientContactId,
    IReadOnlyCollection<string> PhoneNumbers, int InvalidPhoneCount);
