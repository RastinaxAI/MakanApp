using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Academic;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class CommercialSubscriptionEndpointsTests
{
    [Fact]
    public async Task PersonalClassHistoryBindsDecisionsToExactSubmissionsAndRejectsCrossRevisionReplays()
    {
        var owner = await ActorAsync();
        var teacher = await ActorAsync();
        var reviewer = await AdminAsync();
        var original = new PersonalClassRequestInput("داستان", "هدف نخست", "توضیح", 6, owner.UserId, teacher.UserId) { Rules = "ضوابط اولیه" };
        var draft = await PostAsync<PersonalClassRequestDto>(owner.Client, "/api/v1/personal-class-requests",
            new CreatePersonalClassRequestCommand(Guid.NewGuid(), original));
        var resource = $"/api/v1/personal-class-requests/{draft.Id}";
        var platform = $"/api/admin/v1/personal-class-requests/{draft.Id}";
        Assert.Null(draft.LatestSubmittedRevisionNumber);
        Assert.Empty((await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(owner.Client, resource + "/history")).Items);
        var firstInput = new PersonalClassVersionCommand(draft.Version);
        var submissions = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            PostAsync<PersonalClassRequestDto>(owner.Client, resource + "/submit", firstInput)));
        var first = submissions[0];
        Assert.Equal(first.Version, submissions[1].Version);
        Assert.Equal(1, first.LatestSubmittedRevisionNumber);
        var review = await PostAsync<PersonalClassRequestDto>(reviewer.Client, platform + "/review",
            new ReviewPersonalClassRequestCommand(first.Version, PersonalClassRequestStatus.UnderReview, "شروع بررسی"));
        var changes = new ReviewPersonalClassRequestCommand(review.Version, PersonalClassRequestStatus.NeedsChanges, "اصلاح هدف");
        var needs = await PostAsync<PersonalClassRequestDto>(reviewer.Client, platform + "/review", changes);
        var revised = new PersonalClassRequestInput("روایت", "هدف دوم", null, 9, null, null) { Rules = "قواعد دوم" };
        using var edit = await owner.Client.PutAsJsonAsync(resource, new EditPersonalClassRequestCommand(needs.Version, revised), Json);
        edit.EnsureSuccessStatusCode();
        var edited = (await edit.Content.ReadFromJsonAsync<PersonalClassRequestDto>(Json))!;
        Assert.Equal(1, edited.LatestSubmittedRevisionNumber);
        var prior = await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(owner.Client, resource + "/history");
        Assert.Equal(3, prior.TotalCount);
        Assert.All(prior.Items, h =>
        {
            Assert.True(h.HasSubmittedSnapshot);
            Assert.Null(h.ActorUserId);
            Assert.Equal(new PersonalClassSubmittedRevisionDto(draft.Id, 1, owner.UserId, first.SubmittedAtUtc!.Value, original), h.Revision);
        });
        var second = await PostAsync<PersonalClassRequestDto>(owner.Client, resource + "/submit", new PersonalClassVersionCommand(edited.Version));
        Assert.Equal(draft.Id, second.Id);
        Assert.Equal(2, second.LatestSubmittedRevisionNumber);
        using var staleSubmit = await owner.Client.PostAsJsonAsync(resource + "/submit", firstInput, Json);
        Assert.Equal(AcademicErrorCodes.PersonalClassVersionConflict, await ProblemAsync(staleSubmit));
        using var stale = await reviewer.Client.PostAsJsonAsync(platform + "/review", changes, Json);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(AcademicErrorCodes.PersonalClassVersionConflict, await ProblemAsync(stale));
        var current = changes with { ExpectedVersion = second.Version };
        var decided = await PostAsync<PersonalClassRequestDto>(reviewer.Client, platform + "/review", current);
        Assert.Equal(decided.Version, (await PostAsync<PersonalClassRequestDto>(reviewer.Client, platform + "/review", current)).Version);
        using var falseReplay = await reviewer.Client.PostAsJsonAsync(platform + "/review", changes, Json);
        Assert.Equal(AcademicErrorCodes.PersonalClassVersionConflict, await ProblemAsync(falseReplay));
        var timeline = await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(reviewer.Client, platform + "/history");
        Assert.Equal(5, timeline.TotalCount);
        Assert.All(prior.Items, item => Assert.Equal(item.Revision, Assert.Single(timeline.Items, x => x.Id == item.Id).Revision));
        var latest = Assert.Single(timeline.Items, x => x.Revision?.RevisionNumber == 2 && x.Action.EndsWith(".NeedsChanges"));
        Assert.Equal(reviewer.UserId, latest.ActorUserId);
        Assert.Equal(revised, latest.Revision!.Details);
        var page = await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(owner.Client, resource + "/history?page=2&pageSize=2");
        Assert.Equal(5, page.TotalCount);
        Assert.Equal(timeline.Items.Skip(2).Take(2).Select(x => x.Id), page.Items.Select(x => x.Id));
        await WithDb(async db =>
        {
            Assert.Equal(2, await db.PersonalClassRequestRevisions.CountAsync(x => x.RequestId == draft.Id));
            var revision = await db.PersonalClassRequestRevisions.SingleAsync(x => x.RequestId == draft.Id && x.RevisionNumber == 1);
            db.Entry(revision).Property(x => x.Title).CurrentValue = "بازنویسی";
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            db.PersonalClassRequestRevisionEvents.Remove(await db.PersonalClassRequestRevisionEvents.SingleAsync(x => x.AuditId == latest.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task PersonalClassConcurrentEditCannotChangeReviewedContentAndRejectionCreatesNoClass()
    {
        var actor = await ActorAsync();
        var reviewer = await AdminAsync();
        var submitted = await SubmittedClassRequestAsync(actor, "درخواست رد");
        var resource = $"/api/v1/personal-class-requests/{submitted.Id}";
        var review = reviewer.Client.PostAsJsonAsync($"/api/admin/v1/personal-class-requests/{submitted.Id}/review",
            new ReviewPersonalClassRequestCommand(submitted.Version, PersonalClassRequestStatus.Rejected, "رد درخواست"), Json);
        var edit = actor.Client.PutAsJsonAsync(resource, new EditPersonalClassRequestCommand(submitted.Version,
            submitted.Details with { Title = "تغییر همزمان" }), Json);
        await Task.WhenAll(review, edit);
        using var denial = await edit;
        using var decision = await review;
        decision.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, denial.StatusCode);
        var history = await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(actor.Client, resource + "/history");
        Assert.Equal(submitted.Details, Assert.Single(history.Items, h => h.Action.EndsWith(".Rejected")).Revision!.Details);
        Assert.False(await WithDb(db => db.PersonalClasses.AnyAsync(x => x.FormationRequestId == submitted.Id)));
    }

    [Theory]
    [InlineData(OrganizationRole.Manager)]
    [InlineData(OrganizationRole.Teacher)]
    [InlineData(OrganizationRole.Parent)]
    [InlineData(OrganizationRole.Student)]
    public async Task PersonalClassPrivateHistoryRequiresOwnerOrPlatformReview(OrganizationRole unrelatedRole)
    {
        var owner = await ActorAsync();
        var outsider = await ActorAsync();
        var organization = await factory.CreateOrganizationAsync("آموزشگاه مجزا");
        await factory.CreateMembershipAsync(outsider.UserId, organization, unrelatedRole);
        var request = await SubmittedClassRequestAsync(owner, "درخواست خصوصی");
        using var hidden = await outsider.Client.GetAsync($"/api/v1/personal-class-requests/{request.Id}/history");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var denied = await outsider.Client.GetAsync($"/api/admin/v1/personal-class-requests/{request.Id}/history");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task PersonalClassRulesAreOptionalButPartOfCreateIdempotencySnapshotAndApproval()
    {
        using var free = factory.WithAiUsageMode(MakanApp.Application.Ai.AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        using var manager = SessionClient(free, owner);
        using var reviewer = SessionClient(free, admin);
        const string path = "/api/v1/personal-class-requests";
        var details = new PersonalClassRequestInput("شعر", "خواندن", "شرح", 4, null, null);
        var noRules = new CreatePersonalClassRequestCommand(Guid.NewGuid(), details);
        using var created = await manager.PostAsJsonAsync(path, noRules, Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = (await created.Content.ReadFromJsonAsync<PersonalClassRequestDto>(Json))!;
        var priorBytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            details.Title, details.Purpose, details.Description, details.SuggestedCapacity,
            details.SuggestedManagerUserId, details.SuggestedTeacherUserId
        });
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(priorBytes)),
            await WithDb(db => db.PersonalClassRequests.Where(x => x.Id == draft.Id).Select(x => x.CreationPayloadHash).SingleAsync()));
        var rules = details with { Rules = "  گفتگوی محترمانه  " };
        using var conflict = await manager.PostAsJsonAsync(path, noRules with { Details = rules }, Json);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var invalid = await manager.PostAsJsonAsync(path, new CreatePersonalClassRequestCommand(Guid.NewGuid(),
            details with { Rules = new string('x', 4001) }), Json);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var request = await PostAsync<PersonalClassRequestDto>(manager, path, new CreatePersonalClassRequestCommand(Guid.NewGuid(), rules));
        var submit = await PostAsync<PersonalClassRequestDto>(manager, $"{path}/{request.Id}/submit", new PersonalClassVersionCommand(request.Version));
        var approval = new ReviewPersonalClassRequestCommand(submit.Version, PersonalClassRequestStatus.Approved, "تأیید تشکیل");
        var reviewPath = $"/api/admin/v1/personal-class-requests/{request.Id}/review";
        var approved = await PostAsync<PersonalClassRequestDto>(reviewer, reviewPath, approval);
        var replay = await PostAsync<PersonalClassRequestDto>(reviewer, reviewPath, approval);
        Assert.Equal(approved.CreatedClassId, replay.CreatedClassId);
        var settings = await GetAsync<PersonalClassSettingsDto>(manager, $"/api/v1/personal-classes/{approved.CreatedClassId}/settings/details");
        Assert.Equal("گفتگوی محترمانه", settings.Rules);
        var events = await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(manager, $"{path}/{request.Id}/history");
        Assert.Equal(2, events.TotalCount);
        Assert.All(events.Items, h => Assert.Equal(settings.Rules, h.Revision!.Details.Rules));
    }

    [Fact]
    public async Task PersonalClassLegacyDecisionHasNoSnapshotEvenAfterNewSubmission()
    {
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        var now = factory.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1);
        var request = PersonalClassRequest.Create(owner.UserId, Guid.NewGuid(), new string('A', 64), "قدیمی", "نگارش", null, 7, null, null, now);
        request.Submit(now);
        await WithDb(async db =>
        {
            db.PersonalClassRequests.Add(request).Property(x => x.LatestSubmittedRevisionNumber).CurrentValue = null;
            db.AdminAuditLogs.Add(AdminAuditLog.Create(owner.UserId, null, owner.SessionId, "personal_class.request.Submitted",
                "PersonalClassRequest", request.Id.ToString(), null, "ارسال قدیمی", now, Guid.NewGuid().ToString("N"),
                AdminAuditResult.Succeeded, null, null));
            await db.SaveChangesAsync();
        });
        var path = $"/api/v1/personal-class-requests/{request.Id}";
        var current = await GetAsync<PersonalClassRequestDto>(owner.Client, path);
        Assert.Null(current.LatestSubmittedRevisionNumber);
        var changes = await PostAsync<PersonalClassRequestDto>(admin.Client, $"/api/admin/v1/personal-class-requests/{request.Id}/review",
            new ReviewPersonalClassRequestCommand(current.Version, PersonalClassRequestStatus.NeedsChanges, "بررسی مجدد"));
        var sent = await PostAsync<PersonalClassRequestDto>(owner.Client, path + "/submit", new PersonalClassVersionCommand(changes.Version));
        Assert.Equal(1, sent.LatestSubmittedRevisionNumber);
        var events = await GetAsync<PersonalClassPage<PersonalClassDecisionDto>>(owner.Client, path + "/history");
        Assert.Equal(3, events.TotalCount);
        Assert.Equal(2, events.Items.Count(x => !x.HasSubmittedSnapshot && x.Revision == null));
        Assert.Equal(sent.SubmittedAtUtc, Assert.Single(events.Items, x => x.HasSubmittedSnapshot).Revision!.SubmittedAtUtc);
    }
}
