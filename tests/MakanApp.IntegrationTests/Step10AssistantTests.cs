using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Domain.Intelligence;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    private const string HistoryRoot = "/api/v1/ai/conversations";

    private static async Task<AiHistoryList> Step10Search(HttpClient client, string term, AiHistoryPosition? before = null)
    {
        using var response = await client.PostAsJsonAsync(HistoryRoot + "/search",
            new SearchAiHistoryCommand(term, 1, before?.UpdatedAtUtc, before?.ConversationId), JsonOptions);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AiHistoryList>(JsonOptions))!;
    }

    private static async Task<AiTranscriptPair> Step10Answer(HttpClient client, Guid id)
    {
        var transcript = await client.GetFromJsonAsync<AiTranscriptPage>($"{HistoryRoot}/{id}/transcript", JsonOptions);
        var pair = Assert.Single(transcript!.Items);
        Assert.NotEqual(Guid.Empty, pair.ResponseId);
        return pair;
    }

    private static async Task Step10Denied(HttpClient client, Guid id, Guid responseId, string term)
    {
        var route = $"{HistoryRoot}/{id}";
        using var search = await client.PostAsJsonAsync(HistoryRoot + "/search", new SearchAiHistoryCommand(term), JsonOptions);
        if (search.IsSuccessStatusCode)
            Assert.DoesNotContain((await search.Content.ReadFromJsonAsync<AiHistoryList>(JsonOptions))!.Items,
                c => c.ConversationId == id);
        else Assert.Contains(search.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        using var rename = await client.PutAsJsonAsync(route + "/title", new RenameAiConversationCommand("hidden"));
        using var feedback = await client.PutAsJsonAsync($"{route}/responses/{responseId}/feedback",
            new SetAiFeedbackCommand(FeedbackRating.Positive), JsonOptions);
        foreach (var result in new[] { rename, feedback })
            Assert.Contains(result.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Forbidden, HttpStatusCode.Conflict });
    }

    [Fact]
    public async Task Step10OwnerSearchAndRenameIsolateOtherAccountsAndPreserveModelWindow()
    {
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        var user = await CreateMessagingUserAsync(first);
        await CreateMessagingUserAsync(second);
        await PersonalKnowledgeContext(first);
        await PersonalKnowledgeContext(second);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, first);
        using var stranger = KnowledgeClient(host, second);
        var id = Guid.Parse((await AdaptiveChat(client, new("alpha-unique search-token", null))).ConversationId!);
        var id2 = Guid.Parse((await AdaptiveChat(client, new("beta-unique search-token", null))).ConversationId!);
        var pair = await Step10Answer(client, id);
        var calls = factory.AiService.ProviderCallCount;
        var page = await Step10Search(client, "search-token");
        Assert.Null(Assert.Single(page.Items).Title);
        Assert.NotNull(page.Next);
        Assert.Contains((await Step10Search(client, pair.AssistantText[..Math.Min(40, pair.AssistantText.Length)])).Items,
            entry => entry.ConversationId == id || entry.ConversationId == id2);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(HistoryRoot + "/search", new SearchAiHistoryCommand("a"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(HistoryRoot + "/search", new SearchAiHistoryCommand(" "))).StatusCode);
        var next = await Step10Search(client, "search-token", page.Next);
        Assert.Null(next.Next);
        Assert.True(new[] { page.Items.Single().ConversationId, next.Items.Single().ConversationId }.ToHashSet().SetEquals([id, id2]));
        Assert.Empty((await Step10Search(stranger, "search-token")).Items);
        Assert.Equal(id, Assert.Single((await Step10Search(client, "alpha-unique")).Items).ConversationId);
        var route = $"{HistoryRoot}/{id}";
        foreach (var bad in new[] { " ", "a\nb", new string('b', 161) })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(route + "/title", new RenameAiConversationCommand(bad))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(route + "/title", new RenameAiConversationCommand("عنوان اول"))).StatusCode);
        Assert.Equal("عنوان اول", Assert.Single((await Step10Search(client, "عنوان")).Items).Title);
        Assert.Equal(pair, await Step10Answer(client, id));
        await Step10Denied(stranger, id, pair.ResponseId, "عنوان");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync(route)).StatusCode);
        using var device = factory.CreateClient();
        await Step10Login(device, user.PhoneNumber);
        using var other = KnowledgeClient(host, device);
        await PersonalKnowledgeContext(other);
        Assert.Equal(id, Assert.Single((await Step10Search(other, "عنوان")).Items).ConversationId);
        var deletion = other.DeleteAsync(route);
        var rename = client.PutAsJsonAsync(route + "/title", new RenameAiConversationCommand("race"));
        await Task.WhenAll(deletion, rename);
        Assert.Equal(HttpStatusCode.NoContent, (await deletion).StatusCode);
        Assert.Contains((await rename).StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.NotFound });
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(route)).StatusCode);
        Assert.Empty((await Step10Search(client, "alpha-unique")).Items);
        Assert.DoesNotContain((await client.GetFromJsonAsync<AiHistoryList>(HistoryRoot, JsonOptions))!.Items, c => c.ConversationId == id);
        foreach (var path in new[] { "/history", "/transcript" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route + path)).StatusCode);
        await Step10Denied(other, id, pair.ResponseId, "race");
        foreach (var path in new[] { "/api/v1/ai/chat", "/api/v1/ai/chat/stream" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(path, new SendAiChatCommand("blocked", id), JsonOptions)).StatusCode);
        Assert.Equal(calls, factory.AiService.ProviderCallCount);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.NotNull((await db.AiConversations.SingleAsync(x => x.Id == id)).DeletedAtUtc);
        Assert.Equal(2, await db.AiConversationTurns.CountAsync(t => t.ConversationId == id));
        Assert.Equal(id2, Assert.Single((await Step10Search(other, "search-token")).Items).ConversationId);
    }

    [Fact]
    public async Task Step10FeedbackConcurrentWritesUpdateAndRemoveOneAuthorizedAnswerWithoutProvider()
    {
        using var setup = factory.CreateClient();
        await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        var id = Guid.Parse((await AdaptiveChat(client, new("feedback-test", null))).ConversationId!);
        var id2 = Guid.Parse((await AdaptiveChat(client, new("different", null))).ConversationId!);
        var pair = await Step10Answer(client, id);
        var calls = factory.AiService.ProviderCallCount;
        var feedback = $"/responses/{pair.ResponseId}/feedback";
        var route = $"{HistoryRoot}/{id}" + feedback;
        var positive = new SetAiFeedbackCommand(FeedbackRating.Positive);
        var negative = new SetAiFeedbackCommand(FeedbackRating.Negative, "نظر خصوصی");
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"{HistoryRoot}/{id2}" + feedback, positive, JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(route, positive with { Comment = new string('a', 1001) }, JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(route, new { rating = 99 })).StatusCode);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PutAsJsonAsync(route, positive, JsonOptions)));
        Assert.All(results, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        var accepted = (await Step10Answer(client, id)).Feedback;
        Assert.Equal(FeedbackRating.Positive, accepted!.Rating);
        (await client.PutAsJsonAsync(route, positive, JsonOptions)).EnsureSuccessStatusCode();
        Assert.Equal(accepted, (await Step10Answer(client, id)).Feedback);
        (await client.PutAsJsonAsync(route, negative, JsonOptions)).EnsureSuccessStatusCode();
        var changed = (await Step10Answer(client, id)).Feedback;
        Assert.Equal(negative.Rating, changed!.Rating);
        Assert.Equal(negative.Comment, changed.Comment);
        Assert.Empty((await Step10Search(client, negative.Comment!)).Items);
        (await client.DeleteAsync(route)).EnsureSuccessStatusCode();
        (await client.DeleteAsync(route)).EnsureSuccessStatusCode();
        Assert.Equal(pair, await Step10Answer(client, id));
        (await client.PutAsJsonAsync(route, negative, JsonOptions)).EnsureSuccessStatusCode();
        (await client.DeleteAsync($"{HistoryRoot}/{id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(route, positive, JsonOptions)).StatusCode);
        Assert.Equal(calls, factory.AiService.ProviderCallCount);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Single(await db.Set<AiResponseFeedback>().Where(x => x.ResponseId == pair.ResponseId).ToArrayAsync());
    }
}
