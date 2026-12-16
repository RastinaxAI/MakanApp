using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task AssistantAllocatedSourceVisibleInOwnerListAndSearchOnlyWhileGranted()
    {
        using var school = await CreateOfficialScenarioAsync(false);
        await KnowledgeContract(SubscriptionOwner.Organization(school.OrganizationId));
        var source = await PublishOrganizationSource(school.Manager);
        var grant = await SetAllocation(school.Manager, source.SourceId, SourceAllocationTarget.Class, school.ClassId, 1);
        using var host = AdaptiveHost();
        using var manager = KnowledgeClient(host, school.Manager);
        using var student = KnowledgeClient(host, school.Student);
        using var ingest = await manager.PostAsJsonAsync(KnowledgePath(source, "ingest"),
            new KnowledgeMutationCommand(Guid.NewGuid(), source.Version, "آزمون تاریخچه"), JsonOptions);
        ingest.EnsureSuccessStatusCode();
        await SelectScopedClass(school.Student, school.StudentId, school.OrganizationId, OrganizationRole.Student, school.ClassId);
        const string question = "پرسش کلاس برای history";
        var chat = await AdaptiveChat(student, new(question, null)
        {
            OperationId = Guid.NewGuid(), Mode = AiChatMode.SourcesOnly, SelectedSources = [new(source.SourceId, 1)]
        });
        var id = Guid.Parse(chat.ConversationId!);
        var answer = await Step10Answer(student, id);
        Assert.Equal(question, answer.UserText);
        var before = await student.GetFromJsonAsync<AiHistoryList>(HistoryRoot, JsonOptions);
        Assert.Contains(before!.Items, x => x.ConversationId == id);
        Assert.Equal(id, Assert.Single((await Step10Search(student, question)).Items).ConversationId);

        await RevokeAllocation(school.Manager, source.SourceId, grant);
        var after = await student.GetFromJsonAsync<AiHistoryList>(HistoryRoot, JsonOptions);
        Assert.DoesNotContain(after!.Items, x => x.ConversationId == id);
        Assert.Empty((await Step10Search(student, question)).Items);
        using var denied = await student.GetAsync($"{HistoryRoot}/{id}/transcript");
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }
}
