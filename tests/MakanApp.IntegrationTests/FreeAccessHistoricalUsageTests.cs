using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Commerce;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Messaging;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class CommercialSubscriptionEndpointsTests
{
    [Fact]
    public async Task ExpiredSubscriptionStillAllowsPhoneDiscoveryGlobalDirectAndBothMessageHistories()
    {
        var sender = await ActorAsync(); var peer = await ActorAsync();
        await CompleteSchoolManagerAsync(sender); await CompleteSchoolManagerAsync(peer);
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var id = await SubscribeAsync(SubscriptionOwner.Individual(sender.UserId),
            await PlanAsync(SubscriptionOwnerType.Individual), now.AddDays(-60));
        await WithDb(async db =>
        {
            var subscription = await db.Subscriptions.SingleAsync(s => s.Id == id);
            subscription.Expire(now);
            await db.SaveChangesAsync();
        });
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        using var first = SessionClient(host, sender); using var other = SessionClient(host, peer);
        var found = await PostAsync<PeopleResolveResult>(first, "/api/v1/people/resolve", new ResolvePersonCommand(null, peer.Phone));
        Assert.Equal(peer.UserId, found.Profile?.UserId);
        var conversation = await PostAsync<DirectConversationResult>(first, "/api/v1/conversations/direct",
            new StartDirectConversationCommand(peer.UserId, ConversationScope.Organization));
        Assert.Equal(ConversationScope.Personal, conversation.Scope);
        var messages = $"/api/v1/conversations/{conversation.ConversationId}/messages";
        var firstReceipt = await PostAsync<MessageReceiptResult>(first, messages, new SendMessageCommand { ClientMessageId = Guid.NewGuid(), Text = "سلام از حساب آزمایشی" });
        var reply = await PostAsync<MessageReceiptResult>(other, messages, new SendMessageCommand { ClientMessageId = Guid.NewGuid(), Text = "پاسخ آزمایشی" });
        foreach (var client in new[] { first, other })
        {
            var history = await GetAsync<ConversationMessagePageResult>(client, messages);
            Assert.Contains(history.Messages, message => message.MessageId == firstReceipt.MessageId);
            Assert.Contains(history.Messages, message => message.MessageId == reply.MessageId);
        }
        await WithDb(async db => Assert.Equal(SubscriptionStatus.Expired, (await db.Subscriptions.SingleAsync(s => s.Id == id)).Status));
    }

    [Fact]
    public async Task ExhaustedHistoricalAiQuotaAllowsOneAuthorizedUnmeteredChatAndPreservesCommercialLedger()
    {
        factory.AiService.Reset();
        var actor = await ActorAsync(); await ChoosePersonalAsync(actor);
        var version = await PlanAsync(SubscriptionOwnerType.Individual, ai: 1);
        var subscription = await SubscribeAsync(SubscriptionOwner.Individual(actor.UserId), version);
        await SeedUsageAsync(actor, subscription, version, 1, 0);
        var summary = await GetAsync<CommercialSummaryDto>(actor.Client, "/api/v1/commerce/personal/subscription");
        Assert.Equal(0, summary.Quotas.Single(q => q.Key == QuotaKey.AiTextRequests).Remaining);
        var originalEntries = await WithDb(db => db.UsageLedgerEntries.Where(l => l.SubscriptionId == subscription)
            .OrderBy(l => l.Id).Select(l => l.Id).ToArrayAsync());
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        using var anonymous = host.CreateClient();
        using var client = SessionClient(host, actor);
        var operation = new SendAiChatCommand("ماندهٔ سهمیهٔ تجاری صفر است", null) { OperationId = Guid.NewGuid() };
        using var unauthorized = await anonymous.PostAsJsonAsync("/api/v1/ai/chat", operation, Json);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using var success = await client.PostAsJsonAsync("/api/v1/ai/chat", operation, Json);
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        using var replay = await client.PostAsJsonAsync("/api/v1/ai/chat", operation, Json);
        Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
        Assert.Equal(1, factory.AiService.ProviderCallCount);
        await WithDb(async db =>
        {
            var actual = await db.UsageLedgerEntries.Where(l => l.SubscriptionId == subscription)
                .OrderBy(l => l.Id).Select(l => l.Id).ToArrayAsync();
            Assert.Equal(originalEntries, actual);
            var unmetered = await db.UsageReservations.SingleAsync(r => r.OperationId == operation.OperationId);
            Assert.True(unmetered.IsUnmetered);
            Assert.Null(unmetered.SubscriptionId);
            Assert.Equal(UsageReservationStatus.Consumed, unmetered.Status);
        });
    }
}
