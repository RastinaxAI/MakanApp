using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using MakanApp.Application.Messaging;
using MakanApp.Application.Realtime;
using MakanApp.Domain.Messaging;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task GlobalCrossSchoolDirectDeliversToIndependentSessionsAndReplaysOfflineWithoutDuplicateUnreadOrWorkspaceSwitch()
    {
        using var sender = factory.CreateClient(); using var receiver = factory.CreateClient(); using var second = factory.CreateClient();
        var a = await CreateMessagingUserAsync(sender); var b = await CreateMessagingUserAsync(receiver);
        var orgA = await SelectGlobalRoleFixtureAsync(sender, a.UserId, "Teacher");
        var orgB = await SelectGlobalRoleFixtureAsync(receiver, b.UserId, "Student");
        Assert.NotEqual(orgA, orgB);
        // دو کلاس و رابطهٔ آموزشی واقعیِ جدا نیز وجود دارند؛ هیچ assignment/enrollment مشترکی لازم نیست.
        var classA = await factory.CreateAcademicClassAsync(orgA!.Value);
        var classB = await factory.CreateAcademicClassAsync(orgB!.Value);
        Assert.NotEqual(classA.ClassId, classB.ClassId);
        var teacherMembership = await WithGlobalMessagingDbAsync(db => db.Memberships
            .Where(item => item.UserId == a.UserId && item.OrganizationId == orgA).Select(item => item.Id).SingleAsync());
        await factory.CreateTeacherAssignmentAsync(orgA.Value, classA.ClassId, teacherMembership);
        var learner = await factory.CreateOrganizationPersonAsync(orgB.Value, await factory.GetUserPersonIdAsync(b.UserId));
        await factory.CreateEnrollmentAsync(orgB.Value, classB.ClassId, learner);
        var auth2 = await SignInGlobalSessionAsync(second, b);
        await SelectGlobalRoleFixtureAsync(second, b.UserId, "Parent");
        var boundary = (await receiver.GetFromJsonAsync<AccountChangePageResult>("/api/v1/realtime/account-inbox/changes", JsonOptions))!;
        await using var firstHub = CreateHubConnection(b.AccessToken); await using var secondHub = CreateHubConnection(auth2.AccessToken);
        await using var senderHub = CreateHubConnection(a.AccessToken);
        var received1 = new TaskCompletionSource<MessagingRealtimeNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
        var received2 = new TaskCompletionSource<MessagingRealtimeNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
        var readChanged = new TaskCompletionSource<MessagingRealtimeNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
        var accountEvents = Channel.CreateUnbounded<RealtimeInvalidation>();
        firstHub.On<MessagingRealtimeNotification>(MessagingRealtimeEventNames.ConversationChanged, change =>
        {
            if (change.Type == MessagingChangeType.MessageCreated) received1.TrySetResult(change);
            if (change.Type == MessagingChangeType.ReadCursorAdvanced) readChanged.TrySetResult(change);
        });
        secondHub.On<MessagingRealtimeNotification>(MessagingRealtimeEventNames.ConversationChanged, change =>
        { if (change.Type == MessagingChangeType.MessageCreated) received2.TrySetResult(change); });
        firstHub.On<RealtimeInvalidation>("ClientInvalidated", change => accountEvents.Writer.TryWrite(change));
        await firstHub.StartAsync(); await secondHub.StartAsync(); await senderHub.StartAsync();
        // هنوز هیچ SubscribeConversation یا ذخیرهٔ مخاطب برای دریافت اولین پیام انجام نشده است.
        var direct = await StartDirectAndReadAsync(sender, b.UserId, ConversationScope.Organization);
        Assert.Equal(ConversationScope.Personal, direct.Scope); Assert.Null(direct.OrganizationId);
        var sent = await SendMessageAndReadAsync(sender, direct.ConversationId, Guid.NewGuid(), "پیام سراسری بین دو آموزشگاه مستقل");
        Assert.Equal(sent.MessageId, (await factory.WaitForRealtimeAsync(received1.Task, sent.MessageId, TimeSpan.FromSeconds(15))).ResourceId);
        Assert.Equal(sent.MessageId, (await factory.WaitForRealtimeAsync(received2.Task, sent.MessageId, TimeSpan.FromSeconds(15))).ResourceId);
        var eventId = await WithGlobalMessagingDbAsync(db => db.MessagingChangeEvents.Where(change => change.ResourceId == sent.MessageId && change.ChangeType == MessagingChangeType.MessageCreated).Select(change => change.Id).SingleAsync());
        await WaitPolicyInvalidationAsync(accountEvents.Reader, eventId);
        var summary = Assert.Single((await receiver.GetFromJsonAsync<AccountInboxPageResult>("/api/v1/conversations/account", JsonOptions))!.Items);
        Assert.Equal(direct.ConversationId, summary.ConversationId); Assert.Equal(1, summary.UnreadCount);
        await firstHub.StopAsync();
        var operation = Guid.NewGuid();
        var offline = await SendMessageAndReadAsync(sender, direct.ConversationId, operation, "ارسال در زمان قطع دستگاه اول");
        var retry = await SendMessageAndReadAsync(sender, direct.ConversationId, operation, "ارسال در زمان قطع دستگاه اول");
        Assert.Equal(offline.MessageId, retry.MessageId);
        await firstHub.StartAsync();
        var replay = await DrainPolicyAccountChangesAsync(receiver, boundary.NextCursor);
        Assert.Contains(eventId, replay.Keys);
        Assert.Equal(2, (await receiver.GetFromJsonAsync<ConversationSummaryResult>($"/api/v1/conversations/{direct.ConversationId}/summary", JsonOptions))!.UnreadCount);
        var repeated = await DrainPolicyAccountChangesAsync(receiver, boundary.NextCursor);
        Assert.Equal(replay.Keys.Order(), repeated.Keys.Order());
        await AdvanceCursorAsync(second, direct.ConversationId, "delivered", offline.Sequence);
        await AdvanceCursorAsync(second, direct.ConversationId, "read", offline.Sequence);
        await factory.WaitForRealtimeAsync(readChanged.Task, direct.ConversationId, TimeSpan.FromSeconds(15));
        var afterRead = (await receiver.GetFromJsonAsync<ConversationSummaryResult>($"/api/v1/conversations/{direct.ConversationId}/summary", JsonOptions))!;
        Assert.Equal(0, afterRead.UnreadCount); Assert.Equal(offline.Sequence, afterRead.LastReadMessageSequence);
        var peerRead = (await sender.GetFromJsonAsync<ConversationPeerReadStateResult>($"/api/v1/conversations/{direct.ConversationId}/read-states", JsonOptions))!;
        Assert.Equal(offline.Sequence, peerRead.PeerReadThroughSequence);
        await firstHub.InvokeAsync("SubscribeConversation", direct.ConversationId);
        await senderHub.InvokeAsync("SubscribeConversation", direct.ConversationId);
        var typing = Channel.CreateUnbounded<TypingNotification>(); firstHub.On<TypingNotification>("TypingChanged", change => typing.Writer.TryWrite(change));
        await senderHub.InvokeAsync("SetTyping", direct.ConversationId, true);
        using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
        { var hint = await typing.Reader.ReadAsync(deadline.Token); Assert.Equal(a.UserId, hint.UserId); Assert.True(hint.IsTyping); }
        // امکان Direct به معنی افشای Presence نیست؛ پیش‌فرض Contacts همچنان حفظ است.
        var presence = (await receiver.GetFromJsonAsync<PresenceResult>($"/api/v1/people/{a.UserId}/presence", JsonOptions))!;
        Assert.Equal(MessagingPresenceState.Hidden, presence.State);
        var history = (await receiver.GetFromJsonAsync<ConversationMessagePageResult>($"/api/v1/conversations/{direct.ConversationId}/messages", JsonOptions))!;
        Assert.Equal(new[] { sent.MessageId, offline.MessageId }.Order(), history.Messages.Select(message => message.MessageId).Order());
        Assert.Equal(0, await factory.CountUserContactsAsync(a.UserId, b.UserId));
        Assert.Equal(orgB, (await receiver.GetFromJsonAsync<MakanApp.Application.Organization.AccessContext>("/api/v1/workspaces/current", JsonOptions))!.OrganizationId);
    }
}
