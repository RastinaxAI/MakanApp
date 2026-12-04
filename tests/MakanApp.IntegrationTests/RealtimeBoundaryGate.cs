using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MakanApp.IntegrationTests;

// Gate تک‌مرحله‌ای صرفاً برای بازتولید قطعی race در fixture ایزوله است.
public sealed class RealtimeBoundaryGate : DbCommandInterceptor
{
    private State? _armed;
    public (Task Entered, Action Release) Arm() => Arm(false);
    public (Task Entered, Action Release) ArmContactDiscovery() => Arm(true);
    private (Task Entered, Action Release) Arm(bool discovery)
    {
        var state = new State(discovery);
        if (Interlocked.CompareExchange(ref _armed, state, null) is not null) throw new InvalidOperationException("Gate آزمون قبلاً فعال است.");
        return (state.Entered.Task, () => state.Released.TrySetResult());
    }
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        // این توقف پس از پایان Query رضایت و پیش از Query تطبیق است؛ SQL lock نگه نمی‌دارد.
        var state = Volatile.Read(ref _armed);
        if (state?.Discovery == true && command.CommandText.Contains("[UserCredentials]", StringComparison.Ordinal) &&
            command.CommandText.Contains("[NormalizedIdentifier]", StringComparison.Ordinal) &&
            Interlocked.CompareExchange(ref _armed, null, state) == state)
            await PauseAsync(state, cancellationToken);
        return result;
    }
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        var state = Volatile.Read(ref _armed);
        if (state?.Discovery == false && command.CommandText.Contains("MIN_ACTIVE_ROWVERSION", StringComparison.OrdinalIgnoreCase) &&
            Interlocked.CompareExchange(ref _armed, null, state) == state)
            await PauseAsync(state, cancellationToken);
        return result;
    }
    private static async Task PauseAsync(State state, CancellationToken ct)
    { state.Entered.TrySetResult(); await state.Released.Task.WaitAsync(TimeSpan.FromSeconds(10), ct); }
    private sealed class State(bool discovery)
    {
        internal bool Discovery { get; } = discovery;
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
