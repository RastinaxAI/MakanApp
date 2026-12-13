using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task ComprehensiveDiscoveryContactDirectSendReceiveAndPeerReadUseActualHttpAndSignalR()
    {
        using var a = factory.CreateClient(); using var b = factory.CreateClient();
        var sender = await CreateMessagingUserAsync(a); var peer = await CreateMessagingUserAsync(b);
        var people = (await a.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={peer.Username}", JsonOptions))!;
        Assert.Equal(peer.UserId, Assert.Single(people.Items).UserId);
        using (var saved = await a.PostAsJsonAsync("/api/v1/contacts", new SaveUserContactCommand(peer.UserId, "مخاطب fixture"), JsonOptions)) saved.EnsureSuccessStatusCode();
        await using var hub = CreateHubConnection(peer.AccessToken);
        var delivered = new TaskCompletionSource<MessagingRealtimeNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<MessagingRealtimeNotification>(MessagingRealtimeEventNames.ConversationChanged, n => { if (n.Type == MessagingChangeType.MessageCreated) delivered.TrySetResult(n); });
        await hub.StartAsync();
        var direct = await StartDirectAndReadAsync(a, peer.UserId, ConversationScope.Personal);
        var receipt = await SendMessageAndReadAsync(a, direct.ConversationId, Guid.NewGuid(), "پذیرش جامع کشف مخاطب");
        Assert.Equal(receipt.MessageId, (await factory.WaitForRealtimeAsync(delivered.Task, receipt.MessageId, TimeSpan.FromSeconds(10))).ResourceId);
        var inbox = (await b.GetFromJsonAsync<ConversationSummaryResult[]>("/api/v1/conversations", JsonOptions))!;
        Assert.Equal(1, Assert.Single(inbox).UnreadCount);
        await AdvanceCursorAsync(b, direct.ConversationId, "read", receipt.Sequence);
        Assert.Equal(receipt.Sequence, await ReadP1PeerSequenceAsync(a, direct.ConversationId));
    }

    [Fact]
    public Task ComprehensiveManualReviewApprovalIsRequiredBeforeRecipientCanReceiveAndDownloadBytes() =>
        RunIsolatedRealtimeAcceptanceAsync(scenario => scenario.VerifyReviewedMediaDeliveryAsync());

    private async Task VerifyReviewedMediaDeliveryAsync()
    {
        using var setup = await CreateMediaReviewSetupAsync();
        var file = await UploadMediaReviewFileAsync(setup.SenderClient, "image/png", "fixture-review.png");
        var command = MediaCommand(file, "رسانه مصنوعی");
        using (var pending = await MediaPostAsync(setup, command)) await AssertMediaPendingAsync(pending);
        var review = await MediaStatusAsync(setup.SenderClient, file.Id); Assert.Equal(MediaReviewState.PendingReview, review.State);
        using (var hidden = await setup.RecipientClient.GetAsync($"/api/v1/files/{file.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var decision = await DecideMediaAsync(setup.ModeratorClient, review.ReviewReference!.Value, ModerationActionType.MediaApproved);
        Assert.Equal(MediaReviewState.Approved, decision.MediaReview!.State);
        await using var hub = CreateHubConnection(setup.Recipient.AccessToken);
        var received = new TaskCompletionSource<MessagingRealtimeNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<MessagingRealtimeNotification>(MessagingRealtimeEventNames.ConversationChanged, n => { if (n.ConversationId == setup.ConversationId && n.Type == MessagingChangeType.MessageCreated) received.TrySetResult(n); });
        await hub.StartAsync(); await hub.InvokeAsync("SubscribeConversation", setup.ConversationId);
        using var sent = await MediaPostAsync(setup, command); sent.EnsureSuccessStatusCode();
        var receipt = (await sent.Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!;
        Assert.Equal(receipt.MessageId, (await factory.WaitForRealtimeAsync(received.Task, receipt.MessageId, TimeSpan.FromSeconds(10))).ResourceId);
        using var content = await setup.RecipientClient.GetAsync($"/api/v1/files/{file.Id}/content"); content.EnsureSuccessStatusCode();
        Assert.Equal(file.Sha256Hash, Convert.ToHexString(SHA256.HashData(await content.Content.ReadAsByteArrayAsync())), ignoreCase: true);
        using var retry = await MediaPostAsync(setup, command); retry.EnsureSuccessStatusCode();
        Assert.Equal(receipt.MessageId, (await retry.Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!.MessageId);
    }

    [Fact]
    public async Task ComprehensiveGroupInvitationRequiresAcceptanceAndLeaveRemovesFutureAccess()
    {
        using var a = factory.CreateClient(); using var b = factory.CreateClient();
        var owner = await CreateMessagingUserAsync(a); var member = await CreateMessagingUserAsync(b);
        await factory.AllowPersonalGroupInviteAsync(owner.UserId, member.UserId);
        using var created = await a.PostAsJsonAsync("/api/v1/conversations/groups", PersonalCommand("پذیرش گروه", member.UserId), JsonOptions);
        created.EnsureSuccessStatusCode(); var group = (await created.Content.ReadFromJsonAsync<ManagedConversationResult>(JsonOptions))!;
        var invitation = Assert.Single(group.InitialTargets); Assert.Equal(ConversationInitialTargetOutcome.InvitationPending, invitation.Outcome);
        using (var before = await b.GetAsync($"/api/v1/conversations/{group.ConversationId}/messages")) Assert.Equal(HttpStatusCode.NotFound, before.StatusCode);
        using (var accepted = await b.PostAsync($"/api/v1/messaging/invitations/{invitation.InvitationId}/accept", null)) accepted.EnsureSuccessStatusCode();
        var sent = await SendMessageAndReadAsync(b, group.ConversationId, Guid.NewGuid(), "عضویت پذیرفته شد");
        var messages = (await a.GetFromJsonAsync<ConversationMessagePageResult>($"/api/v1/conversations/{group.ConversationId}/messages", JsonOptions))!;
        Assert.Contains(messages.Messages, x => x.MessageId == sent.MessageId);
        using (var leave = await b.PostAsync($"/api/v1/conversations/{group.ConversationId}/leave", null)) leave.EnsureSuccessStatusCode();
        using var after = await SendMessageAsync(b, group.ConversationId, Guid.NewGuid(), "ارسال پس از خروج"); Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
    }

    [Fact]
    public async Task ComprehensiveChannelAllowsOwnerPublicationAndRejectsOrdinaryMember()
    {
        using var a = factory.CreateClient(); using var b = factory.CreateClient();
        var owner = await CreateMessagingUserAsync(a); var member = await CreateMessagingUserAsync(b);
        await factory.AllowPersonalGroupInviteAsync(owner.UserId, member.UserId);
        var channel = await CreateManagedAndReadAsync(a, "channels", PersonalCommand("پذیرش کانال", member.UserId));
        var published = await SendMessageAndReadAsync(a, channel.ConversationId, Guid.NewGuid(), "اطلاعیه مالک");
        var messages = (await b.GetFromJsonAsync<ConversationMessagePageResult>($"/api/v1/conversations/{channel.ConversationId}/messages", JsonOptions))!;
        Assert.Contains(messages.Messages, x => x.MessageId == published.MessageId);
        using var denied = await SendMessageAsync(b, channel.ConversationId, Guid.NewGuid(), "انتشار عضو عادی"); Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)]
    [InlineData(5)][InlineData(6)][InlineData(7)][InlineData(8)][InlineData(9)]
    public async Task ComprehensiveConcurrentRetryDisconnectReplayAndPrivacyRevocationHaveNoDuplicateEffect(int repetition)
    {
        using var setup = await CreateAdvancedConversationSetupAsync();
        var baseline = await GetChangesAsync(setup.SecondClient, setup.ConversationId);
        await using var hub = CreateHubConnection(setup.Second.AccessToken); await hub.StartAsync();
        await hub.InvokeAsync("SubscribeConversation", setup.ConversationId); await hub.StopAsync();
        var operation = Guid.NewGuid(); var text = $"synthetic offline {repetition}";
        var attempts = await Task.WhenAll(SendMessageAsync(setup.FirstClient, setup.ConversationId, operation, text),
            SendMessageAsync(setup.FirstClient, setup.ConversationId, operation, text));
        MessageReceiptResult receipt;
        try {
            Assert.All(attempts, x => x.EnsureSuccessStatusCode());
            receipt = (await attempts[0].Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!;
            Assert.Equal(receipt.MessageId, (await attempts[1].Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!.MessageId);
        } finally { foreach (var response in attempts) response.Dispose(); }
        await hub.StartAsync(); await hub.InvokeAsync("SubscribeConversation", setup.ConversationId);
        var delta = await GetChangesAsync(setup.SecondClient, setup.ConversationId, baseline.NextCursor);
        Assert.Single(delta.Changes, x => x.Type == MessagingChangeType.MessageCreated && x.ResourceId == receipt.MessageId);
        var replay = await GetChangesAsync(setup.SecondClient, setup.ConversationId, baseline.NextCursor);
        Assert.Equal(delta.Changes.Select(x => x.Cursor), replay.Changes.Select(x => x.Cursor));
        var inbox = (await setup.SecondClient.GetFromJsonAsync<ConversationSummaryResult[]>("/api/v1/conversations", JsonOptions))!;
        Assert.Equal(1, Assert.Single(inbox).UnreadCount);
        using var blocked = await setup.SecondClient.PostAsync($"/api/v1/messaging/blocks/{setup.First.UserId}", null); blocked.EnsureSuccessStatusCode();
        using var denied = await SendMessageAsync(setup.FirstClient, setup.ConversationId, Guid.NewGuid(), "بعد از Block");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(MessagingErrorCodes.MessageNotAllowed, await ReadProblemCodeAsync(denied));
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Equal(1, await db.Messages.CountAsync(x => x.ConversationId == setup.ConversationId));
    }

    [Fact]
    public async Task ComprehensivePrivacyChangeReevaluatesNextSendWithoutRemovingHistoricalMessages()
    {
        using var setup = await CreateAdvancedConversationSetupAsync();
        var sent = await SendMessageAndReadAsync(setup.FirstClient, setup.ConversationId, Guid.NewGuid(), "تاریخچه مجاز");
        await UpdatePrivacyAsync(setup.SecondClient, PrivacyAudience.Nobody, PrivacyAudience.Nobody, PrivacyAudience.Nobody, PrivacyAudience.Nobody, null);
        using var denied = await SendMessageAsync(setup.FirstClient, setup.ConversationId, Guid.NewGuid(), "ارسال تازه"); Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var history = (await setup.FirstClient.GetFromJsonAsync<ConversationMessagePageResult>($"/api/v1/conversations/{setup.ConversationId}/messages", JsonOptions))!;
        Assert.Contains(history.Messages, x => x.MessageId == sent.MessageId);
    }
}
