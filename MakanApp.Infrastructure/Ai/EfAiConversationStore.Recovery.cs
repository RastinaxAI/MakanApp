using System.Data;
using MakanApp.Application.Ai;
using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Knowledge;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfAiConversationStore
{
    public async Task<AiOperationReceipt> ReadOperationAsync(Guid user, Guid operation, byte[] binding,
        Func<AiConversationState, CancellationToken, Task> authorize, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await LockOwner(user, ct);
        var turns = await db.AiConversationTurns.AsNoTracking()
            .Where(x => x.OwnerUserId == user && x.OperationId == operation)
            .Select(x => new { x.Role, x.ConversationId, x.Id, x.Sequence, x.IsCompleted, x.CreatedAtUtc, x.CompletedAtUtc, x.IntentHash })
            .ToListAsync(ct);
        var prompt = turns.SingleOrDefault(x => x.Role == AiConversationTurnRole.User) ?? throw AiOperationRecovery.Missing();
        await LockConversation(prompt.ConversationId, ct);
        var conversation = await Owned(user, prompt.ConversationId, binding, ct);
        var answer = turns.SingleOrDefault(x => x.Role == AiConversationTurnRole.Assistant && x.IsCompleted &&
            x.ConversationId == prompt.ConversationId && x.Sequence == prompt.Sequence + 1 &&
            x.IntentHash.SequenceEqual(prompt.IntentHash) && x.CompletedAtUtc == prompt.CompletedAtUtc);

        // نسخه‌های انتخاب‌شده پیش از ساخته شدن پاسخ هم باید مجاز باشند.
        var selection = await db.Set<AiSourceSelectionOperation>().AsNoTracking().Include(x => x.Pins)
            .SingleOrDefaultAsync(x => x.UserId == user && x.OperationId == operation, ct);
        var state = State(conversation);
        await authorize(state, ct);
        if (selection is not null)
        {
            if (!selection.PayloadHash.SequenceEqual(prompt.IntentHash) || selection.Pins.Count == 0)
                throw AiOperationRecovery.Missing();
            var pins = selection.Pins.OrderBy(x => x.SourceId).Select(x => new AiConversationSourcePin(x.SourceId, x.Number)).ToArray();
            if (!pins.SequenceEqual(state.SourcePins)) await authorize(state with { SourcePins = pins }, ct);
        }

        var reservation = await db.UsageReservations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.ConsumerUserId == user && x.OperationId == operation, ct);
        if (reservation is not null && !reservation.PayloadHash.SequenceEqual(prompt.IntentHash))
            throw AiOperationRecovery.Missing();
        var receipt = AiOperationRecovery.Read(operation, prompt.ConversationId, prompt.CreatedAtUtc,
            prompt.IsCompleted ? prompt.CompletedAtUtc : null, answer?.Id, reservation, activity, Now);
        await tx.CommitAsync(ct);
        return receipt;
    }
}
