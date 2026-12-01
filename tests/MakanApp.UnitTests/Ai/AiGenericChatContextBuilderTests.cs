using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Organization;
using MakanApp.Application.Reports.Detailed;
using MakanApp.Domain.Assessment;
using MakanApp.Domain.Organization;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed partial class AiRoleContextBuilderTests
{
    [Fact]
    public async Task GenericStudentUsesRealRoleBuilderAndEnforcesProjectionLimits()
    {
        var context = OrganizationContext(OrganizationRole.Student); var learner = Guid.NewGuid();
        var classes = Enumerable.Range(0, 12).Select(i => new AiLearnerClassScope(Guid.NewGuid(), $"کلاس {i}", "ریاضی")).ToArray();
        var store = new FakeScopeStore { LearnerId = learner, LearnerClasses = classes };
        var reports = new FakeReports { StudentAssignments = Page(Enumerable.Range(0, 15).Select(i => new StudentAssignmentReportItem(
            Guid.NewGuid(), Guid.NewGuid(), classes[0].ClassId, "کلاس", "تمرین", AssignmentStatus.Published, NowUtc.AddDays(i),
            20, null, null, null, null, null, null)).ToArray()) };
        var builder = GenericBuilder(context, store, reports); var result = await builder.BuildAsync(context, learner, default);
        Assert.Equal(10, result.Subjects.Count); Assert.Equal(10, result.Homeworks.Count);
        Assert.All(result.Subjects, s => Assert.Equal("ریاضی", s["courseTitle"].GetString()));
        Assert.All(result.Homeworks, h => Assert.Equal("Published", h["status"].GetString()));
        var json = JsonSerializer.Serialize(result);
        foreach (var forbidden in new[] { "phone", "token", "password", "feedback", "moderation", "credential" })
            Assert.DoesNotContain(forbidden, json, StringComparison.OrdinalIgnoreCase);
        await builder.ReauthorizeAsync(context, learner, new(result.Subjects, result.Grades, result.Homeworks, result.Exams, result.Activity), default);
    }
    [Fact]
    public async Task GenericPersonalDoesNotHydrateAnyOrganizationFacts()
    {
        var context = OrganizationContext(OrganizationRole.Manager) with { WorkspaceType = WorkspaceType.Personal };
        var builder = GenericBuilder(context, new FakeScopeStore(), new FakeReports());
        Assert.Equal(AiAuthorizedContext.Empty, await builder.BuildAsync(context, null, default));
    }
    [Fact]
    public async Task GenericEmptyOrganizationPreservesGeneralChatWithoutInventingFacts()
    {
        var context = OrganizationContext(OrganizationRole.Manager);
        Assert.Equal(AiAuthorizedContext.Empty, await GenericBuilder(context, new(), new()).BuildAsync(context, null, default));
    }
    [Fact]
    public async Task GenericSelectedClassRequiresCurrentAuthorization()
    {
        var context = OrganizationContext(OrganizationRole.Student) with { AssistantClassId = Guid.NewGuid() };
        await Assert.ThrowsAsync<AiServiceException>(() => GenericBuilder(context, new(), new()).BuildAsync(context, Guid.NewGuid(), default));
    }
    [Fact]
    public async Task GenericSelectedClassFiltersBeforeRoleQueriesAndReturnsItsCourseTitle()
    {
        var selected = new AiLearnerClassScope(Guid.NewGuid(), "کلاس انتخابی", "فیزیک");
        var context = OrganizationContext(OrganizationRole.Student) with { AssistantClassId = selected.ClassId };
        var learner = Guid.NewGuid(); var store = new FakeScopeStore { LearnerId = learner, LearnerClass = selected, LearnerClasses = [selected] };
        var data = await GenericBuilder(context, store, new()).BuildAsync(context, learner, default);
        Assert.Equal(selected.ClassId.ToString("D"), Assert.Single(data.Subjects)["classId"].GetString());
    }
    [Fact]
    public async Task GenericParentRequiresExplicitChild()
    {
        var context = OrganizationContext(OrganizationRole.Parent);
        await Assert.ThrowsAsync<AiServiceException>(() => GenericBuilder(context, new(), new()).BuildAsync(context, null, default));
    }
    [Fact]
    public async Task GenericHistoryRefusesAClassWhoseRelationshipEnded()
    {
        var a = new AiLearnerClassScope(Guid.NewGuid(), "قدیمی", "درس");
        var b = new AiLearnerClassScope(Guid.NewGuid(), "جاری", "درس");
        var context = OrganizationContext(OrganizationRole.Teacher);
        var builder = GenericBuilder(context, new FakeScopeStore { LearnerClasses = [b] }, new());
        var error = await Assert.ThrowsAsync<AiServiceException>(() => builder.ReauthorizeHistoryAsync(context, null, [a.ClassId, b.ClassId], default));
        Assert.Equal(AiServiceErrorCodes.ContextNotAllowed, error.Code);
    }
    private static AiGenericChatContextBuilder GenericBuilder(AccessContext context, FakeScopeStore store, FakeReports reports)
    {
        var resolver = new FakeResolver(context); var clock = new FixedTimeProvider(NowUtc); var dashboard = new FakeDashboards();
        return new(store, new StudentContextBuilder(resolver, store, reports, clock), new ParentChildContextBuilder(resolver, reports, clock),
            new TeacherClassContextBuilder(resolver, reports, clock), new ManagerSchoolContextBuilder(resolver, dashboard, clock),
            new ManagerClassContextBuilder(resolver, reports, clock), dashboard, clock);
    }
}
