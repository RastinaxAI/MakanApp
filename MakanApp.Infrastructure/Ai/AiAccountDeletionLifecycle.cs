using MakanApp.Application.Identity;
using MakanApp.Domain.Intelligence;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed class AiAccountDeletionLifecycle(MakanDbContext db) : IAiAccountDeletionLifecycle
{
    public async Task PurgePrivateContextAsync(AccountDeletionExecutionContext context, CancellationToken ct)
    {
        // فقط مرحلهٔ دارای تراکنشِ حذف نهایی حساب. بازخورد فعال و کنارگذاشته‌شده پیش از پاسخ حذف می‌شوند.
        if (db.Database.CurrentTransaction is null)
            throw new AccountDeletionExecutionException(AccountDeletionErrorCodes.InvariantFailed);
        var turns = db.AiConversationTurns.Where(s => s.OwnerUserId == context.UserId);
        await db.Set<AiResponseFeedback>().Where(f => turns.Any(t => t.Id == f.ResponseId)).ExecuteDeleteAsync(ct);
        await turns.ExecuteDeleteAsync(ct);
        await db.AiConversations.Where(s => s.OwnerUserId == context.UserId).ExecuteDeleteAsync(ct);
        await db.AssistantContextSelections.Where(s => s.UserId == context.UserId).ExecuteDeleteAsync(ct);
    }
    public async Task VerifyAsync(AccountDeletionExecutionContext context, CancellationToken ct)
    {
        if (await db.AssistantContextSelections.AnyAsync(s => s.UserId == context.UserId, ct) ||
            await db.AiConversations.AnyAsync(s => s.OwnerUserId == context.UserId, ct) ||
            await db.AiConversationTurns.AnyAsync(s => s.OwnerUserId == context.UserId, ct))
            throw new AccountDeletionExecutionException(AccountDeletionErrorCodes.InvariantFailed);
    }
}
