using System.Data;
using MakanApp.Application.Ai;
using MakanApp.Domain.Intelligence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfAiConversationStore
{
    public async Task EnsureVisibleAsync(Guid user, Guid id, byte[] binding, CancellationToken ct)
    {
        if (!await db.AiConversations.AnyAsync(x => x.Id == id && x.OwnerUserId == user &&
            x.ContextFingerprint == binding && x.DeletedAtUtc == null, ct))
            throw Error(AiConversationErrorCodes.NotFound);
    }

    public async Task ApplyAsync(Guid user, Guid id, byte[] binding, AiHistoryChange change,
        Func<AiConversationState, CancellationToken, Task> authorize, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await LockOwner(user, ct);
        await LockConversation(id, ct);
        var conversation = await db.AiConversations.SingleOrDefaultAsync(c =>
            c.Id == id && c.OwnerUserId == user && c.ContextFingerprint == binding, ct)
            ?? throw Error(AiConversationErrorCodes.NotFound);
        if (conversation.DeletedAtUtc.HasValue && change is not DeleteHistory)
            throw Error(AiConversationErrorCodes.NotFound);
        await authorize(State(conversation), ct);
        switch (change)
        {
            case RenameHistory rename:
                conversation.Rename(rename.Title);
                break;
            case DeleteHistory:
                conversation.Delete(Now);
                break;
            case ChangeHistoryFeedback feedback:
                await SetFeedback(user, id, feedback, ct);
                break;
            default:
                throw Error(AiServiceErrorCodes.InvalidRequest);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task SetFeedback(Guid user, Guid id, ChangeHistoryFeedback command, CancellationToken ct)
    {
        var answer = await db.AiConversationTurns.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == command.ResponseId && x.OwnerUserId == user && x.ConversationId == id &&
            x.Role == AiConversationTurnRole.Assistant && x.IsCompleted, ct) ?? throw Error(AiConversationErrorCodes.NotFound);
        var current = await db.Set<AiResponseFeedback>().SingleOrDefaultAsync(x => x.ResponseId == answer.Id, ct);
        if (command.Feedback is not { } value) current?.Remove(Now);
        else if (current is null) db.Add(AiResponseFeedback.Create(answer, user, value.Rating, value.Comment?.Trim(), Now));
        else current.Set(value.Rating, value.Comment?.Trim(), Now);
    }
}
