using System.Net;
using System.Net.Http.Json;
using MakanApp.Api.Errors;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Messaging;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task GlobalBatchDiscoveryIsPrivateBoundedDeduplicatedAndReadOnlyAcrossOrganizations()
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient();
        owner.BaseAddress = new Uri("https://localhost");
        var a = await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer);
        await SelectGlobalRoleFixtureAsync(owner, a.UserId, "Student");
        await SelectGlobalRoleFixtureAsync(peer, b.UserId, "Parent");
        var device = Guid.NewGuid(); await GiveDiscoveryConsentAsync(owner, device);
        var national = "0" + b.PhoneNumber[3..];
        var command = new ResolvePeopleBatchCommand(device,
            [new("one", [national, b.PhoneNumber, b.PhoneNumber[1..], "00" + b.PhoneNumber[1..], "invalid"]),
             new("two", [b.PhoneNumber])]);
        factory.SensitiveLogs.Clear();
        using var first = await ResolvePeopleBatchHttpAsync(owner, command);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var body = await first.Content.ReadAsStringAsync();
        var result = System.Text.Json.JsonSerializer.Deserialize<PeopleBatchResolveResult>(body, JsonOptions)!;
        Assert.Equal(new[] { "one", "two" }, result.Results.Select(item => item.ClientContactId));
        Assert.All(result.Results, item => { var match = Assert.Single(item.Matches); Assert.Equal(b.UserId, match.UserId); Assert.True(match.CanStartDirect); Assert.False(match.IsSavedContact); });
        Assert.Equal(1, result.Results.First().InvalidPhoneCount);
        Assert.DoesNotContain(b.PhoneNumber, body);
        foreach (var forbidden in new[] { "phoneNumber", "organizationId", "membershipId", "accessToken", "refreshToken", "bio" })
            Assert.DoesNotContain('"' + forbidden + '"', body, StringComparison.OrdinalIgnoreCase);
        using var repeat = await ResolvePeopleBatchHttpAsync(owner, command);
        Assert.Equal(body, await repeat.Content.ReadAsStringAsync());
        Assert.Equal(0, await factory.CountUserContactsAsync(a.UserId, b.UserId));
        await WithGlobalMessagingDbAsync(async db =>
        {
            Assert.False(await db.AddressBookEntries.AnyAsync(entry => entry.OwnerUserId == a.UserId));
            Assert.False(await db.ContactSyncOperations.AnyAsync(operation => operation.OwnerUserId == a.UserId));
            return 0;
        });
        var logs = string.Join('\n', factory.SensitiveLogs.Snapshot());
        Assert.DoesNotContain(b.PhoneNumber, logs); Assert.DoesNotContain(national, logs);
    }

    [Fact]
    public async Task BatchDiscoveryPreservesExplicitPrivacyAndCannotAcquireAudienceBySavingTheTarget()
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient();
        owner.BaseAddress = new Uri("https://localhost");
        var a = await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer);
        var device = Guid.NewGuid(); await GiveDiscoveryConsentAsync(owner, device);
        await UpdatePrivacyAsync(peer, PrivacyAudience.Contacts, PrivacyAudience.Nobody, PrivacyAudience.Contacts, PrivacyAudience.Contacts, null);
        var command = new ResolvePeopleBatchCommand(device, [new("target", [b.PhoneNumber])]);
        using (var hidden = await ResolvePeopleBatchHttpAsync(owner, command))
            Assert.Empty(Assert.Single((await hidden.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results).Matches);
        using (var ownSave = await owner.PostAsJsonAsync("/api/v1/contacts", new SaveUserContactCommand(b.UserId, null), JsonOptions)) ownSave.EnsureSuccessStatusCode();
        using (var stillHidden = await ResolvePeopleBatchHttpAsync(owner, command))
            Assert.Empty(Assert.Single((await stillHidden.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results).Matches);
        using (var targetConsent = await peer.PostAsJsonAsync("/api/v1/contacts", new SaveUserContactCommand(a.UserId, null), JsonOptions)) targetConsent.EnsureSuccessStatusCode();
        using var visible = await ResolvePeopleBatchHttpAsync(owner, command); visible.EnsureSuccessStatusCode();
        var match = Assert.Single(Assert.Single((await visible.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results).Matches);
        Assert.Equal(b.UserId, match.UserId); Assert.True(match.CanStartDirect);
    }

    [Theory]
    [InlineData("blocked-by-owner")]
    [InlineData("blocked-by-target")]
    [InlineData("suspended")]
    [InlineData("private")]
    public async Task BatchDiscoveryConcealsUnavailableTargetsLikeUnregisteredPhones(string restriction)
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient();
        owner.BaseAddress = new Uri("https://localhost");
        var a = await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer);
        var device = Guid.NewGuid(); await GiveDiscoveryConsentAsync(owner, device);
        if (restriction.StartsWith("blocked", StringComparison.Ordinal))
        {
            using var block = await (restriction == "blocked-by-owner" ? owner : peer).PostAsync(
                $"/api/v1/messaging/blocks/{(restriction == "blocked-by-owner" ? b.UserId : a.UserId)}", null);
            block.EnsureSuccessStatusCode();
        }
        else if (restriction == "private")
            await UpdatePrivacyAsync(peer, PrivacyAudience.Everyone, PrivacyAudience.Nobody, PrivacyAudience.Nobody, PrivacyAudience.Contacts, null);
        else await WithGlobalMessagingDbAsync(async db =>
        { (await db.Users.SingleAsync(user => user.Id == b.UserId)).Suspend(factory.Clock.GetUtcNow().UtcDateTime); await db.SaveChangesAsync(); return 0; });
        var unknown = $"+9891{Interlocked.Increment(ref _phoneSequence):D8}";
        using var result = await ResolvePeopleBatchHttpAsync(owner, new(device, [new("restricted", [b.PhoneNumber]), new("unknown", [unknown])]));
        result.EnsureSuccessStatusCode();
        var items = (await result.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results;
        Assert.All(items, item => { Assert.Empty(item.Matches); Assert.Equal(0, item.InvalidPhoneCount); });
    }

    [Fact]
    public async Task BatchRequiresCurrentConsentOfTheSameOwnerAndDeviceAndStopsAfterRevocation()
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient();
        owner.BaseAddress = new Uri("https://localhost"); peer.BaseAddress = new Uri("https://localhost");
        await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer);
        var device = Guid.NewGuid(); var command = new ResolvePeopleBatchCommand(device, [new("target", [b.PhoneNumber])]);
        using (var absent = await ResolvePeopleBatchHttpAsync(owner, command)) await AssertDiscoveryConsentDeniedAsync(absent);
        await GiveDiscoveryConsentAsync(owner, device);
        using (var accepted = await ResolvePeopleBatchHttpAsync(owner, command)) Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        using (var otherOwner = await ResolvePeopleBatchHttpAsync(peer, command)) await AssertDiscoveryConsentDeniedAsync(otherOwner);
        using (var otherDevice = await ResolvePeopleBatchHttpAsync(owner, command with { DeviceId = Guid.NewGuid() })) await AssertDiscoveryConsentDeniedAsync(otherDevice);
        await GiveDiscoveryConsentAsync(owner, device, false);
        using (var revoked = await ResolvePeopleBatchHttpAsync(owner, command)) await AssertDiscoveryConsentDeniedAsync(revoked);
        await GiveDiscoveryConsentAsync(owner, device);
        using var renewed = await ResolvePeopleBatchHttpAsync(owner, command); Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
    }

    [Fact]
    public async Task BatchRateLimitIsRealAndAccountWideAcrossDevicesAndExposesRetryAfter()
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient();
        owner.BaseAddress = new Uri("https://localhost"); peer.BaseAddress = new Uri("https://localhost");
        var a = await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer);
        var firstDevice = Guid.NewGuid(); var secondDevice = Guid.NewGuid(); var otherDevice = Guid.NewGuid();
        await GiveDiscoveryConsentAsync(owner, firstDevice); await GiveDiscoveryConsentAsync(owner, secondDevice);
        await GiveDiscoveryConsentAsync(peer, otherDevice);
        for (var index = 0; index < ContactDiscoveryBatch.RequestsPerMinute; index++)
        {
            using var accepted = await ResolvePeopleBatchHttpAsync(owner, new(index % 2 == 0 ? firstDevice : secondDevice, [new("target", [b.PhoneNumber])]));
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }
        using var limited = await ResolvePeopleBatchHttpAsync(owner, new(firstDevice, [new("target", [b.PhoneNumber])]));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(MessagingErrorCodes.DiscoveryRateLimited, await ReadProblemCodeAsync(limited));
        Assert.InRange(limited.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        using var independent = await ResolvePeopleBatchHttpAsync(peer, new(otherDevice, [new("target", [a.PhoneNumber])]));
        Assert.Equal(HttpStatusCode.OK, independent.StatusCode);
    }

    [Fact]
    public async Task BatchNeedsAuthenticationAndHttpsAndHasStableTransportErrors()
    {
        using var client = factory.CreateClient(); client.BaseAddress = new Uri("https://localhost");
        var command = new ResolvePeopleBatchCommand(Guid.NewGuid(), [new("target", ["+989181000000"])]);
        using (var anonymous = await ResolvePeopleBatchHttpAsync(client, command)) Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await CreateMessagingUserAsync(client);
        using var insecure = await client.PostAsJsonAsync("http://localhost/api/v1/people/resolve-batch", command, JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, insecure.StatusCode);
        Assert.Equal(ApiErrorCodes.Forbidden, await ReadProblemCodeAsync(insecure));
    }

    private static Task<HttpResponseMessage> ResolvePeopleBatchHttpAsync(HttpClient client, ResolvePeopleBatchCommand command) =>
        client.PostAsJsonAsync("/api/v1/people/resolve-batch", command, JsonOptions);

    private static async Task GiveDiscoveryConsentAsync(HttpClient client, Guid deviceId, bool enabled = true)
    {
        using var response = await client.PutAsJsonAsync("/api/v1/address-book/devices/consent",
            new SetContactConsentCommand(deviceId, "contacts-v1", "ContactsLimited", enabled), JsonOptions);
        response.EnsureSuccessStatusCode();
    }

    private static async Task AssertDiscoveryConsentDeniedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(AddressBookErrorCodes.ConsentRequired, await ReadProblemCodeAsync(response));
    }
}
