using System.Data.Common;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Assessment;
using MakanApp.Infrastructure.Ai;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class AiChatEndpointsTests
{
    [Theory][InlineData(OrganizationRole.Student)][InlineData(OrganizationRole.Parent)]
    public async Task GenericHydrationUpcomingSelectionIsBoundedWhileLatestReleasedGradeHasItsOwnWindow(OrganizationRole role)
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, role);
        Guid enrollment; Guid author;
        await using (var scope = factory.Services.CreateAsyncScope()) {
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            enrollment = await db.Enrollments.Where(x => x.ClassId == scenario.Classes[0] && x.LearnerOrganizationPersonId == scenario.Learner).Select(x => x.Id).SingleAsync();
            author = (await db.Assignments.SingleAsync(x => x.Id == scenario.ReleasedAssignment)).CreatedByMembershipId!.Value; }
        for (var i = 0; i < 12; i++) await factory.CreateDashboardAssignmentAsync(scenario.Organization, scenario.Classes[0], enrollment, author,
            DateTime.UtcNow.AddDays(10 + i), "fixture later " + i);
        var farReleased = await factory.CreateDashboardAssignmentAsync(scenario.Organization, scenario.Classes[0], enrollment, author,
            DateTime.UtcNow.AddDays(100), "fixture distant grade", DashboardAssignmentSeedState.Released);
        await factory.CreateDashboardExamAsync(scenario.Organization, scenario.Classes[0], enrollment, author,
            DateTime.UtcNow.AddDays(100), DateTime.UtcNow.AddDays(101), "fixture far exam");
        await HydrationChat(client); var data = factory.AiService.LastRequest!.Context;
        Assert.Equal(10, data.Homeworks.Count); Assert.DoesNotContain(data.Homeworks, x => x["assignmentId"].GetString() == farReleased.AssignmentId.ToString());
        Assert.Contains(data.Grades, x => x["assessmentId"].GetString() == farReleased.AssignmentId.ToString());
        Assert.Equal("آزمون آینده مصنوعی", data.Exams.First()["title"].GetString());
        Assert.Equal("منتشرشده مصنوعی", data.Homeworks.First()["title"].GetString());
    }
    [Fact]
    public async Task GenericHydrationClassProjectionUsesOneBoundedSqlReadAndNoTrackedEntities()
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, OrganizationRole.Manager);
        for (var i = 0; i < 11; i++) await factory.CreateAcademicClassAsync(scenario.Organization);
        await using var scope = factory.Services.CreateAsyncScope(); var existing = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var observer = new HydrationSqlCounter(); var options = new DbContextOptionsBuilder<MakanDbContext>()
            .UseSqlServer(existing.Database.GetConnectionString()).AddInterceptors(observer).Options;
        await using var db = new MakanDbContext(options);
        var context = (await client.GetFromJsonAsync<MakanApp.Application.Organization.AccessContext>("/api/v1/workspaces/current", JsonOptions))!;
        var rows = await new EfAiScopeStore(db).GetAuthorizedChatClassesAsync(context, null, null, 10, default);
        Assert.Equal(10, rows.Count); Assert.Equal(1, observer.Reads); Assert.True(observer.Bounded); Assert.Empty(db.ChangeTracker.Entries());
        Assert.All(rows, x => { Assert.False(string.IsNullOrWhiteSpace(x.ClassTitle)); Assert.False(string.IsNullOrWhiteSpace(x.CourseTitle)); });
    }
    [Theory][InlineData(OrganizationRole.Student)][InlineData(OrganizationRole.Parent)]
    public async Task GenericHydrationProjectsLatestPublishedExamVersionWithoutDuplicatingHistoricalDefinition(OrganizationRole role)
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, role);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            var exam = await db.Exams.SingleAsync(x => x.OrganizationId == scenario.Organization);
            var previous = await db.ExamVersions.SingleAsync(x => x.ExamId == exam.Id);
            var questions = await db.QuestionVersions.Include(x => x.Options).Where(x => x.ExamVersionId == previous.Id).ToArrayAsync();
            var now = DateTime.UtcNow; var next = previous.CreateNextDraft(exam.StartNextDraft(previous.VersionNumber), previous.CreatedByMembershipId!.Value, now);
            next.UpdateDraft("نسخه جدید آزمون مصنوعی", null, now.AddDays(3), now.AddDays(4), 30, 1, 20, ExamRandomizationPolicy.None, now);
            var copies = questions.Select(x => x.CopyTo(next.Id, now)).ToArray(); next.Publish(copies, now); exam.PublishCurrentVersion(next.VersionNumber);
            db.ExamVersions.Add(next); db.QuestionVersions.AddRange(copies); await db.SaveChangesAsync();
        }
        await HydrationChat(client); var projected = Assert.Single(factory.AiService.LastRequest!.Context.Exams);
        Assert.Equal("نسخه جدید آزمون مصنوعی", projected["title"].GetString());
        await using var verify = factory.Services.CreateAsyncScope();
        Assert.Equal(2, await verify.ServiceProvider.GetRequiredService<MakanDbContext>().ExamVersions.CountAsync(x => x.OrganizationId == scenario.Organization));
    }

    private sealed class HydrationSqlCounter : DbCommandInterceptor
    {
        public int Reads { get; private set; } public bool Bounded { get; private set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (command.CommandText.Contains("AiGenericAuthorizedClasses", StringComparison.Ordinal)) {
                Reads++; Bounded = command.CommandText.Contains("TOP(", StringComparison.OrdinalIgnoreCase) && command.CommandText.Contains("WHERE", StringComparison.OrdinalIgnoreCase); }
            return ValueTask.FromResult(result);
        }
    }
}
