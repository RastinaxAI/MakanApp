using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Messaging;
using MakanApp.Application.Organization;
using MakanApp.Application.Platform;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Messaging;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Platform;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class CommercialSubscriptionEndpointsTests
{
    private const string ImportRoute = "/api/v1/organization/people/import/";
    private const string CsvHeader = "clientRowId,firstName,lastName,phone,role";
    private static string CsvRow(Guid id, string first, string last, string? phone, string role) => $"{id:D},{first},{last},{phone},{role}";
    private static string PeopleCsv(params string[] rows) => CsvHeader + "\r\n" + string.Join("\r\n", rows) + "\r\n";

    private static async Task<HttpResponseMessage> PeopleUpload(HttpClient client, string path, string csv, Guid? operation = null)
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        content.Headers.ContentType = new("text/csv");
        form.Add(content, "file", "test-fixture.csv");
        if (operation.HasValue) form.Add(new StringContent(operation.Value.ToString("D")), "clientOperationId");
        return await client.PostAsync(ImportRoute + path, form);
    }

    private static async Task<SchoolPeopleImportResult> Imported(Task<HttpResponseMessage> task)
    {
        using var response = await task;
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SchoolPeopleImportResult>(Json))!;
    }

    private async Task<TestActor> AcademyActorAsync(Guid org, OrganizationRole role)
    {
        var actor = await ActorAsync();
        if (role == OrganizationRole.Manager) await CompletePersonalMessagingProfile(actor);
        var membership = await factory.CreateMembershipAsync(actor.UserId, org, role);
        await SelectAsync(actor, membership.MembershipId, role);
        return actor;
    }

    [Fact]
    public async Task AcademyBulkPreviewHasNoSideEffectsAndExecuteReusesConsentAndRowIdentity()
    {
        var org = await factory.CreateOrganizationAsync("آموزشگاه بدون ظرفیت تاریخی");
        var manager = await AcademyActorAsync(org, OrganizationRole.Manager);
        var account = await ActorAsync();
        await CompletePersonalMessagingProfile(account);
        var teacherRow = Guid.NewGuid();
        var csv = PeopleCsv(CsvRow(Guid.NewGuid(), "دانشجو", "آزمون", account.Phone, "Student"),
            CsvRow(teacherRow, "مدرس", "آزمون", null, "Teacher"),
            CsvRow(Guid.NewGuid(), "نقش", "نامعتبر", null, "Manager"),
            CsvRow(Guid.NewGuid(), "تکراری", "آزمون", "00" + account.Phone[1..], "Student"),
            CsvRow(Guid.NewGuid(), "=1+1", "نامعتبر", null, "Student"));
        var preview = await Imported(PeopleUpload(manager.Client, "preview", csv));
        Assert.Equal(org, preview.OrganizationId);
        Assert.Null(preview.CapacityBefore.StudentLimit);
        Assert.Null(preview.CapacityBefore.TeacherLimit);
        Assert.Equal(SchoolImportRowStatus.ReadyForInvitation, preview.Rows[0].Status);
        Assert.Equal(SchoolImportRowStatus.ReadyForPerson, preview.Rows[1].Status);
        Assert.Equal(SchoolImportErrorCodes.InvalidRole, preview.Rows[2].Code);
        Assert.Equal(SchoolImportErrorCodes.DuplicateRow, preview.Rows[3].Code);
        Assert.Equal(SchoolImportErrorCodes.InvalidRow, preview.Rows[4].Code);
        Assert.All(preview.Rows, row => { Assert.Null(row.InvitationId); Assert.Null(row.OrganizationPersonId); });
        await WithDb(async db =>
        {
            Assert.False(await db.OrganizationPersons.AnyAsync(x => x.OrganizationId == org));
            Assert.False(await db.Invitations.AnyAsync(i => i.OrganizationId == org));
            Assert.False(await db.SchoolPeopleImportReceipts.AnyAsync(r => r.OrganizationId == org));
        });
        var id = Guid.NewGuid();
        var executed = await Imported(PeopleUpload(manager.Client, "execute", csv, id));
        Assert.False(executed.Replayed);
        var replay = await Imported(PeopleUpload(manager.Client, "execute", csv, id));
        Assert.True(replay.Replayed);
        Assert.Equal(executed.Rows.ToArray(), replay.Rows.ToArray());
        using var conflict = await PeopleUpload(manager.Client, "execute", csv.Replace("مدرس", "معلم"), id);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(SchoolImportErrorCodes.OperationConflict, await ProblemAsync(conflict));
        var entry = executed.Rows[1];
        Assert.Equal(SchoolImportRowStatus.PersonCreated, entry.Status);
        Assert.Equal(SchoolImportRowStatus.InvitationCreated, executed.Rows[0].Status);
        var invitationId = executed.Rows[0].InvitationId!.Value;
        await WithDb(async db =>
        {
            var person = await db.OrganizationPersons.SingleAsync(p => p.OrganizationId == org);
            Assert.Equal(teacherRow, person.CreationOperationId);
            Assert.Equal(OrganizationRole.Teacher, person.ImportedRoleIntent);
            Assert.False(await db.Users.AnyAsync(u => u.PersonId == person.PersonId));
            Assert.False(await db.TeacherAssignments.AnyAsync(t => t.OrganizationId == org));
            Assert.False(await db.Enrollments.AnyAsync(e => e.OrganizationId == org));
            Assert.False(await db.Memberships.AnyAsync(m => m.OrganizationId == org && m.UserId == account.UserId));
            Assert.False(await db.Subscriptions.AnyAsync(s => s.OrganizationId == org));
            Assert.Equal(account.UserId, (await db.Invitations.SingleAsync(i => i.Id == invitationId)).DestinationUserId);
            var audit = await db.AdminAuditLogs.SingleAsync(a => a.OrganizationId == org && a.Action == "organization.people.import");
            Assert.DoesNotContain(account.Phone, audit.AfterSummary);
        });
        var personalId = await factory.GetUserPersonIdAsync(account.UserId);
        using var accept = await account.Client.PostAsync($"/api/v1/invitations/{invitationId}/accept", null);
        accept.EnsureSuccessStatusCode();
        using var repeat = await account.Client.PostAsync($"/api/v1/invitations/{invitationId}/accept", null);
        repeat.EnsureSuccessStatusCode();
        Assert.Equal(personalId, await factory.GetUserPersonIdAsync(account.UserId));
        await WithDb(async db =>
        {
            Assert.Single(await db.Memberships.Where(m => m.OrganizationId == org && m.UserId == account.UserId).ToArrayAsync());
            Assert.Single(await db.UserCredentials.Where(c => c.UserId == account.UserId && c.Kind == CredentialKind.MobilePhone).ToArrayAsync());
            Assert.Single(await db.Invitations.Where(i => i.OrganizationId == org).ToArrayAsync());
        });
    }

    [Fact]
    public async Task AcademyBulkRejectsBadStructureOversizedFilesAndUnauthorizedWorkspace()
    {
        var org = await factory.CreateOrganizationAsync("محدودهٔ ورود گروهی");
        var manager = await AcademyActorAsync(org, OrganizationRole.Manager);
        var teacher = await AcademyActorAsync(org, OrganizationRole.Teacher);
        using var forbidden = await PeopleUpload(teacher.Client, "execute",
            PeopleCsv(CsvRow(Guid.NewGuid(), "آزمون", "معتبر", null, "Student")), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var bad = await PeopleUpload(manager.Client, "execute", PeopleCsv(
            CsvRow(Guid.NewGuid(), "آزمون", "معتبر", null, "Student"), "\"ردیف نامعتبر"), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(SchoolImportErrorCodes.InvalidFile, await ProblemAsync(bad));
        using var tooMany = await PeopleUpload(manager.Client, "execute",
            PeopleCsv(Enumerable.Range(0, 51).Select(_ => CsvRow(Guid.NewGuid(), "آزمون", "معتبر", null, "Student")).ToArray()), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooMany.StatusCode);
        Assert.Equal(SchoolImportErrorCodes.FileLimit, await ProblemAsync(tooMany));
        using var tooLarge = await PeopleUpload(manager.Client, "preview", new string('x', SchoolPeopleImportService.MaximumFileBytes + 1));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        await WithDb(async db =>
        {
            Assert.False(await db.OrganizationPersons.AnyAsync(x => x.OrganizationId == org));
            Assert.False(await db.SchoolPeopleImportReceipts.AnyAsync(x => x.OrganizationId == org));
        });
    }

    [Fact]
    public async Task AcademyBulkRechecksDiscoveryAndIsolatesSameOperationAcrossSchools()
    {
        var org = await factory.CreateOrganizationAsync("حریم خصوصی الف");
        var other = await factory.CreateOrganizationAsync("حریم خصوصی ب");
        var manager = await AcademyActorAsync(org, OrganizationRole.Manager);
        var external = await AcademyActorAsync(other, OrganizationRole.Manager);
        var user = await ActorAsync();
        await CompletePersonalMessagingProfile(user);
        var op = Guid.NewGuid();
        var key = Guid.NewGuid();
        var csv = PeopleCsv(CsvRow(key, "نام", "ورودی", user.Phone, "Student"));
        Assert.Equal(SchoolImportRowStatus.ReadyForInvitation, Assert.Single((await Imported(PeopleUpload(manager.Client, "preview", csv))).Rows).Status);
        var privacy = await GetAsync<MessagingPrivacySettingsResult>(user.Client, "/api/v1/messaging/privacy");
        using var hide = await user.Client.PutAsJsonAsync("/api/v1/messaging/privacy", new UpdateMessagingPrivacyCommand(
            privacy.DirectMessagesAudience, privacy.PhoneNumberVisibilityAudience, PrivacyAudience.Nobody,
            privacy.GroupInvitesAudience, privacy.Version), Json);
        hide.EnsureSuccessStatusCode();
        var first = await Imported(PeopleUpload(manager.Client, "execute", csv, op));
        var second = await Imported(PeopleUpload(external.Client, "execute", csv, op));
        var one = Assert.Single(first.Rows);
        var two = Assert.Single(second.Rows);
        Assert.Equal(SchoolImportRowStatus.PersonCreated, one.Status);
        Assert.Equal(SchoolImportRowStatus.PersonCreated, two.Status);
        Assert.NotEqual(one.OrganizationPersonId, two.OrganizationPersonId);
        using var cross = await external.Client.GetAsync($"/api/v1/organization/people/{one.OrganizationPersonId}");
        Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        await WithDb(async db =>
        {
            Assert.False(await db.Invitations.AnyAsync(i => i.DestinationUserId == user.UserId));
            var accountPerson = await db.Users.Where(u => u.Id == user.UserId).Select(u => u.PersonId).SingleAsync();
            Assert.False(await db.OrganizationPersons.AnyAsync(p => p.PersonId == accountPerson && (p.OrganizationId == org || p.OrganizationId == other)));
        });
    }

    [Fact]
    public async Task AcademySchoolCapacitySerializesImportsAndSettingsPreserveApprovedApplication()
    {
        using var free = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        using var manager = SessionClient(free, owner);
        using var reviewer = SessionClient(free, admin);
        var applicant = owner with { Client = manager };
        var platform = admin with { Client = reviewer };
        await CompleteSchoolManagerAsync(applicant);
        var draft = await SchoolDraftAsync(applicant);
        using var changeDraft = await manager.PutAsJsonAsync($"/api/v1/school-applications/{draft.Id}",
            new UpdateSchoolApplicationCommand(Guid.NewGuid(), draft.Version, draft.Data with { StudentCapacity = 1, TeacherCapacity = 0 }), Json);
        changeDraft.EnsureSuccessStatusCode();
        draft = (await changeDraft.Content.ReadFromJsonAsync<SchoolApplicationResult>(Json))!;
        var sent = await SchoolAction(applicant, draft, "submit");
        var review = await SchoolAction(platform, sent, "review", "بررسی");
        var approved = await SchoolAction(platform, review, "decisions", "تأیید", SchoolApplicationStatus.Approved, owner.UserId);
        var requested = await PostAsync<SchoolApplicationResult>(reviewer, $"/api/admin/v1/school-applications/{approved.Id}/provisioning/retry",
            new SchoolProvisioningRetryCommand(Guid.NewGuid(), approved.Version, "آماده‌سازی"));
        await using (var scope = free.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ISchoolProvisioningWorkHandler>().HandleAsync(
                JsonSerializer.Serialize(new { RequestId = requested.Progress!.ProvisioningRequestId }), default);
        var ready = await GetAsync<SchoolApplicationResult>(manager, $"/api/v1/school-applications/{approved.Id}");
        var org = ready.Progress!.OrganizationId!.Value;
        using var accept = await manager.PostAsync($"/api/v1/invitations/{ready.Progress.ManagerInvitationId}/accept", null);
        accept.EnsureSuccessStatusCode();
        var membership = await WithDb(db => db.Memberships.SingleAsync(m => m.OrganizationId == org && m.UserId == owner.UserId));
        await SelectAsync(applicant, membership.Id, OrganizationRole.Manager);

        var first = PeopleCsv(CsvRow(Guid.NewGuid(), "دانشجو", "اول", null, "Student"));
        var second = PeopleCsv(CsvRow(Guid.NewGuid(), "دانشجو", "دوم", null, "Student"),
            CsvRow(Guid.NewGuid(), "مدرس", "بدون ظرفیت", null, "Teacher"));
        var preview = await Imported(PeopleUpload(manager, "preview", second));
        Assert.Equal(1, preview.CapacityBefore.StudentLimit);
        Assert.Equal(0, preview.CapacityBefore.TeacherLimit);
        Assert.Equal(SchoolImportErrorCodes.CapacityReached, preview.Rows[1].Code);
        var raced = await Task.WhenAll(Imported(PeopleUpload(manager, "execute", first, Guid.NewGuid())),
            Imported(PeopleUpload(manager, "execute", second, Guid.NewGuid())));
        Assert.Single(raced.SelectMany(r => r.Rows), r => r.Status == SchoolImportRowStatus.PersonCreated);
        Assert.Equal(2, raced.SelectMany(r => r.Rows).Count(r => r.Code == SchoolImportErrorCodes.CapacityReached));
        var path = $"/api/v1/organizations/{org}/settings";
        var before = await GetAsync<SchoolSettingsResult>(manager, path);
        var command = new UpdateSchoolSettingsCommand(before.Version, "نام نمایشی تازه", "شرح", "قواعد", "۰۹۱۲۰۰۰۰۰۰۰", "ساختمان الف");
        using var invalid = await manager.PutAsJsonAsync(path, new { command.ExpectedVersion, command.Name,
            StudentCapacity = 900, initialManagerUserId = Guid.NewGuid(), legalIdentity = "تغییر" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var writes = await Task.WhenAll(manager.PutAsJsonAsync(path, command, Json),
            manager.PutAsJsonAsync(path, command with { Name = "نام دیگر" }, Json));
        try
        {
            Assert.Single(writes, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(writes, r => r.StatusCode == HttpStatusCode.PreconditionFailed);
        }
        finally { foreach (var response in writes) response.Dispose(); }
        var updated = await GetAsync<SchoolSettingsResult>(manager, path);
        Assert.Equal("+989120000000", updated.ContactPhone);
        Assert.Equal("قواعد", updated.Rules);
        Assert.NotEqual(before.Version, updated.Version);
        var historical = await GetAsync<SchoolApplicationResult>(manager, $"/api/v1/school-applications/{approved.Id}");
        Assert.Equal(approved.Data, historical.Data);
        Assert.Equal(approved.Documents.Select(d => d.FileAssetId), historical.Documents.Select(d => d.FileAssetId));
        using var stale = await manager.PutAsJsonAsync(path, command, Json);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var denied = await reviewer.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var otherOrg = await factory.CreateOrganizationAsync("محدودهٔ دیگر");
        using var cross = await manager.PutAsJsonAsync($"/api/v1/organizations/{otherOrg}/settings", command, Json);
        Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        await WithDb(async db =>
        {
            Assert.False(await db.Subscriptions.AnyAsync(x => x.OrganizationId == org));
            Assert.Single(await db.OrganizationPersons.Where(x => x.OrganizationId == org).ToArrayAsync());
            var audit = await db.AdminAuditLogs.SingleAsync(a => a.Action == "organization.settings.update" && a.OrganizationId == org);
            Assert.Equal(owner.UserId, audit.ActorUserId);
            Assert.Equal(owner.SessionId, audit.ActorSessionId);
            Assert.Equal(updated.UpdatedAtUtc, audit.OccurredAtUtc);
            Assert.Contains("ContactPhone", audit.AfterSummary);
            Assert.DoesNotContain(updated.ContactPhone!, audit.AfterSummary);
        });
    }
}
