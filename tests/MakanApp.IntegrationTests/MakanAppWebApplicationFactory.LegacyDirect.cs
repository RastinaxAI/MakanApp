using MakanApp.Domain.Messaging;
using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace MakanApp.IntegrationTests;

public sealed record LegacyOrganizationDirectFixture(Guid ConversationId, Guid OrganizationId);

public sealed partial class MakanAppWebApplicationFactory
{
    // فقط ساخت دادهٔ تاریخیِ تست است؛ API جدید، Direct سازمانی ایجاد نمی‌کند و HTTP جعلی برگردانده نمی‌شود.
    public async Task<LegacyOrganizationDirectFixture> CreateLegacyOrganizationDirectFixtureAsync(
        Guid organizationId, Guid firstUserId, Guid secondUserId)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var now = Clock.GetUtcNow().UtcDateTime;
        var conversation = Conversation.CreateDirect(ConversationScope.Organization, organizationId,
            firstUserId, secondUserId, now);
        db.Conversations.Add(conversation);
        db.ConversationParticipants.AddRange(ConversationParticipant.CreateActive(conversation.Id, firstUserId, now),
            ConversationParticipant.CreateActive(conversation.Id, secondUserId, now));
        var change = MessagingChangeEvent.Create(conversation.Id, conversation.AllocateNextChangeSequence(),
            MessagingChangeType.ConversationChanged, conversation.Id, null, now, firstUserId);
        db.MessagingChangeEvents.Add(change);
        db.MessagingRealtimeOutboxMessages.Add(MessagingRealtimeOutboxMessage.Create(change, now));
        await db.SaveChangesAsync();
        return new(conversation.Id, organizationId);
    }
}
