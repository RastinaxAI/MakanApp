using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task PrivateAssistantDiscoveryUsesStableOwnerCursorAndNeedsNoConversationId()
    {
        using var owner = factory.CreateClient();
        using var stranger = factory.CreateClient();
        await CreateMessagingUserAsync(owner);
        await CreateMessagingUserAsync(stranger);
        await PersonalKnowledgeContext(owner);
        await PersonalKnowledgeContext(stranger);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, owner);
        using var other = KnowledgeClient(host, stranger);
        const string list = "/api/v1/ai/conversations";
        var firstChat = await AdaptiveChat(client, new("پرسش اول", null));
        await AdaptiveChat(client, new("پرسش دوم", null));
        var page = await client.GetFromJsonAsync<AiHistoryList>(list + "?limit=1", JsonOptions);
        Assert.NotNull(page);
        Assert.Equal("Personal", page.Workspace);
        Assert.Single(page.Items);
        Assert.NotNull(page.Next);
        var next = $"{list}?limit=1&beforeUtc={Uri.EscapeDataString(page.Next.UpdatedAtUtc.ToString("O"))}&beforeId={page.Next.ConversationId}";
        var older = await client.GetFromJsonAsync<AiHistoryList>(next, JsonOptions);
        Assert.NotNull(older);
        Assert.Null(older.Next);
        Assert.NotEqual(page.Items.Single().ConversationId, Assert.Single(older.Items).ConversationId);
        Assert.Contains(Guid.Parse(firstChat.ConversationId!), new[] { page.Items.Single().ConversationId, older.Items.Single().ConversationId });
        Assert.Empty((await other.GetFromJsonAsync<AiHistoryList>(list, JsonOptions))!.Items);
        using var denied = await other.GetAsync($"{list}/{firstChat.ConversationId}/transcript");
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var anonymous = host.CreateClient();
        using var noSession = await anonymous.GetAsync(list);
        Assert.Equal(HttpStatusCode.Unauthorized, noSession.StatusCode);
        using var invalid = await client.GetAsync(list + "?limit=0");
        Assert.False(invalid.IsSuccessStatusCode);
        using var incomplete = await client.GetAsync($"{list}?beforeId={Guid.NewGuid()}");
        Assert.False(incomplete.IsSuccessStatusCode);
    }
}
