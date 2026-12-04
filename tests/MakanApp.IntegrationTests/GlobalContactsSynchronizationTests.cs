using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Identity;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Messaging;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task DiscoveryThenExplicitSaveIsAccountPrivateAcrossTwoSessionsAndDeletionKeepsHistory()
    {
        using var owner = factory.CreateClient(); using var secondDevice = factory.CreateClient();
        using var peer = factory.CreateClient(); using var stranger = factory.CreateClient();
        owner.BaseAddress = new Uri("https://localhost");
        var a = await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer); await CreateMessagingUserAsync(stranger);
        var secondAuth = await SignInGlobalSessionAsync(secondDevice, a);
        Assert.Equal(a.UserId, secondAuth.User.Id);
        var device = Guid.NewGuid(); await GiveDiscoveryConsentAsync(owner, device);
        using var discovery = await ResolvePeopleBatchHttpAsync(owner, new(device, [new("local-id", [b.PhoneNumber])]));
        discovery.EnsureSuccessStatusCode();
        var target = Assert.Single(Assert.Single((await discovery.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results).Matches);
        var saves = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => owner.PostAsJsonAsync("/api/v1/contacts", new SaveUserContactCommand(target.UserId, "مخاطب انتخاب‌شده"), JsonOptions)));
        foreach (var response in saves) { using (response) response.EnsureSuccessStatusCode(); }
        Assert.Equal(1, await factory.CountUserContactsAsync(a.UserId, b.UserId));
        var saved = Assert.Single((await secondDevice.GetFromJsonAsync<UserContactPageResult>("/api/v1/contacts", JsonOptions))!.Items);
        Assert.Equal(b.UserId, saved.ContactUserId);
        Assert.Empty((await stranger.GetFromJsonAsync<UserContactPageResult>("/api/v1/contacts", JsonOptions))!.Items);
        using (var foreignEdit = await stranger.PatchAsJsonAsync($"/api/v1/contacts/{b.UserId}", new UpdateUserContactCommand("غیرمجاز", true, saved.Version), JsonOptions))
        { Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode); Assert.Equal(MessagingErrorCodes.ContactNotFound, await ReadProblemCodeAsync(foreignEdit)); }
        var updates = await Task.WhenAll(owner.PatchAsJsonAsync($"/api/v1/contacts/{b.UserId}", new UpdateUserContactCommand("وب", true, saved.Version), JsonOptions),
            secondDevice.PatchAsJsonAsync($"/api/v1/contacts/{b.UserId}", new UpdateUserContactCommand("موبایل", false, saved.Version), JsonOptions));
        try
        {
            Assert.Single(updates, response => response.IsSuccessStatusCode);
            var loser = Assert.Single(updates, response => !response.IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.PreconditionFailed, loser.StatusCode);
            Assert.Equal(MessagingErrorCodes.ContactConflict, await ReadProblemCodeAsync(loser));
        }
        finally { foreach (var response in updates) response.Dispose(); }
        var conversation = await StartDirectAndReadAsync(owner, b.UserId, ConversationScope.Personal);
        var receipt = await SendMessageAndReadAsync(owner, conversation.ConversationId, Guid.NewGuid(), "حفظ تاریخچه بعد از حذف مخاطب");
        using (var deletion = await owner.DeleteAsync($"/api/v1/contacts/{b.UserId}")) Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);
        using (var retry = await owner.DeleteAsync($"/api/v1/contacts/{b.UserId}")) Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode);
        Assert.Empty((await secondDevice.GetFromJsonAsync<UserContactPageResult>("/api/v1/contacts", JsonOptions))!.Items);
        var messages = (await secondDevice.GetFromJsonAsync<ConversationMessagePageResult>($"/api/v1/conversations/{conversation.ConversationId}/messages", JsonOptions))!;
        Assert.Equal(receipt.MessageId, Assert.Single(messages.Messages).MessageId);
    }

    [Fact]
    public async Task ExistingPrivatePhoneBookSyncReplaysAndDeliversTombstonesAcrossIndependentSessionsWithoutGrantingAccountRelations()
    {
        using var owner = factory.CreateClient(); using var secondDevice = factory.CreateClient(); using var stranger = factory.CreateClient();
        var a = await CreateMessagingUserAsync(owner); await CreateMessagingUserAsync(stranger);
        await SignInGlobalSessionAsync(secondDevice, a);
        var firstId = Guid.NewGuid(); var secondId = Guid.NewGuid(); var entryId = Guid.NewGuid();
        await GiveDiscoveryConsentAsync(owner, firstId); await GiveDiscoveryConsentAsync(secondDevice, secondId);
        var command = new ContactSyncCommand(firstId, Guid.NewGuid(), 1,
            [new(entryId, ContactMutationKind.Upsert, null, "نام خصوصی", ["+989121234567", "۰۹۱۲۱۲۳۴۵۶۷"], ContactNameOrigin.Manual)]);
        ContactSyncResult first;
        using (var sync = await owner.PostAsJsonAsync("/api/v1/address-book/sync", command, JsonOptions))
        { sync.EnsureSuccessStatusCode(); first = (await sync.Content.ReadFromJsonAsync<ContactSyncResult>(JsonOptions))!; }
        using (var retry = await owner.PostAsJsonAsync("/api/v1/address-book/sync", command, JsonOptions))
        {
            retry.EnsureSuccessStatusCode(); var repeated = (await retry.Content.ReadFromJsonAsync<ContactSyncResult>(JsonOptions))!;
            Assert.Equal(first.ServerVersion, repeated.ServerVersion); Assert.Equal(first.NextCursor, repeated.NextCursor);
        }
        var baseline = (await secondDevice.GetFromJsonAsync<ContactDeltaResult>($"/api/v1/address-book/delta?deviceId={secondId}&limit=1", JsonOptions))!;
        var entry = Assert.Single(baseline.Upserts); Assert.Equal(entryId, entry.EntryId); Assert.Single(entry.Phones); Assert.Null(entry.LinkedAccountUserId);
        Assert.Empty((await secondDevice.GetFromJsonAsync<UserContactPageResult>("/api/v1/contacts", JsonOptions))!.Items);
        await GiveDiscoveryConsentAsync(stranger, secondId);
        Assert.Empty((await stranger.GetFromJsonAsync<ContactDeltaResult>($"/api/v1/address-book/delta?deviceId={secondId}", JsonOptions))!.Upserts);
        var delete = new ContactSyncCommand(firstId, Guid.NewGuid(), 2, [new(entryId, ContactMutationKind.Delete, entry.ServerVersion)]);
        using (var removal = await owner.PostAsJsonAsync("/api/v1/address-book/sync", delete, JsonOptions)) removal.EnsureSuccessStatusCode();
        var delta = (await secondDevice.GetFromJsonAsync<ContactDeltaResult>($"/api/v1/address-book/delta?deviceId={secondId}&cursor={Uri.EscapeDataString(baseline.NextCursor)}", JsonOptions))!;
        Assert.Empty(delta.Upserts); Assert.Equal(entryId, Assert.Single(delta.Tombstones).EntryId);
        await GiveDiscoveryConsentAsync(secondDevice, secondId, false);
        using var denied = await secondDevice.GetAsync($"/api/v1/address-book/delta?deviceId={secondId}");
        await AssertDiscoveryConsentDeniedAsync(denied);
        await WithGlobalMessagingDbAsync(async db =>
        {
            Assert.Single(await db.ContactSyncOperations.Where(operation => operation.OwnerUserId == a.UserId && operation.ClientOperationId == command.ClientOperationId).ToArrayAsync());
            Assert.False(await db.ContactPhones.AnyAsync(phone => phone.OwnerUserId == a.UserId));
            return 0;
        });
    }

    private async Task<VerifyOtpResult> SignInGlobalSessionAsync(HttpClient client, MessagingUser account)
    {
        using var challenge = await client.PostAsJsonAsync("/api/v1/auth/otp/challenges", new RequestOtpCommand(account.PhoneNumber), JsonOptions);
        challenge.EnsureSuccessStatusCode();
        var request = (await challenge.Content.ReadFromJsonAsync<RequestOtpResult>(JsonOptions))!;
        using var verify = await client.PostAsJsonAsync("/api/v1/auth/otp/verify", new VerifyOtpCommand(request.ChallengeId, account.PhoneNumber, factory.GetLatestOtpCode(account.PhoneNumber)), JsonOptions);
        verify.EnsureSuccessStatusCode(); var auth = (await verify.Content.ReadFromJsonAsync<VerifyOtpResult>(JsonOptions))!;
        UseBearerToken(client, auth.AccessToken); return auth;
    }
}
