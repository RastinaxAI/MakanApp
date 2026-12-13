using System.Data;
using MakanApp.Application.Ai;
using MakanApp.Domain.Intelligence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfAiConversationStore
{
    public async Task<IReadOnlyList<AiHistoryConversation>> ListAuthorizedAsync(Guid user, byte[] binding,
        AiHistoryPosition? before, int limit, Func<AiConversationState, CancellationToken, Task<bool>> visible, CancellationToken ct)
    {
        var items = new List<AiHistoryConversation>(limit);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var owned = db.AiConversations.AsNoTracking().Where(c => c.OwnerUserId == user && c.ContextFingerprint == binding &&
            db.AiConversationTurns.Any(t => t.ConversationId == c.Id && t.Role == AiConversationTurnRole.Assistant && t.IsCompleted));
        while (items.Count < limit)
        {
            var query = owned;
            if (before is { } cursor)
                query = query.Where(c => c.UpdatedAtUtc < cursor.UpdatedAtUtc ||
                    c.UpdatedAtUtc == cursor.UpdatedAtUtc && c.Id.CompareTo(cursor.ConversationId) < 0);
            var batch = await query.OrderByDescending(c => c.UpdatedAtUtc).ThenByDescending(c => c.Id).Take(32).ToListAsync(ct);
            foreach (var conversation in batch)
            {
                if (await visible(State(conversation), ct))
                    items.Add(new(conversation.Id, DateTime.SpecifyKind(conversation.UpdatedAtUtc, DateTimeKind.Utc)));
                if (items.Count == limit) break;
            }
            if (batch.Count < 32) break;
            before = new(batch[^1].UpdatedAtUtc, batch[^1].Id);
        }
        await tx.CommitAsync(ct);
        return items;
    }

    public async Task<IReadOnlyList<AiTranscriptPair>> ReadTranscriptAsync(Guid user, Guid id, byte[] binding, long? before,
        int limit, Func<AiConversationState, CancellationToken, Task> authorize, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var conversation = await Owned(user, id, binding, ct);
        await authorize(State(conversation), ct);
        var pairs = await (from prompt in db.AiConversationTurns.AsNoTracking()
            join answer in db.AiConversationTurns on new { prompt.OwnerUserId, prompt.ConversationId, prompt.OperationId }
                equals new { answer.OwnerUserId, answer.ConversationId, answer.OperationId }
            where prompt.OwnerUserId == user && prompt.ConversationId == id && prompt.Role == AiConversationTurnRole.User &&
                answer.Role == AiConversationTurnRole.Assistant && prompt.IsCompleted && answer.IsCompleted &&
                (!before.HasValue || prompt.Sequence < before)
            orderby prompt.Sequence descending
            select new AiTranscriptPair(prompt.Sequence, prompt.Text!, answer.Text!)).Take(limit).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return pairs;
    }
}
