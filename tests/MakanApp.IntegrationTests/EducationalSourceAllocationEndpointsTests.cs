using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Academic;
using MakanApp.Application.Commerce;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task SourceAllocationSharesOnePublishedVersionAndCourseGrantsNoPresentOrFutureClass()
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var control = new KnowledgeTransport();
        using var testHost = KnowledgeHost(control);
        using var host = testHost.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Commerce:EnforcementEnabled"] = "false" })));
        Assert.False(host.Services.GetRequiredService<CommercialOptions>().EnforcementEnabled);
        using var manager = KnowledgeClient(host, s.Manager);
        using var learner = KnowledgeClient(host, s.Student);
        var source = await PublishOrganizationSource(manager);
        var (person, period, course) = await SourceAllocationSchoolKeys(s);

        var catalog = await SetAllocation(manager, source.SourceId, SourceAllocationTarget.Course, course, 1);
        Assert.Equal(SourceAllocationStatus.Active, catalog.Status);
        Assert.Empty((await ReadClassSourceCatalog(learner, s.ClassId)).Items);
        var futureClass = await factory.CreateClassAsync(s.OrganizationId, period, course);
        await factory.CreateEnrollmentAsync(s.OrganizationId, futureClass, person);
        using (var denied = await learner.GetAsync($"/api/v1/sources/{source.SourceId}/content"))
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Empty((await ReadClassSourceCatalog(learner, futureClass)).Items);

        var first = await SetAllocation(manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1);
        var secondClass = await factory.CreateClassAsync(s.OrganizationId, period, course);
        await factory.CreateEnrollmentAsync(s.OrganizationId, secondClass, person);
        var second = await SetAllocation(manager, source.SourceId, SourceAllocationTarget.Class, secondClass, 1);
        Assert.NotEqual(first.Id, second.Id);
        foreach (var target in new[] { first, second })
        {
            var item = Assert.Single((await ReadClassSourceCatalog(learner, target.TargetId)).Items);
            Assert.Equal(source.SourceId, item.SourceId);
            Assert.Equal(source.File!.FileAssetId, item.File!.FileAssetId);
            Assert.Equal(new SourceAllocationAccess(target.Id, target.TargetId, 1), item.Allocation);
            Assert.False(item.Capabilities.CanCreateVersion);
        }
        Assert.Empty((await ReadClassSourceCatalog(learner, futureClass)).Items);
        using (var allowed = await learner.GetAsync($"/api/v1/files/{source.File!.FileAssetId}/content"))
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        using (var response = await manager.GetAsync($"/api/v1/sources/{source.SourceId}/allocations?page=1&pageSize=2"))
        {
            response.EnsureSuccessStatusCode();
            var page = (await response.Content.ReadFromJsonAsync<SourceAllocationPage>(JsonOptions))!;
            Assert.Equal(3, page.TotalCount);
            Assert.Equal(2, page.Items.Count);
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Equal(1, await db.EducationalSourceVersions.CountAsync(v => v.SourceId == source.SourceId));
        Assert.Equal(1, await db.FileAssets.CountAsync(f => f.OrganizationId == s.OrganizationId));
        Assert.False(await db.Subscriptions.AnyAsync(x => x.OwnerId == s.OrganizationId));
        Assert.False(await db.Orders.AnyAsync(x => x.OrganizationId == s.OrganizationId));
        Assert.Equal(0, control.Calls);
    }

    [Fact]
    public async Task SourceAllocationRequiresPublisherAndTargetTeacherAssignmentAndConcealsOtherOrganizations()
    {
        using var s = await CreateOfficialScenarioAsync(false);
        using var outsider = await CreateOfficialScenarioAsync(false);
        await SourceContract(SubscriptionOwner.Organization(s.OrganizationId), 10);
        var source = await SourcePublish(s.Teacher, await SourceCreate(s.Teacher,
            SourceCommand(EducationalSourceScope.Class, (await SourceUpload(s.Teacher, false)).Id, s.ClassId)));
        var target = await factory.CreateAcademicClassAsync(s.OrganizationId);
        using (var other = await PutAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, outsider.ClassId, 1))
            await ExpectSourceFailure(other, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        using (var foreign = await PutAllocation(outsider.Manager, source.SourceId, SourceAllocationTarget.Class, outsider.ClassId, 1))
            await ExpectSourceFailure(foreign, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        using (var denied = await PutAllocation(s.Teacher, source.SourceId, SourceAllocationTarget.Class, target.ClassId, 1))
            await ExpectSourceFailure(denied, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        using (var course = await PutAllocation(s.Teacher, source.SourceId, SourceAllocationTarget.Course, target.CourseId, 1))
            await ExpectSourceFailure(course, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        using (var denied = await PutAllocation(s.Student, source.SourceId, SourceAllocationTarget.Class, target.ClassId, 1))
            await ExpectSourceFailure(denied, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        var (_, teacherMembership) = await SelectScopedClass(s.Teacher, s.TeacherId, s.OrganizationId, OrganizationRole.Teacher, s.ClassId);
        var teaching = await factory.CreateTeacherAssignmentAsync(s.OrganizationId, target.ClassId, teacherMembership);
        var edge = await SetAllocation(s.Teacher, source.SourceId, SourceAllocationTarget.Class, target.ClassId, 1);
        Assert.Equal(s.TeacherId, edge.AssignedByUserId);
        await factory.EndTeacherAssignmentAsync(teaching);
        using (var denied = await PostRevoke(s.Teacher, source.SourceId, edge))
            await ExpectSourceFailure(denied, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        var revoked = await RevokeAllocation(s.Manager, source.SourceId, edge);
        Assert.Equal(s.ManagerId, revoked.RevokedByUserId);
        await factory.EndTeacherAssignmentAsync(s.TeacherAssignmentId);
        using var hidden = await s.Teacher.GetAsync($"/api/v1/sources/{source.SourceId}/allocations");
        await ExpectSourceFailure(hidden, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(PrivateLearningKind.TeacherPrivate)]
    [InlineData(PrivateLearningKind.StudentPersonal)]
    public async Task SourceAllocationDoesNotConvertAnyPersonalKindIntoClassContent(PrivateLearningKind? kind)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var teacher = kind != PrivateLearningKind.StudentPersonal;
        var owner = teacher ? s.Teacher : s.Student;
        await SourceContract(SubscriptionOwner.Individual(teacher ? s.TeacherId : s.StudentId), 10);
        var source = await SourcePublish(owner, await SourceCreate(owner,
            SourceCommand(EducationalSourceScope.Personal, (await SourceUpload(owner, true)).Id) with { PrivateKind = kind }));
        using (var denied = await PutAllocation(owner, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1))
            await ExpectSourceFailure(denied, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        using (var denied = await PutAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1))
            await ExpectSourceFailure(denied, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        using var own = await owner.GetAsync($"/api/v1/sources/{source.SourceId}");
        own.EnsureSuccessStatusCode();
        Assert.Equal(kind, (await own.Content.ReadFromJsonAsync<EducationalSourceResult>(JsonOptions))!.PrivateKind);
    }

    [Fact]
    public async Task SourceAllocationPinsTheCurrentPublicationAndRequiresExplicitVersionedReallocation()
    {
        using var s = await CreateOfficialScenarioAsync(false);
        await SourceContract(SubscriptionOwner.Organization(s.OrganizationId), 10);
        var source = await PublishOrganizationSource(s.Manager);
        var allocation = await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1);
        var nextFile = await SourceUpload(s.Manager, false);
        using var next = await s.Manager.PostAsJsonAsync($"/api/v1/sources/{source.SourceId}/versions",
            new CreateSourceVersionCommand(nextFile.Id, "نسخهٔ دوم", null, source.Version, "نسخهٔ تازه"), JsonOptions);
        next.EnsureSuccessStatusCode();
        var draft = (await next.Content.ReadFromJsonAsync<EducationalSourceResult>(JsonOptions))!;
        Assert.Equal(1, Assert.Single((await ReadClassSourceCatalog(s.Student, s.ClassId)).Items).Revision);
        using (var invalid = await PutAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 2, allocation.Version))
            await ExpectSourceFailure(invalid, HttpStatusCode.Conflict, SourceErrorCodes.NotReady);
        using (var denied = await s.Student.GetAsync($"/api/v1/sources/{source.SourceId}?revision=2"))
            await ExpectSourceFailure(denied, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        await SourcePublish(s.Manager, draft);
        using (var unavailable = await s.Student.GetAsync($"/api/v1/files/{source.File!.FileAssetId}/content"))
            Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
        Assert.Empty((await ReadClassSourceCatalog(s.Student, s.ClassId)).Items);
        using (var list = await s.Manager.GetAsync($"/api/v1/sources/{source.SourceId}/allocations"))
            Assert.Equal(SourceAllocationStatus.Superseded,
                Assert.Single((await list.Content.ReadFromJsonAsync<SourceAllocationPage>(JsonOptions))!.Items).Status);
        using (var stale = await PutAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 2, "AAAAAAAAAAA="))
            await ExpectSourceFailure(stale, HttpStatusCode.Conflict, SourceErrorCodes.Conflict);
        var revised = await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 2, allocation.Version);
        Assert.Equal(allocation.Id, revised.Id);
        Assert.NotEqual(allocation.Version, revised.Version);
        var item = Assert.Single((await ReadClassSourceCatalog(s.Student, s.ClassId)).Items);
        Assert.Equal(2, item.Revision);
        Assert.Equal(nextFile.Id, item.File!.FileAssetId);
        using var old = await s.Student.GetAsync($"/api/v1/sources/{source.SourceId}/content?revision=1");
        await ExpectSourceFailure(old, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
    }

    [Theory]
    [InlineData(SourceSafetyStatus.Rejected)]
    [InlineData(SourceSafetyStatus.ReviewRequired)]
    public async Task SourceAllocationSafetyDecisionBlocksReadsAndNewGrants(SourceSafetyStatus safety)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        await SourceContract(SubscriptionOwner.Organization(s.OrganizationId), 10);
        var source = await PublishOrganizationSource(s.Manager);
        await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        (await db.EducationalSourceVersions.SingleAsync(v => v.SourceId == source.SourceId)).RecordFileValidation(safety);
        await db.SaveChangesAsync();
        Assert.Empty((await ReadClassSourceCatalog(s.Student, s.ClassId)).Items);
        using var read = await s.Student.GetAsync($"/api/v1/sources/{source.SourceId}");
        await ExpectSourceFailure(read, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        var next = await factory.CreateAcademicClassAsync(s.OrganizationId);
        using var put = await PutAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, next.ClassId, 1);
        await ExpectSourceFailure(put, HttpStatusCode.Conflict, SourceErrorCodes.NotReady);
    }

    [Fact]
    public async Task SourceAllocationParallelAssignAndRevokePreserveAnIndependentGrant()
    {
        using var s = await CreateOfficialScenarioAsync(false);
        await SourceContract(SubscriptionOwner.Organization(s.OrganizationId), 10);
        var source = await PublishOrganizationSource(s.Manager);
        var (person, period, course) = await SourceAllocationSchoolKeys(s);
        var other = await factory.CreateClassAsync(s.OrganizationId, period, course);
        var enrollment = await factory.CreateEnrollmentAsync(s.OrganizationId, other, person);
        var concurrent = await Task.WhenAll(
            SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1),
            SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1));
        Assert.Equal(concurrent[0].Id, concurrent[1].Id);
        Assert.Single(concurrent, x => x.Replayed);
        var independent = await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, other, 1);
        var revocations = await Task.WhenAll(
            RevokeAllocation(s.Manager, source.SourceId, concurrent[0]),
            RevokeAllocation(s.Manager, source.SourceId, concurrent[0]));
        Assert.All(revocations, r => Assert.Equal(SourceAllocationStatus.Revoked, r.Status));
        Assert.Single(revocations, r => r.Replayed);
        Assert.Empty((await ReadClassSourceCatalog(s.Student, s.ClassId)).Items);
        Assert.Equal(independent.Id, Assert.Single((await ReadClassSourceCatalog(s.Student, other)).Items).Allocation!.Id);
        using (var allowed = await s.Student.GetAsync($"/api/v1/sources/{source.SourceId}/content"))
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        using (var delayed = await PutAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1, concurrent[0].Version))
            await ExpectSourceFailure(delayed, HttpStatusCode.Conflict, SourceErrorCodes.Conflict);
        await factory.EndEnrollmentAsync(enrollment);
        using (var denied = await s.Student.GetAsync($"/api/v1/files/{source.File!.FileAssetId}/content"))
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var retained = await s.Manager.GetAsync($"/api/v1/sources/{source.SourceId}/content");
        retained.EnsureSuccessStatusCode();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Equal(2, await db.EducationalSourceAllocations.CountAsync(a => a.SourceId == source.SourceId));
        Assert.Equal(1, await db.AdminAuditLogs.CountAsync(a => a.Action == "knowledge.allocation.revoke" && a.TargetId == concurrent[0].Id.ToString("D")));
    }

    [Fact]
    public async Task SourceAllocationCannotGiveNewAccessToCompletedOrArchivedClassOrArchivedCourse()
    {
        using var s = await CreateOfficialScenarioAsync(false);
        await SourceContract(SubscriptionOwner.Organization(s.OrganizationId), 10);
        var source = await PublishOrganizationSource(s.Manager);
        var other = await PublishOrganizationSource(s.Manager);
        var allocation = await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1);
        var (_, period, course) = await SourceAllocationSchoolKeys(s);
        var classUrl = $"/api/v1/academic/classes/{s.ClassId}";
        var current = Assert.Single((await s.Manager.GetFromJsonAsync<ClassResult[]>($"/api/v1/academic/classes?classId={s.ClassId}", JsonOptions))!);
        foreach (var action in new[] { "complete", "archive" })
        {
            using var response = await s.Manager.PostAsJsonAsync(classUrl + "/" + action,
                new AcademicLifecycleCommand(current.Version, "آزمون تاریخچه"), JsonOptions);
            response.EnsureSuccessStatusCode();
            current = (await response.Content.ReadFromJsonAsync<ClassResult>(JsonOptions))!;
            using var put = await PutAllocation(s.Manager, other.SourceId, SourceAllocationTarget.Class, s.ClassId, 1);
            await ExpectSourceFailure(put, HttpStatusCode.Conflict, SourceErrorCodes.NotReady);
            using var content = await s.Student.GetAsync($"/api/v1/sources/{source.SourceId}/content");
            await ExpectSourceFailure(content, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        }
        Assert.Equal(ClassStatus.Archived, current.Status);
        var courseUrl = $"/api/v1/academic/courses/{course}";
        var courseResult = (await s.Manager.GetFromJsonAsync<CourseResult>(courseUrl, JsonOptions))!;
        using (var result = await s.Manager.PostAsJsonAsync(courseUrl + "/archive",
            new AcademicLifecycleCommand(courseResult.Version, "آزمون درس"), JsonOptions)) result.EnsureSuccessStatusCode();
        var periodUrl = $"/api/v1/academic/periods/{period}";
        var periodResult = (await s.Manager.GetFromJsonAsync<AcademicPeriodResult>(periodUrl, JsonOptions))!;
        using (var closed = await s.Manager.PostAsJsonAsync(periodUrl + "/close",
            new AcademicLifecycleCommand(periodResult.Version, "آزمون ترم"), JsonOptions)) closed.EnsureSuccessStatusCode();
        using var coursePut = await PutAllocation(s.Manager, other.SourceId, SourceAllocationTarget.Course, course, 1);
        await ExpectSourceFailure(coursePut, HttpStatusCode.Conflict, SourceErrorCodes.NotReady);
        Assert.Equal(SourceAllocationStatus.Revoked, (await RevokeAllocation(s.Manager, source.SourceId, allocation)).Status);
    }

    private async Task<(Guid Person, Guid Period, Guid Course)> SourceAllocationSchoolKeys(OfficialScenario s)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var context = await db.Classes.Where(c => c.Id == s.ClassId).Select(c => new { c.AcademicPeriodId, c.CourseId }).SingleAsync();
        var person = await db.Enrollments.Where(x => x.Id == s.EnrollmentId).Select(x => x.LearnerOrganizationPersonId).SingleAsync();
        return (person, context.AcademicPeriodId, context.CourseId);
    }

    private async Task<EducationalSourceResult> PublishOrganizationSource(HttpClient manager) =>
        await SourcePublish(manager, await SourceCreate(manager,
            SourceCommand(EducationalSourceScope.Organization, (await SourceUpload(manager, false)).Id)));

    private static async Task<SourcePage> ReadClassSourceCatalog(HttpClient learner, Guid cls) =>
        (await learner.GetFromJsonAsync<SourcePage>($"/api/v1/sources?scope=Class&classId={cls:D}", JsonOptions))!;

    private static Task<HttpResponseMessage> PutAllocation(HttpClient manager, Guid sourceId, SourceAllocationTarget target, Guid targetId,
        int version, string? expected = null) =>
        manager.PutAsJsonAsync($"/api/v1/sources/{sourceId}/allocations/{target}/{targetId}",
            new SetSourceAllocationCommand(version, expected, "تخصیص آزمایشی"), JsonOptions);

    private static async Task<SourceAllocationResult> SetAllocation(HttpClient manager, Guid sourceId, SourceAllocationTarget target,
        Guid targetId, int version, string? expected = null)
    {
        using var result = await PutAllocation(manager, sourceId, target, targetId, version, expected);
        Assert.True(result.IsSuccessStatusCode, $"Source allocation returned {(int)result.StatusCode} / {await ReadProblemCodeIfError(result)}");
        return (await result.Content.ReadFromJsonAsync<SourceAllocationResult>(JsonOptions))!;
    }

    private static Task<string?> ReadProblemCodeIfError(HttpResponseMessage response) =>
        response.IsSuccessStatusCode ? Task.FromResult<string?>(null) : ReadProblemCodeAsync(response);

    private static Task<HttpResponseMessage> PostRevoke(HttpClient manager, Guid sourceId, SourceAllocationResult allocation) =>
        manager.PostAsJsonAsync($"/api/v1/sources/{sourceId}/allocations/{allocation.Id}/revoke",
            new SourceMutationCommand(allocation.Version, "لغو آزمایشی"), JsonOptions);

    private static async Task<SourceAllocationResult> RevokeAllocation(HttpClient manager, Guid sourceId, SourceAllocationResult allocation)
    {
        using var response = await PostRevoke(manager, sourceId, allocation);
        Assert.True(response.IsSuccessStatusCode, $"Source allocation revoke returned {(int)response.StatusCode} / {await ReadProblemCodeIfError(response)}");
        return (await response.Content.ReadFromJsonAsync<SourceAllocationResult>(JsonOptions))!;
    }

    private static async Task ExpectSourceFailure(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await ReadProblemCodeAsync(response));
    }
}
