using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Academic;
using MakanApp.Application.Ai;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class CommercialSubscriptionEndpointsTests
{
    [Fact]
    public async Task PersonalClassSettingsAndRequestHistoryOpenApiDeclareOptionalRulesAndPrivateAccess()
    {
        using var client = factory.CreateClient();
        using var document = await ReadContractAsync(client, "fa-IR");
        var root = document.RootElement;
        var schemas = root.GetProperty("components").GetProperty("schemas");
        foreach (var name in new[] { "PersonalClassRequestInput", "UpdatePersonalClassSettingsCommand" })
        {
            var schema = schemas.GetProperty(name);
            Assert.DoesNotContain("rules", schema.GetProperty("required").EnumerateArray().Select(p => p.GetString()));
            Assert.Equal(4000, schema.GetProperty("properties").GetProperty("rules").GetProperty("x-normalized-max-length").GetInt32());
        }
        var update = schemas.GetProperty("UpdatePersonalClassSettingsCommand");
        Assert.False(update.GetProperty("additionalProperties").GetBoolean());
        Assert.Contains("expectedVersion", update.GetProperty("required").EnumerateArray().Select(p => p.GetString()));
        var decision = schemas.GetProperty("PersonalClassDecisionDto").GetProperty("properties");
        Assert.True(decision.TryGetProperty("revision", out _));
        Assert.True(decision.TryGetProperty("hasSubmittedSnapshot", out _));
        var creation = root.GetProperty("paths").GetProperty("/api/v1/personal-class-requests").GetProperty("post");
        Assert.True(creation.GetProperty("responses").TryGetProperty("201", out _));
        var api = root.GetProperty("paths").GetProperty("/api/v1/personal-classes/{id}/settings/details");
        foreach (var method in new[] { "get", "put" })
            Assert.True(api.GetProperty(method).GetProperty("security")[0].TryGetProperty("Bearer", out _));
        var path = $"/api/v1/personal-classes/{Guid.NewGuid()}/settings/details";
        using var read = await client.GetAsync(path);
        using var write = await client.PutAsJsonAsync(path, DetailsUpdate(Convert.ToBase64String(new byte[8])), Json);
        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, write.StatusCode);
    }

    private static UpdatePersonalClassSettingsCommand DetailsUpdate(string version) =>
        new(version, "کارگاه شعر", "آشنایی با شعر", "شرح کارگاه", "احترام به دیگران");

    [Fact]
    public async Task PersonalClassFreeSettingsPreserveApprovedHistoryMembersAndBothOfficialSpaces()
    {
        using var free = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        var learner = await ActorAsync();
        await CompletePersonalMessagingProfile(owner);
        await CompletePersonalMessagingProfile(learner);
        using var manager = SessionClient(free, owner);
        using var reviewer = SessionClient(free, admin);
        using var member = SessionClient(free, learner);
        var c = await ApprovedClassAsync(owner with { Client = manager }, "کارگاه", 8, admin with { Client = reviewer });
        var path = $"/api/v1/personal-classes/{c.Id}";
        var settings = path + "/settings/details";
        var invitation = await InviteAsync(owner with { Client = manager }, learner, c.Id);
        await PostAsync<PersonalClassDto>(member, $"/api/v1/personal-classes/invitations/{invitation.Id}/accept", null);
        await ProvisionPersonalClass(c.Id);
        var requestId = await WithDb(db => db.PersonalClassRequests.Where(x => x.CreatedClassId == c.Id).Select(x => x.Id).SingleAsync());
        var historyPath = $"/api/v1/personal-class-requests/{requestId}/history";
        var before = await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(manager, historyPath);
        Assert.Equal("کارگاه", Assert.Single(before.Items, h => h.Action.EndsWith(".Approved")).Revision!.Details.Title);
        var memberships = await GetAsync<PersonalClassPage<PersonalClassMembershipDto>>(manager, path + "/memberships");
        var pair = await GetAsync<OfficialSpacesPairResult>(member, path + "/spaces");
        var messages = $"/api/v1/conversations/{pair.Group.ConversationId}/messages";
        var sent = await PostAsync<MessageReceiptResult>(manager, messages, new SendMessageCommand
            { ClientMessageId = Guid.NewGuid(), Text = "پیام پیش از تغییر" });
        var initial = await GetAsync<PersonalClassSettingsDto>(manager, settings);
        Assert.True(initial.CanEdit);
        Assert.Equal("فعالیت مستقل آزمون", initial.Purpose);
        var update = DetailsUpdate(initial.Version);
        using var denied = await member.PutAsJsonAsync(settings, update, Json);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var historyDenied = await member.GetAsync(historyPath);
        Assert.Equal(HttpStatusCode.NotFound, historyDenied.StatusCode);
        using var changed = await manager.PutAsJsonAsync(settings, update, Json);
        changed.EnsureSuccessStatusCode();
        var result = (await changed.Content.ReadFromJsonAsync<PersonalClassSettingsDto>(Json))!;
        Assert.Equal(c.Id, result.ClassId);
        Assert.NotEqual(initial.Version, result.Version);
        Assert.NotNull(result.UpdatedAtUtc);
        Assert.Equal(update.Title, result.Title);
        Assert.Equal(update.Purpose, result.Purpose);
        Assert.Equal(update.Description, result.Description);
        Assert.Equal(update.Rules, result.Rules);
        Assert.Equal(result, await GetAsync<PersonalClassSettingsDto>(manager, settings));
        using var noChange = await manager.PutAsJsonAsync(settings, update with { ExpectedVersion = result.Version }, Json);
        noChange.EnsureSuccessStatusCode();
        Assert.Equal(result, await noChange.Content.ReadFromJsonAsync<PersonalClassSettingsDto>(Json));
        Assert.Equal(before.Items.ToArray(), (await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(manager, historyPath)).Items.ToArray());
        var current = await GetAsync<PersonalClassPage<PersonalClassMembershipDto>>(manager, path + "/memberships");
        Assert.Equal(memberships.Items.OrderBy(m => m.Id), current.Items.OrderBy(m => m.Id));
        await ProvisionPersonalClass(c.Id);
        var same = await GetAsync<OfficialSpacesPairResult>(member, path + "/spaces");
        Assert.Equal(pair.Group.ConversationId, same.Group.ConversationId);
        Assert.Equal(pair.Channel.ConversationId, same.Channel.ConversationId);
        Assert.Contains((await GetAsync<ConversationMessagePageResult>(member, messages)).Messages, m => m.MessageId == sent.MessageId);
        await WithDb(async db =>
        {
            var entity = await db.PersonalClasses.SingleAsync(x => x.Id == c.Id);
            Assert.Equal(owner.UserId, entity.HostUserId);
            Assert.Equal(owner.UserId, entity.ManagerUserId);
            Assert.Equal(8, entity.Capacity);
            Assert.False(entity.AcceptingJoinRequests);
            Assert.Equal(2, await db.Conversations.CountAsync(x => x.PersonalClassId == c.Id));
            Assert.False(await db.Subscriptions.AnyAsync(x => x.OwnerUserId == owner.UserId || x.OwnerUserId == learner.UserId));
            Assert.False(await db.Memberships.AnyAsync(x => x.UserId == owner.UserId));
            var audit = await db.AdminAuditLogs.SingleAsync(x => x.TargetId == c.Id.ToString() && x.Action == "personal_class.SettingsUpdated");
            Assert.Equal(owner.UserId, audit.ActorUserId);
            Assert.Equal(owner.SessionId, audit.ActorSessionId);
            Assert.Equal(result.UpdatedAtUtc, audit.OccurredAtUtc);
            Assert.DoesNotContain(update.Rules!, audit.AfterSummary);
            using var summary = JsonDocument.Parse(audit.AfterSummary!);
            Assert.Equal("Active", summary.RootElement.GetProperty("state").GetString());
            Assert.Equal(new[] { "Title", "Purpose", "Description", "Rules" },
                summary.RootElement.GetProperty("changedFields").EnumerateArray().Select(x => x.GetString()));
        });
    }

    private Task<Guid> LegacyPersonalClassAsync(TestActor owner) => WithDb(async db =>
    {
        var now = factory.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1);
        var c = PersonalClass.Create(owner.UserId, "کلاس قدیمی", Guid.NewGuid(), now);
        c.SetManager(owner.UserId);
        db.PersonalClasses.Add(c);
        db.PersonalClassParticipants.Add(PersonalClassParticipant.Admit(c.Id, owner.UserId, PersonalClassLocalRoles.Manager, now));
        await db.SaveChangesAsync();
        return c.Id;
    });

    [Fact]
    public async Task PersonalClassLegacySettingsRejectInvalidOrPrivilegedFieldsAndConcurrentOverwrite()
    {
        var owner = await ActorAsync();
        var id = await LegacyPersonalClassAsync(owner);
        var path = $"/api/v1/personal-classes/{id}/settings/details";
        var initial = await GetAsync<PersonalClassSettingsDto>(owner.Client, path);
        Assert.Null(initial.Purpose);
        Assert.Null(initial.Description);
        Assert.Null(initial.Rules);
        Assert.Null(initial.UpdatedAtUtc);
        var change = DetailsUpdate(initial.Version);
        using var injected = await owner.Client.PutAsJsonAsync(path, new
        {
            change.ExpectedVersion, change.Title, change.Purpose, change.Rules, change.Description,
            capacity = 40, managerUserId = Guid.NewGuid(), acceptingJoinRequests = true
        }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, injected.StatusCode);
        foreach (var invalid in new[] { change with { Title = " " }, change with { ExpectedVersion = "bad" },
            change with { Purpose = "" }, change with { Rules = new string('x', 4001) } })
        {
            using var response = await owner.Client.PutAsJsonAsync(path, invalid, Json);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(AcademicErrorCodes.PersonalClassRequestInvalid, await ProblemAsync(response));
        }
        Assert.Equal(initial, await GetAsync<PersonalClassSettingsDto>(owner.Client, path));
        var responses = await Task.WhenAll(owner.Client.PutAsJsonAsync(path, change, Json),
            owner.Client.PutAsJsonAsync(path, change with { Title = "ویرایش دوم" }, Json));
        using var winner = Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
        using var loser = Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(AcademicErrorCodes.PersonalClassVersionConflict, await ProblemAsync(loser));
        using var stale = await owner.Client.PutAsJsonAsync(path, change, Json);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(await winner.Content.ReadFromJsonAsync<PersonalClassSettingsDto>(Json), await GetAsync<PersonalClassSettingsDto>(owner.Client, path));
        await WithDb(async db =>
        {
            Assert.Null((await db.PersonalClasses.SingleAsync(c => c.Id == id)).Capacity);
            Assert.Equal(1, await db.AdminAuditLogs.CountAsync(x => x.TargetId == id.ToString() && x.Action == "personal_class.SettingsUpdated"));
        });
    }

    [Fact]
    public async Task PersonalClassSettingsUseOnlyCurrentLocalManagerAndFollowAcceptedTransfer()
    {
        using var free = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        var next = await ActorAsync();
        using var manager = SessionClient(free, owner);
        using var reviewer = SessionClient(free, admin);
        using var teacher = SessionClient(free, next);
        var org = await factory.CreateOrganizationAsync("مدرسه");
        await factory.CreateMembershipAsync(next.UserId, org, OrganizationRole.Manager);
        await LegacyPersonalClassAsync(next);
        var c = await ApprovedClassAsync(owner with { Client = manager }, "تفویض", reviewer: admin with { Client = reviewer });
        var path = $"/api/v1/personal-classes/{c.Id}";
        var settings = path + "/settings/details";
        var invitation = await PostAsync<PersonalClassInvitationDto>(manager, path + "/invitations",
            new InvitePersonalClassStudentCommand(next.UserId, Guid.NewGuid(), PersonalClassLocalRoles.Teacher));
        await PostAsync<PersonalClassDto>(teacher, $"/api/v1/personal-classes/invitations/{invitation.Id}/accept", null);
        var original = await GetAsync<PersonalClassSettingsDto>(manager, settings);
        foreach (var outsider in new[] { teacher, reviewer })
        {
            using var hidden = await outsider.GetAsync(settings);
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
            using var forbidden = await outsider.PutAsJsonAsync(settings, DetailsUpdate(original.Version), Json);
            Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        }
        var transfer = await PostAsync<PersonalClassTransferDto>(manager, path + "/manager-transfers",
            new CreatePersonalClassTransferCommand(original.Version, next.UserId, Guid.NewGuid(), "واگذاری"));
        await PostAsync<PersonalClassTransferDto>(teacher, $"/api/v1/personal-classes/manager-transfers/{transfer.Id}/decision",
            new DecidePersonalClassTransferCommand(transfer.Version, PersonalClassManagerTransferStatus.Accepted));
        var handedOver = await GetAsync<PersonalClassSettingsDto>(teacher, settings);
        using var revoked = await manager.PutAsJsonAsync(settings, DetailsUpdate(handedOver.Version), Json);
        Assert.Equal(HttpStatusCode.NotFound, revoked.StatusCode);
        using var changed = await teacher.PutAsJsonAsync(settings, DetailsUpdate(handedOver.Version), Json);
        changed.EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData("archive")]
    [InlineData("suspend")]
    public async Task PersonalClassSettingsDoNotBypassLifecycle(string action)
    {
        using var free = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        using var manager = SessionClient(free, owner);
        using var reviewer = SessionClient(free, admin);
        var c = await ApprovedClassAsync(owner with { Client = manager }, "چرخه", reviewer: admin with { Client = reviewer });
        var path = $"/api/v1/personal-classes/{c.Id}";
        var stopped = await PostAsync<PersonalClassDto>(manager, path + "/" + action, new PersonalClassReasonCommand(c.Version, "توقف"));
        var current = await GetAsync<PersonalClassSettingsDto>(manager, path + "/settings/details");
        Assert.False(current.CanEdit);
        Assert.Equal(stopped.Version, current.Version);
        using var denied = await manager.PutAsJsonAsync(path + "/settings/details", DetailsUpdate(current.Version), Json);
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        Assert.Equal(AcademicErrorCodes.PersonalClassNotReady, await ProblemAsync(denied));
        using var blockedCapacity = await manager.PutAsJsonAsync(path + "/settings",
            new ConfigurePersonalClassCommand(current.Version, 55, true, "تغییر"), Json);
        Assert.Equal(HttpStatusCode.Conflict, blockedCapacity.StatusCode);
        Assert.Equal(current, await GetAsync<PersonalClassSettingsDto>(manager, path + "/settings/details"));
    }
}
