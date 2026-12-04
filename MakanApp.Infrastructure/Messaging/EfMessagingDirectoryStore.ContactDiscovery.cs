using MakanApp.Application.Messaging;
using MakanApp.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Messaging;

public sealed partial class EfMessagingDirectoryStore
{
    public async Task<IReadOnlyDictionary<string, MessagingProfileStoreRecord>> FindByPhonesForDiscoveryAsync(
        Guid requesterUserId, Guid deviceId, IReadOnlyCollection<string> normalizedPhoneNumbers, CancellationToken cancellationToken)
    {
        var consentId = await CurrentDiscoveryConsentAsync(requesterUserId, deviceId, cancellationToken)
            ?? throw DiscoveryConsentRequired();
        if (normalizedPhoneNumbers.Count == 0) return new Dictionary<string, MessagingProfileStoreRecord>();
        // حداکثر ۵۰۰ شمارهٔ canonical با Index موجود تطبیق می‌خورد؛ Query جدا برای هر مخاطب وجود ندارد.
        var phones = normalizedPhoneNumbers.Distinct(StringComparer.Ordinal).ToArray();
        var matches = await (
            from credential in dbContext.UserCredentials.AsNoTracking()
            join user in DiscoverableAccounts(requesterUserId) on credential.UserId equals user.Id
            where credential.Kind == CredentialKind.MobilePhone && phones.Contains(credential.NormalizedIdentifier) &&
                  user.Id != requesterUserId && user.ProfileCompletedAtUtc != null && user.PersonId != null
            select new { Phone = credential.NormalizedIdentifier, UserId = user.Id }).ToArrayAsync(cancellationToken);
        var profiles = await LoadProfilesAsync(requesterUserId, matches.Select(match => match.UserId), cancellationToken);
        // تغییر/لغو رضایت در طول خواندن، اجازهٔ بازگرداندن نتیجهٔ آماده‌شده را نمی‌دهد.
        if (await CurrentDiscoveryConsentAsync(requesterUserId, deviceId, cancellationToken) != consentId)
            throw DiscoveryConsentRequired();
        return matches.Where(match => profiles.ContainsKey(match.UserId))
            .ToDictionary(match => match.Phone, match => profiles[match.UserId], StringComparer.Ordinal);
    }

    private Task<Guid?> CurrentDiscoveryConsentAsync(Guid owner, Guid device, CancellationToken ct) =>
        dbContext.ContactSyncDevices.AsNoTracking().Where(item => item.OwnerUserId == owner &&
            item.DeviceId == device && item.SyncEnabled).Select(item => (Guid?)item.ConsentId).SingleOrDefaultAsync(ct);

    private static MessagingException DiscoveryConsentRequired() => new(AddressBookErrorCodes.ConsentRequired,
        "پیش از تطبیق مخاطبین، رضایت معتبر همین حساب و دستگاه را ثبت کنید.");
}
