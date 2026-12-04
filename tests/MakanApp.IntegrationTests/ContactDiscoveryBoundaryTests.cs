using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Identity;
using MakanApp.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Theory]
    [InlineData("national")]
    [InlineData("canonical")]
    [InlineData("country")]
    [InlineData("international-prefix")]
    [InlineData("persian")]
    [InlineData("arabic")]
    [InlineData("separators")]
    public async Task ExactGlobalPhoneResolveUsesTheExistingCanonicalAccountWithoutEducationalContext(string format)
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient();
        var a = await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer);
        var national = "0" + b.PhoneNumber[3..];
        var number = format switch
        {
            "national" => national,
            "country" => b.PhoneNumber[1..],
            "international-prefix" => "00" + b.PhoneNumber[1..],
            "persian" => string.Concat(national.Select(c => (char)('\u06f0' + c - '0'))),
            "arabic" => string.Concat(national.Select(c => (char)('\u0660' + c - '0'))),
            "separators" => "+98 (" + b.PhoneNumber.Substring(3, 3) + ")\u00a0" + b.PhoneNumber[6..],
            _ => b.PhoneNumber
        };
        using var response = await owner.PostAsJsonAsync("/api/v1/people/resolve", new ResolvePersonCommand(null, number), JsonOptions);
        response.EnsureSuccessStatusCode();
        var result = (await response.Content.ReadFromJsonAsync<PeopleResolveResult>(JsonOptions))!;
        Assert.True(result.IsDiscoverable); Assert.Equal(b.UserId, result.Profile!.UserId);
        Assert.Null(result.Profile.PhoneNumber);
        Assert.True(result.Profile.CanStartDirect);
        Assert.Equal(0, await factory.CountUserContactsAsync(a.UserId, b.UserId));
    }

    [Fact]
    public async Task UnregisteredBatchPhoneAppearsOnTheNextSyncAfterRegistrationEvenWhenRecipientHasLoggedOut()
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient(); owner.BaseAddress = new Uri("https://localhost");
        await CreateMessagingUserAsync(owner);
        var device = Guid.NewGuid(); await GiveDiscoveryConsentAsync(owner, device);
        var phone = "+4477" + Interlocked.Increment(ref _phoneSequence).ToString("D8");
        var command = new ResolvePeopleBatchCommand(device, [new("later", [phone, "00" + phone[1..]])]);
        using (var before = await ResolvePeopleBatchHttpAsync(owner, command))
        {
            before.EnsureSuccessStatusCode();
            Assert.Empty(Assert.Single((await before.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results).Matches);
        }
        var target = await CreateMessagingUserAsync(peer, phone);

        using (var logout = await peer.PostAsync("/api/v1/auth/logout", null)) logout.EnsureSuccessStatusCode();
        using var after = await ResolvePeopleBatchHttpAsync(owner, command); after.EnsureSuccessStatusCode();
        var match = Assert.Single(Assert.Single((await after.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results).Matches);
        Assert.Equal(target.UserId, match.UserId);
        using var exact = await owner.PostAsJsonAsync("/api/v1/people/resolve", new ResolvePersonCommand(null, "00" + phone[1..]), JsonOptions);
        exact.EnsureSuccessStatusCode();
        Assert.Equal(target.UserId, (await exact.Content.ReadFromJsonAsync<PeopleResolveResult>(JsonOptions))!.Profile!.UserId);
        var direct = await StartDirectAndReadAsync(owner, target.UserId, MakanApp.Domain.Messaging.ConversationScope.Personal);
        var receipt = await SendMessageAndReadAsync(owner, direct.ConversationId, Guid.NewGuid(), "گیرنده بدون نشست فعال");
        Assert.True(await WithGlobalMessagingDbAsync(db => db.Messages.AnyAsync(message => message.Id == receipt.MessageId)));
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("too-many")]
    [InlineData("missing-device")]
    [InlineData("null-contacts")]
    [InlineData("null-contact")]
    [InlineData("blank-id")]
    [InlineData("duplicate-id")]
    [InlineData("empty-phones")]
    [InlineData("too-many-phones")]
    [InlineData("null-phones")]
    public async Task InvalidDiscoveryEnvelopesHaveStableBadRequestWithoutAnyContactWrite(string input)
    {
        using var owner = factory.CreateClient(); owner.BaseAddress = new Uri("https://localhost");
        var actor = await CreateMessagingUserAsync(owner); var device = Guid.NewGuid();
        var valid = new ContactDiscoveryItem("one", ["+989181000000"]);
        var command = input switch
        {
            "empty" => new ResolvePeopleBatchCommand(device, []),
            "too-many" => new(device, Enumerable.Range(0, 101).Select(i => valid with { ClientContactId = i.ToString() }).ToArray()),
            "missing-device" => new(Guid.Empty, [valid]),
            "null-contacts" => new(device, null!),
            "null-contact" => new(device, [null!]),
            "blank-id" => new(device, [valid with { ClientContactId = " " }]),
            "duplicate-id" => new(device, [valid, valid]),
            "empty-phones" => new(device, [valid with { PhoneNumbers = [] }]),
            "too-many-phones" => new(device, [valid with { PhoneNumbers = Enumerable.Repeat<string?>("+989181000000", 6).ToArray() }]),
            _ => new(device, [valid with { PhoneNumbers = null! }])
        };
        using var response = await ResolvePeopleBatchHttpAsync(owner, command);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        // Nullهای اجباری ممکن است پیش از Application توسط اعتبارسنجی استاندارد MVC رد شوند.
        Assert.Contains(await ReadProblemCodeAsync(response), new[] { MessagingErrorCodes.PeopleResolveInvalid, MakanApp.Api.Errors.ApiErrorCodes.InvalidRequest });
        await WithGlobalMessagingDbAsync(async db =>
        {
            Assert.False(await db.UserContacts.AnyAsync(contact => contact.OwnerUserId == actor.UserId));
            Assert.False(await db.ContactSyncOperations.AnyAsync(operation => operation.OwnerUserId == actor.UserId));
            return 0;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsentRevocationOrRenewalDuringMatchingCannotReturnResultsUnderTheOldConsent(bool renew)
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient(); owner.BaseAddress = new Uri("https://localhost");
        await CreateMessagingUserAsync(owner); var target = await CreateMessagingUserAsync(peer);
        var device = Guid.NewGuid(); await GiveDiscoveryConsentAsync(owner, device);
        var gate = factory.Services.GetRequiredService<RealtimeBoundaryGate>().ArmContactDiscovery();
        var matching = ResolvePeopleBatchHttpAsync(owner, new(device, [new("target", [target.PhoneNumber])]));
        try
        {
            await gate.Entered.WaitAsync(TimeSpan.FromSeconds(10));
            await GiveDiscoveryConsentAsync(owner, device, false);
            if (renew) await GiveDiscoveryConsentAsync(owner, device);
            gate.Release();
            using var response = await matching;
            await AssertDiscoveryConsentDeniedAsync(response);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain(target.UserId.ToString(), body);
        }
        finally { gate.Release(); }
    }
}
