using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Academic;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class AcademicEndpointsTests
{
    private static async Task<T> AcademyResult<T>(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        response.EnsureSuccessStatusCode();
        return await ReadRequiredAsync<T>(response);
    }

    private static async Task AssertAcademyError(Task<HttpResponseMessage> request, HttpStatusCode status, string code)
    {
        using var response = await request;
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await ReadProblemCodeAsync(response));
    }

    private static async Task<ClassResult> AcademyClass(HttpClient client, Guid id) =>
        Assert.Single((await client.GetFromJsonAsync<ClassResult[]>($"/api/v1/academic/classes?classId={id}", JsonOptions))!);

    private static Task<ClassResult> AcademyTransition(HttpClient client, ClassResult classroom, string action) =>
        AcademyResult<ClassResult>(client.PostAsJsonAsync($"/api/v1/academic/classes/{classroom.Id}/{action}",
            new AcademicLifecycleCommand(classroom.Version, "تعیین تکلیف کلاس"), JsonOptions));

    [Fact]
    public async Task AcademyTermEditRejectsStaleAndConcurrentVersionsAndHidesOtherOrganizations()
    {
        using var client = factory.CreateClient();
        var manager = await CreateManagerAsync(client);
        var id = await factory.CreateAcademicPeriodAsync(manager.OrganizationId);
        var path = $"/api/v1/academic/periods/{id}";
        var term = (await client.GetFromJsonAsync<AcademicPeriodResult>(path, JsonOptions))!;
        var edit = new UpdateAcademicPeriodCommand("ترم تازه", term.StartDate, term.EndDate, term.Version, "متن");
        await AssertAcademyError(client.PatchAsJsonAsync(path, edit with { StartDate = edit.EndDate }, JsonOptions),
            HttpStatusCode.BadRequest, AcademicErrorCodes.AcademicPeriodInvalid);
        using var outsider = factory.CreateClient();
        await CreateManagerAsync(outsider);
        await AssertAcademyError(outsider.PatchAsJsonAsync(path, edit, JsonOptions), HttpStatusCode.NotFound, AcademicErrorCodes.AcademicPeriodNotFound);

        var attempts = await Task.WhenAll(client.PatchAsJsonAsync(path, edit, JsonOptions),
            client.PatchAsJsonAsync(path, edit with { Title = "ترم دوم" }, JsonOptions));
        try
        {
            var winner = Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.OK);
            var revised = await ReadRequiredAsync<AcademicPeriodResult>(winner);
            Assert.Equal("متن", revised.Description);
            Assert.NotEqual(term.Version, revised.Version);
            Assert.Equal(AcademicErrorCodes.ConcurrencyConflict, await ReadProblemCodeAsync(
                Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.PreconditionFailed)));
            await AssertAcademyError(client.PatchAsJsonAsync(path, edit, JsonOptions),
                HttpStatusCode.PreconditionFailed, AcademicErrorCodes.ConcurrencyConflict);
        }
        finally { DisposeResponses(attempts); }
    }

    [Fact]
    public async Task AcademyPeriodRejectsCuttingOffDependentSessionAndClosesOnlyAfterClassesResolve()
    {
        using var client = factory.CreateClient();
        var manager = await CreateManagerAsync(client);
        var data = await factory.CreateAcademicClassAsync(manager.OrganizationId);
        var draft = await factory.CreateClassAsync(manager.OrganizationId, data.PeriodId, data.CourseId, active: false);
        var path = $"/api/v1/academic/periods/{data.PeriodId}";
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var future = now.AddDays(2);
        var session = await AcademyResult<SessionResult>(client.PostAsJsonAsync($"/api/v1/academic/classes/{data.ClassId}/sessions",
            new CreateSessionCommand("جلسهٔ وابسته", future, future.AddHours(1), "UTC", null), JsonOptions));
        var period = (await client.GetFromJsonAsync<AcademicPeriodResult>(path, JsonOptions))!;
        var command = new AcademicLifecycleCommand(period.Version, "پایان ترم");
        await AssertAcademyError(client.PatchAsJsonAsync(path,
            new UpdateAcademicPeriodCommand(period.Title, DateOnly.FromDateTime(future.AddDays(1)), DateOnly.FromDateTime(future.AddDays(4)),
                period.Version), JsonOptions), HttpStatusCode.Conflict, AcademicLifecycleErrorCodes.PeriodDateConflict);
        await AssertAcademyError(client.PostAsJsonAsync(path + "/close", command, JsonOptions), HttpStatusCode.Conflict,
            AcademicLifecycleErrorCodes.PeriodHasUnresolvedClasses);
        var classroom = await AcademyClass(client, data.ClassId);
        await AssertAcademyError(client.PostAsJsonAsync($"/api/v1/academic/classes/{classroom.Id}/complete",
            new AcademicLifecycleCommand(classroom.Version, "پایان کلاس"), JsonOptions), HttpStatusCode.Conflict,
            AcademicLifecycleErrorCodes.ClassHasScheduledSessions);
        var cancelled = await AcademyResult<SessionResult>(client.PostAsJsonAsync($"/api/v1/academic/sessions/{session.Id}/cancel",
            new SessionVersionCommand(session.RowVersion), JsonOptions));
        Assert.Equal(SessionStatus.Cancelled, cancelled.Status);
        Assert.Equal(ClassStatus.Completed, (await AcademyTransition(client, classroom, "complete")).Status);
        await AssertAcademyError(client.PostAsJsonAsync(path + "/close", command, JsonOptions), HttpStatusCode.Conflict,
            AcademicLifecycleErrorCodes.PeriodHasUnresolvedClasses);
        Assert.Equal(ClassStatus.Archived, (await AcademyTransition(client, await AcademyClass(client, draft), "archive")).Status);
        var closed = await AcademyResult<AcademicPeriodResult>(client.PostAsJsonAsync(path + "/close", command, JsonOptions));
        Assert.Equal(AcademicPeriodStatus.Closed, closed.Status);
        var historic = await client.GetFromJsonAsync<SchoolPage<AcademicPeriodResult>>("/api/v1/academic/periods?status=Closed", JsonOptions);
        Assert.Contains(historic!.Items, p => p.Id == period.Id);
        Assert.Equal(SessionStatus.Cancelled,
            (await client.GetFromJsonAsync<SessionResult>($"/api/v1/academic/sessions/{session.Id}", JsonOptions))!.Status);
        await AssertAcademyError(client.PatchAsJsonAsync(path,
            new UpdateAcademicPeriodCommand("ترم تغییر‌یافته", period.StartDate, period.EndDate, closed.Version), JsonOptions),
            HttpStatusCode.Conflict, AcademicLifecycleErrorCodes.PeriodClosed);
        await AssertAcademyError(client.PostAsJsonAsync("/api/v1/academic/classes",
            new CreateClassCommand(data.PeriodId, data.CourseId, "کلاس جدید", 5, true, Guid.NewGuid()), JsonOptions),
            HttpStatusCode.NotFound, AcademicErrorCodes.AcademicPeriodNotFound);
    }

    [Fact]
    public async Task AcademyCourseUpdatesAreScopedAndArchiveDoesNotRemoveHistoricalClasses()
    {
        using var client = factory.CreateClient();
        var manager = await CreateManagerAsync(client);
        var data = await factory.CreateAcademicClassAsync(manager.OrganizationId);
        var path = $"/api/v1/academic/courses/{data.CourseId}";
        var course = (await client.GetFromJsonAsync<CourseResult>(path, JsonOptions))!;
        var edit = new UpdateCourseCommand("درس فارسی", course.Version, "شرح درس");
        await AssertAcademyError(client.PatchAsJsonAsync(path, edit with { Description = new string('x', 4001) }, JsonOptions),
            HttpStatusCode.BadRequest, AcademicErrorCodes.CourseInvalid);
        using var teacher = factory.CreateClient();
        var account = await CreateAuthenticatedUserAsync(teacher);
        var member = await factory.CreateMembershipAsync(account.User.Id, manager.OrganizationId, OrganizationRole.Teacher);
        UseBearerToken(teacher, account.AccessToken);
        using var chosen = await SelectWorkspaceAsync(teacher, member.MembershipId, OrganizationRole.Teacher);
        chosen.EnsureSuccessStatusCode();
        await AssertAcademyError(teacher.PatchAsJsonAsync(path, edit, JsonOptions), HttpStatusCode.Forbidden, AcademicErrorCodes.ManagerRoleRequired);
        var attempts = await Task.WhenAll(client.PatchAsJsonAsync(path, edit, JsonOptions),
            client.PatchAsJsonAsync(path, edit with { Title = "درس دیگر" }, JsonOptions));
        CourseResult modified;
        try
        {
            modified = await ReadRequiredAsync<CourseResult>(Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.OK));
            Assert.Equal(AcademicErrorCodes.ConcurrencyConflict, await ReadProblemCodeAsync(
                Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.PreconditionFailed)));
        }
        finally { DisposeResponses(attempts); }
        var command = new AcademicLifecycleCommand(modified.Version, "بایگانی درس");
        await AssertAcademyError(client.PostAsJsonAsync(path + "/archive", command, JsonOptions), HttpStatusCode.Conflict,
            AcademicLifecycleErrorCodes.CourseHasUnresolvedClasses);
        await AcademyTransition(client, await AcademyClass(client, data.ClassId), "complete");
        var archived = await AcademyResult<CourseResult>(client.PostAsJsonAsync(path + "/archive", command, JsonOptions));
        Assert.Equal(CourseStatus.Archived, archived.Status);
        Assert.Equal("شرح درس", archived.Description);
        Assert.Equal(CourseStatus.Archived, (await client.GetFromJsonAsync<CourseResult>(path, JsonOptions))!.Status);
        Assert.Equal(archived.Title, (await AcademyClass(client, data.ClassId)).CourseTitle);
        await AssertAcademyError(client.PostAsJsonAsync("/api/v1/academic/classes",
            new CreateClassCommand(data.PeriodId, data.CourseId, "کلاس تازه", 10, true, Guid.NewGuid()), JsonOptions),
            HttpStatusCode.NotFound, AcademicErrorCodes.CourseNotFound);
        using var external = factory.CreateClient();
        await CreateManagerAsync(external);
        await AssertAcademyError(external.PostAsJsonAsync(path + "/archive", command, JsonOptions),
            HttpStatusCode.NotFound, AcademicErrorCodes.CourseNotFound);
        var unused = await factory.CreateCourseAsync(manager.OrganizationId);
        var unusedPath = $"/api/v1/academic/courses/{unused}";
        var unusedCourse = (await client.GetFromJsonAsync<CourseResult>(unusedPath, JsonOptions))!;
        Assert.Equal(CourseStatus.Archived, (await AcademyResult<CourseResult>(client.PostAsJsonAsync(unusedPath + "/archive",
            new AcademicLifecycleCommand(unusedCourse.Version, "درس بدون کلاس"), JsonOptions))).Status);
    }

    [Fact]
    public async Task AcademyClassTerminalTransitionsSerializePreserveRosterAndPreventNewWork()
    {
        using var client = factory.CreateClient();
        var manager = await CreateManagerAsync(client);
        var data = await factory.CreateAcademicClassAsync(manager.OrganizationId);
        var classId = data.ClassId;
        var path = $"/api/v1/academic/classes/{classId}";
        var classroom = await AcademyClass(client, classId);
        var person = (await factory.CreateOrganizationPersonsAsync(manager.OrganizationId, 1)).Single();
        var enrollment = await factory.CreateEnrollmentAsync(manager.OrganizationId, classId, person);
        var command = new AcademicLifecycleCommand(classroom.Version, "پایان");
        using var outsider = factory.CreateClient();
        await CreateManagerAsync(outsider);
        await AssertAcademyError(outsider.PostAsJsonAsync(path + "/complete", command, JsonOptions),
            HttpStatusCode.NotFound, AcademicErrorCodes.ClassNotFound);
        using var plain = factory.CreateClient();
        var personal = await CreateAuthenticatedUserAsync(plain);
        UseBearerToken(plain, personal.AccessToken);
        await AssertAcademyError(plain.PostAsJsonAsync(path + "/complete", command, JsonOptions),
            HttpStatusCode.Forbidden, AcademicErrorCodes.ManagerRoleRequired);
        await AssertAcademyError(client.PostAsJsonAsync(path + "/archive", command, JsonOptions),
            HttpStatusCode.Conflict, AcademicLifecycleErrorCodes.ClassLifecycleConflict);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsJsonAsync(path + "/complete", command, JsonOptions)));
        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.PreconditionFailed);
        }
        finally { DisposeResponses(responses); }
        var completed = await AcademyClass(client, classId);
        Assert.Equal(ClassStatus.Completed, completed.Status);
        var newPerson = (await factory.CreateOrganizationPersonsAsync(manager.OrganizationId, 1)).Single();
        await AssertAcademyError(client.PostAsJsonAsync(path + "/enrollments", new EnrollLearnerCommand(newPerson), JsonOptions),
            HttpStatusCode.Conflict, AcademicErrorCodes.ClassNotActive);
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        await AssertAcademyError(client.PostAsJsonAsync(path + "/sessions", new CreateSessionCommand("جلسه", now.AddHours(1),
            now.AddHours(2), "UTC", null), JsonOptions), HttpStatusCode.Conflict, AcademicErrorCodes.ClassNotActive);
        var archived = await AcademyTransition(client, completed, "archive");
        Assert.Equal(classId, archived.Id);
        Assert.Equal(ClassStatus.Archived, archived.Status);
        await AssertAcademyError(client.PostAsJsonAsync(path + "/activate", new ActivateClassCommand(archived.Version), JsonOptions),
            HttpStatusCode.Conflict, AcademicErrorCodes.ClassSettingsConflict);
        Assert.Equal(EnrollmentStatus.Active, await factory.GetEnrollmentStatusAsync(enrollment));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Single(await db.AdminAuditLogs.Where(a => a.Action == "organization.class.complete" && a.TargetId == classId.ToString()).ToArrayAsync());
        Assert.Single(await db.AdminAuditLogs.Where(a => a.Action == "organization.class.archive" && a.TargetId == classId.ToString()).ToArrayAsync());
    }
}
