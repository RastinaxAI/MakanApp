using System.Collections.Concurrent;
using MakanApp.Domain.Commerce;

namespace MakanApp.Application.Ai;

public enum AiOperationStatus { Pending, Processing, Completed, Failed, CancellationRequested, Cancelled, Unknown }

public sealed record AiOperationReceipt(Guid OperationId, AiOperationStatus Status, DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc, Guid? ConversationId, Guid? ResponseId, DateTime? ReceiptExpiresAtUtc)
{
    public bool ResultAvailable => Status == AiOperationStatus.Completed && ResponseId.HasValue;
    // این نسخه فقط خواندنی است. هیچ‌یک از وضعیت‌ها مجوز اجرای دوباره نیست.
    public bool CanCancel => false;
    public bool CanRetry => false;
}

// فقط مشاهدهٔ اجرای زنده در همین میزبان. مالکیت، نتیجه و جلوگیری از تکرار همگی در SQL می‌مانند.
public sealed class AiOperationActivity
{
    private readonly ConcurrentDictionary<Guid, Execution> _active = new();

    public Execution Begin(Guid reservation, CancellationToken token)
    {
        var current = new Execution(this, reservation, token);
        if (!_active.TryAdd(reservation, current)) throw new InvalidOperationException("رزرو قبلاً در حال اجراست.");
        return current;
    }

    public AiOperationStatus? Observe(Guid reservation) =>
        _active.TryGetValue(reservation, out var current) ? current.State : null;

    public sealed class Execution(AiOperationActivity owner, Guid reservation, CancellationToken token) : IDisposable
    {
        private int _dispatched;
        internal AiOperationStatus State => token.IsCancellationRequested ? AiOperationStatus.CancellationRequested :
            Volatile.Read(ref _dispatched) == 0 ? AiOperationStatus.Pending : AiOperationStatus.Processing;
        public void Dispatch()
        {
            token.ThrowIfCancellationRequested();
            if (Interlocked.Exchange(ref _dispatched, 1) != 0)
                throw new InvalidOperationException("اجرای تکراری عملیات مجاز نیست.");
        }
        public void Dispose() => owner._active.TryRemove(new KeyValuePair<Guid, Execution>(reservation, this));
    }
}

public static class AiOperationRecovery
{
    public const int RetentionDays = 7;
    internal const string StoppedBeforeDispatch = "ai_cancelled_before_dispatch";

    public static AiOperationReceipt Read(Guid operation, Guid conversation, DateTime created, DateTime? completed,
        Guid? response, UsageReservation? reservation, AiOperationActivity? activity, DateTime now)
    {
        // ثبت اتمیک زوج پیام حتی در فاصله تا نهایی شدن رزرو، شاهد قطعی موفقیت است.
        var paired = completed.HasValue && response.HasValue;
        var state = paired ? AiOperationStatus.Completed : reservation?.Status switch
        {
            UsageReservationStatus.Reserved => activity?.Observe(reservation.Id) ?? AiOperationStatus.Unknown,
            UsageReservationStatus.Released when reservation.FinalizationReason == StoppedBeforeDispatch => AiOperationStatus.Cancelled,
            UsageReservationStatus.Released => AiOperationStatus.Failed,
            _ => AiOperationStatus.Unknown
        };
        var running = state is AiOperationStatus.Pending or AiOperationStatus.Processing or AiOperationStatus.CancellationRequested;
        var anchor = paired ? completed!.Value : reservation?.FinalizedAtUtc ?? reservation?.CreatedAtUtc ?? created;
        DateTime? expires = running ? null : Utc(anchor).AddDays(RetentionDays);
        if (now >= expires) throw Missing();
        return new(operation, state, Utc(created), paired ? Utc(completed!.Value) : null,
            paired ? conversation : null, paired ? response : null, expires);
    }

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    public static AiServiceException Missing() => new(AiInvocationErrorCodes.NotFound, "رسید عملیات در دسترس نیست.");
}
