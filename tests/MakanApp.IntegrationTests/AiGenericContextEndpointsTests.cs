using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Identity;
using MakanApp.Application.Organization;
using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class AiChatEndpointsTests
{
    [Theory]
    [InlineData(OrganizationRole.Student)][InlineData(OrganizationRole.Parent)]
    public async Task GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades(OrganizationRole role)
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, role);
        var response = await HydrationChat(client); var wire = Assert.IsType<AiChatRequest>(factory.AiService.LastRequest);
        Assert.Equal(scenario.Learner.ToString(), wire.Scope.StudentId); Assert.NotEqual(scenario.User.ToString(), wire.Scope.StudentId);
        Assert.Equal(scenario.Classes.Order(), wire.Context.Subjects.Select(x => Guid.Parse(x["classId"].GetString()!)).Order());
        Assert.All(wire.Context.Subjects, x => { Assert.False(string.IsNullOrWhiteSpace(x["title"].GetString())); Assert.True(x.ContainsKey("courseTitle")); });
        Assert.Contains(wire.Context.Homeworks, x => x["assignmentId"].GetString() == scenario.ReleasedAssignment.ToString());
        Assert.Contains(wire.Context.Homeworks, x => x["title"].GetString() == "موعد گذشته مصنوعی" && x["dueAtUtc"].GetDateTime() < DateTime.UtcNow);
        var grade = Assert.Single(wire.Context.Grades);
        Assert.Equal(17.25m, grade["score"].GetDecimal()); Assert.Equal(20m, grade["maxScore"].GetDecimal()); Assert.True(grade.ContainsKey("releasedAtUtc"));
        var exam = Assert.Single(wire.Context.Exams); Assert.Equal("آزمون آینده مصنوعی", exam["title"].GetString());
        Assert.True(exam["availableUntilUtc"].GetDateTime() > exam["availableFromUtc"].GetDateTime());
        Assert.All(wire.Context.Homeworks, x => Assert.Equal("Published", x["status"].GetString()));
        var json = JsonSerializer.Serialize(wire.Context);
        foreach (var secret in new[] { "phone", "password", "token", "private note", "Guardian feedback", "Learner feedback", "Private question", "correct option" })
            Assert.DoesNotContain(secret, json, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(response.Citations);
    }

    [Theory][InlineData(OrganizationRole.Student)][InlineData(OrganizationRole.Parent)]
    public async Task GenericHydrationSelectedClassFiltersEveryCollectionAndStreamMatchesChat(OrganizationRole role)
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, role);
        await SelectHydrationClass(client, scenario, role, scenario.Classes[0]);
        await HydrationChat(client); var chat = JsonSerializer.Serialize(factory.AiService.LastRequest!.Context);
        using var stream = await client.PostAsJsonAsync("/api/v1/ai/chat/stream", new SendAiChatCommand("fixture class question", null), JsonOptions);
        stream.EnsureSuccessStatusCode(); var events = await stream.Content.ReadAsStringAsync();
        Assert.Equal(chat, JsonSerializer.Serialize(factory.AiService.LastRequest!.Context));
        Assert.Contains("event: start", events); Assert.Contains("event: delta", events); Assert.Contains("event: done", events); Assert.DoesNotContain("event: error", events);
        var snapshot = factory.AiService.LastRequest!.Context;
        foreach (var item in snapshot.Subjects.Concat(snapshot.Grades).Concat(snapshot.Homeworks).Concat(snapshot.Exams).Concat(snapshot.Activity))
            Assert.Equal(scenario.Classes[0].ToString("D"), item["classId"].GetString());
    }

    [Theory][InlineData(OrganizationRole.Teacher)][InlineData(OrganizationRole.Manager)]
    public async Task GenericHydrationStaffOrganizationHasOnlyAuthorizedClassMetadataAndAggregates(OrganizationRole role)
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, role); await HydrationChat(client);
        var context = factory.AiService.LastRequest!.Context;
        Assert.Equal(scenario.Classes.Order(), context.Subjects.Select(x => Guid.Parse(x["classId"].GetString()!)).Order());
        Assert.Empty(context.Grades); Assert.Empty(context.Homeworks); Assert.Empty(context.Exams);
        Assert.DoesNotContain("studentId", JsonSerializer.Serialize(context), StringComparison.OrdinalIgnoreCase);
        await SelectHydrationClass(client, scenario, role, scenario.Classes[0]); await HydrationChat(client);
        context = factory.AiService.LastRequest!.Context;
        Assert.Single(context.Subjects); Assert.NotEmpty(context.Homeworks); Assert.Single(context.Exams);
        Assert.All(context.Homeworks, x => Assert.Equal(scenario.Classes[0].ToString(), x["classId"].GetString()));
        Assert.Contains(context.Activity, x => x["type"].GetString() == "EducationalSummary");
        if (role == OrganizationRole.Teacher) Assert.All(context.Grades, x => { Assert.True(x.ContainsKey("title")); Assert.True(x.ContainsKey("releasedAtUtc")); });
    }

    [Fact]
    public async Task GenericHydrationNextTurnUsesFreshDeadlineAndPreservesAuthorizedHistory()
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, OrganizationRole.Student);
        var operation = Guid.NewGuid(); var first = await HydrationChat(client, operation: operation); var changedDue = DateTime.UtcNow.AddDays(12);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            var version = await db.AssignmentVersions.SingleAsync(x => x.AssignmentId == scenario.ReleasedAssignment);
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [assessment].[AssignmentVersions] SET [DueAtUtc]={changedDue} WHERE [Id]={version.Id}");
        }
        using (var retry = await client.PostAsJsonAsync("/api/v1/ai/chat", new SendAiChatCommand("fixture educational summary", null) { OperationId = operation }, JsonOptions))
        { Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode); Assert.Equal(AiInvocationErrorCodes.Completed, await ReadProblemCodeAsync(retry)); }
        Assert.Equal(1, factory.AiService.ProviderCallCount);
        await HydrationChat(client, Guid.Parse(first.ConversationId!));
        var wire = factory.AiService.LastRequest!; Assert.Equal(2, wire.History!.Count);
        Assert.Equal(changedDue, wire.Context.Homeworks.Single(x => x["assignmentId"].GetString() == scenario.ReleasedAssignment.ToString())["dueAtUtc"].GetDateTime());
    }

    [Fact]
    public async Task GenericHydrationTeacherHistoryCannotReplayClassFactsAfterAssignmentRevocation()
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, OrganizationRole.Teacher);
        var result = await HydrationChat(client); await factory.EndTeacherAssignmentAsync(scenario.TeacherAssignment!.Value);
        factory.AiService.Reset();
        using var history = await client.GetAsync($"/api/v1/ai/conversations/{result.ConversationId}/history");
        Assert.Equal(HttpStatusCode.Forbidden, history.StatusCode);
        using var next = await client.PostAsJsonAsync("/api/v1/ai/chat", new SendAiChatCommand("follow up", Guid.Parse(result.ConversationId!)), JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, next.StatusCode); Assert.Equal(0, factory.AiService.ProviderCallCount);
    }

    [Theory][InlineData(0, OrganizationRole.Teacher)][InlineData(1, OrganizationRole.Teacher)][InlineData(2, OrganizationRole.Teacher)][InlineData(3, OrganizationRole.Teacher)][InlineData(4, OrganizationRole.Teacher)]
    [InlineData(5, OrganizationRole.Teacher)][InlineData(6, OrganizationRole.Teacher)][InlineData(7, OrganizationRole.Teacher)][InlineData(8, OrganizationRole.Teacher)][InlineData(9, OrganizationRole.Teacher)]
    [InlineData(10, OrganizationRole.Student)][InlineData(11, OrganizationRole.Parent)][InlineData(12, OrganizationRole.Manager)]
    public async Task GenericHydrationRevocationDuringStreamStopsLaterDeltasAndDoesNotCompleteHistory(int repetition, OrganizationRole role)
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, role);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.AiService.StreamGate = async ct => { reached.TrySetResult(); await release.Task.WaitAsync(ct); };
        var conversation = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/ai/chat/stream") {
            Content = JsonContent.Create(new SendAiChatCommand($"synthetic revoke {repetition}", conversation), options: JsonOptions) };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead); response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(); using var reader = new StreamReader(body);
        try
        {
            while (true) { var line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15)); Assert.NotNull(line); if (line == "event: delta") break; }
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(15)); await RevokeHydrationScope(scenario, role);
            release.TrySetResult(); var rest = await reader.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Contains("event: error", rest); Assert.Contains(AiServiceErrorCodes.ContextNotAllowed, rest);
            Assert.DoesNotContain("event: done", rest); Assert.DoesNotContain("\"sequence\":2", rest);
            await using var scope = factory.Services.CreateAsyncScope();
            Assert.False(await scope.ServiceProvider.GetRequiredService<MakanDbContext>().AiConversationTurns.AnyAsync(x => x.ConversationId == conversation && x.IsCompleted));
        }
        finally { release.TrySetResult(); factory.AiService.Reset(); }
    }

    [Theory][InlineData(OrganizationRole.Student)][InlineData(OrganizationRole.Parent)][InlineData(OrganizationRole.Teacher)][InlineData(OrganizationRole.Manager)]
    public async Task GenericHydrationForeignClassSelectionNeverInvokesAi(OrganizationRole role)
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, role);
        var foreignOrg = await factory.CreateOrganizationAsync(NewName("foreign synthetic")); var foreign = await factory.CreateAcademicClassAsync(foreignOrg);
        var current = (await client.GetFromJsonAsync<AssistantContextResult>("/api/v1/ai/assistant-context", JsonOptions))!;
        factory.AiService.Reset();
        using var select = await client.PutAsJsonAsync("/api/v1/ai/assistant-context", new SelectAssistantContextCommand(
            AssistantDataContextKind.OrganizationClass, Guid.NewGuid(), scenario.Membership, role,
            SubjectOrganizationPersonId: role == OrganizationRole.Parent ? scenario.Learner : null, ClassId: foreign.ClassId, ExpectedVersion: current.Version), JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, select.StatusCode); Assert.Equal(0, factory.AiService.ProviderCallCount);
    }

    [Fact]
    public async Task GenericHydrationParentForeignChildAndRevokedSelectionNeverInvokeAi()
    {
        using var client = factory.CreateClient(); var scenario = await HydrationScenario(client, OrganizationRole.Parent);
        var foreignChild = await factory.CreateOrganizationPersonAsync(scenario.Organization, await factory.CreatePersonWithoutUserAsync());
        var current = (await client.GetFromJsonAsync<AssistantContextResult>("/api/v1/ai/assistant-context", JsonOptions))!;
        factory.AiService.Reset();
        using var selected = await client.PutAsJsonAsync("/api/v1/ai/assistant-context", new SelectAssistantContextCommand(
            AssistantDataContextKind.Organization, Guid.NewGuid(), scenario.Membership, OrganizationRole.Parent,
            SubjectOrganizationPersonId: foreignChild, ExpectedVersion: current.Version), JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, selected.StatusCode); Assert.Equal(0, factory.AiService.ProviderCallCount);
        await RevokeHydrationScope(scenario, OrganizationRole.Parent);
        foreach (var route in new[] { "/api/v1/ai/chat", "/api/v1/ai/chat/stream" })
        {
            using var denied = await client.PostAsJsonAsync(route, new SendAiChatCommand("fixture forbidden child", null), JsonOptions);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode); Assert.Equal(0, factory.AiService.ProviderCallCount);
        }
    }

    private async Task RevokeHydrationScope(HydrationFixture scenario, OrganizationRole role)
    {
        if (role == OrganizationRole.Teacher) { await factory.EndTeacherAssignmentAsync(scenario.TeacherAssignment!.Value); return; }
        if (role == OrganizationRole.Manager) { await factory.EndMembershipAsync(scenario.Membership); return; }
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        if (role == OrganizationRole.Student)
            await factory.EndEnrollmentAsync(await db.Enrollments.Where(x => x.OrganizationId == scenario.Organization && x.ClassId == scenario.Classes[0] && x.LearnerOrganizationPersonId == scenario.Learner).Select(x => x.Id).SingleAsync());
        else await factory.RevokeGuardianRelationAsync(await db.GuardianRelations.Where(x => x.OrganizationId == scenario.Organization && x.GuardianUserId == scenario.User && x.LearnerOrganizationPersonId == scenario.Learner).Select(x => x.Id).SingleAsync());
    }

    private async Task<AiChatResult> HydrationChat(HttpClient client, Guid? conversation = null, Guid? operation = null)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/ai/chat", new SendAiChatCommand("fixture educational summary", conversation) { OperationId = operation }, JsonOptions);
        response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<AiChatResult>(JsonOptions))!;
    }
    private static async Task SelectHydrationClass(HttpClient client, HydrationFixture fixture, OrganizationRole role, Guid classId)
    {
        var current = (await client.GetFromJsonAsync<AssistantContextResult>("/api/v1/ai/assistant-context", JsonOptions))!;
        using var response = await client.PutAsJsonAsync("/api/v1/ai/assistant-context", new SelectAssistantContextCommand(
            AssistantDataContextKind.OrganizationClass, Guid.NewGuid(), fixture.Membership, role,
            SubjectOrganizationPersonId: role == OrganizationRole.Parent ? fixture.Learner : null, ClassId: classId, ExpectedVersion: current.Version), JsonOptions);
        response.EnsureSuccessStatusCode();
    }
    private async Task<HydrationFixture> HydrationScenario(HttpClient client, OrganizationRole role)
    {
        var actor = await CreateAuthenticatedUserAsync(client); UseBearerToken(client, actor.AccessToken);
        using (var profile = await client.PatchAsJsonAsync("/api/v1/me/profile", new CompleteProfileCommand(
            "مصنوعی", "آموزشی", "fixture profile", "ctx." + Guid.NewGuid().ToString("N")[..12]), JsonOptions)) profile.EnsureSuccessStatusCode();
        var org = await factory.CreateOrganizationAsync(NewName("context fixture"));
        var membership = await factory.CreateMembershipAsync(actor.User.Id, org, role);
        var a = await factory.CreateAcademicClassAsync(org); var b = await factory.CreateAcademicClassAsync(org);
        using var authorClient = factory.CreateClient(); var author = await CreateAuthenticatedUserAsync(authorClient);
        var teacher = await factory.CreateMembershipAsync(author.User.Id, org, OrganizationRole.Teacher);
        await factory.CreateTeacherAssignmentAsync(org, a.ClassId, teacher.MembershipId);
        await factory.CreateTeacherAssignmentAsync(org, b.ClassId, teacher.MembershipId);
        var learnerPerson = role == OrganizationRole.Student ? await factory.GetUserPersonIdAsync(actor.User.Id) : await factory.CreatePersonWithoutUserAsync();
        var learner = await factory.CreateOrganizationPersonAsync(org, learnerPerson);
        var enrollmentA = await factory.CreateEnrollmentAsync(org, a.ClassId, learner);
        await factory.CreateEnrollmentAsync(org, b.ClassId, learner);
        if (role == OrganizationRole.Parent) await factory.CreateGuardianRelationAsync(actor.User.Id, org, learner);
        Guid? assignment = null;
        if (role == OrganizationRole.Teacher) {
            assignment = await factory.CreateTeacherAssignmentAsync(org, a.ClassId, membership.MembershipId);
            await factory.CreateTeacherAssignmentAsync(org, b.ClassId, membership.MembershipId); }
        var released = await factory.CreateDashboardAssignmentAsync(org, a.ClassId, enrollmentA, teacher.MembershipId,
            DateTime.UtcNow.AddDays(2), "منتشرشده مصنوعی", DashboardAssignmentSeedState.Released);
        await factory.CreateDashboardAssignmentAsync(org, a.ClassId, enrollmentA, teacher.MembershipId,
            DateTime.UtcNow.AddDays(-2), "موعد گذشته مصنوعی", createdAtUtc: DateTime.UtcNow.AddDays(-4));
        await factory.CreateDashboardAssignmentAsync(org, a.ClassId, enrollmentA, teacher.MembershipId,
            DateTime.UtcNow.AddDays(3), "نمره خصوصی مصنوعی", DashboardAssignmentSeedState.DraftEvaluation);
        await factory.CreateDashboardExamAsync(org, a.ClassId, enrollmentA, teacher.MembershipId, DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "آزمون آینده مصنوعی");
        await SelectWorkspaceAsync(client, membership.MembershipId, role);
        if (role == OrganizationRole.Parent) { using var selected = await client.PostAsync($"/api/v1/guardian/children/{learner}/select", null); selected.EnsureSuccessStatusCode(); }
        await SelectAssistantFromWorkspaceAsync(client);
        return new(actor.User.Id, membership.MembershipId, org, learner, [a.ClassId, b.ClassId], released.AssignmentId, assignment);
    }
    private sealed record HydrationFixture(Guid User, Guid Membership, Guid Organization, Guid Learner, Guid[] Classes, Guid ReleasedAssignment, Guid? TeacherAssignment);
}
