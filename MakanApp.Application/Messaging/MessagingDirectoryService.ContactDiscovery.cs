namespace MakanApp.Application.Messaging;

public sealed partial class MessagingDirectoryService
{
    public async Task<PeopleBatchResolveResult> ResolvePeopleBatchAsync(Guid userId,
        ResolvePeopleBatchCommand command, CancellationToken cancellationToken)
    {
        var batch = ContactDiscoveryBatch.Normalize(command);
        var profiles = await store.FindByPhonesForDiscoveryAsync(userId, batch.DeviceId, batch.PhoneNumbers, cancellationToken);
        var results = batch.Contacts.Select(item => new ContactDiscoveryItemResult(item.ClientContactId,
            item.PhoneNumbers.Select(phone => profiles.GetValueOrDefault(phone))
                .OfType<MessagingProfileStoreRecord>()
                .Where(record => record.UserId != userId && !record.HasEffectiveDirectBlock &&
                    MessagingPrivacyPolicy.Allows(record.PhoneNumberDiscoveryAudience, record.TargetHasSavedRequester))
                .DistinctBy(record => record.UserId).OrderBy(record => record.UserId)
                .Select(record =>
                {
                    var profile = MapProfile(userId, record, includePhoneNumber: false);
                    return new ContactAccountMatchResult(profile.UserId, profile.Username, profile.DisplayName,
                        profile.IsSavedContact, profile.CanStartDirect, profile.ProfilePhoto);
                }).ToArray(), item.InvalidPhoneCount)).ToArray();
        return new(results);
    }
}
