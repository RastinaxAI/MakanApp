using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MakanApp.IntegrationTests;

// فقط شناسهٔ مصنوعی، مرحله، زمان و نوع خطا ثبت می‌شوند؛ متن پیام، SQL و credential وارد شواهد نمی‌شوند.
public sealed class RealtimeTestDiagnostics
{
    private readonly ConcurrentQueue<Entry> _entries = new();
    private readonly ConcurrentDictionary<Guid, SqlStage> _activeSql = new();
    public void Record(Guid hostId, Guid resourceId, string stage)
    {
        _entries.Enqueue(new(hostId, resourceId, stage, DateTime.UtcNow));
        while (_entries.Count > 5000) _entries.TryDequeue(out _);
    }
    public void SqlStarted(Guid commandId, string stage) => _activeSql[commandId] = new(stage, DateTime.UtcNow);
    public void SqlFinished(Guid commandId) => _activeSql.TryRemove(commandId, out _);
    public SqlStage[] ActiveSql() => _activeSql.Values.OrderBy(stage => stage.StartedAtUtc).ToArray();
    public Entry[] ForResource(Guid resourceId) => _entries.Where(e => e.ResourceId == resourceId).ToArray();
    public Entry[] RecentPublications() => _entries.Where(e => !e.Stage.StartsWith("Sql:", StringComparison.Ordinal)).TakeLast(20).ToArray();
    public Entry[] RecentSqlFailures() => _entries.Where(e => e.Stage.StartsWith("Sql:", StringComparison.Ordinal)).TakeLast(10).ToArray();
    public sealed record Entry(Guid HostId, Guid ResourceId, string Stage, DateTime AtUtc);
    public sealed record SqlStage(string Stage, DateTime StartedAtUtc);
}

public sealed class RealtimeSqlDiagnostics(RealtimeTestDiagnostics diagnostics) : DbCommandInterceptor
{
    private void Start(DbCommand command, CommandEventData data)
    {
        if (!command.CommandText.Contains("RealtimeOutbox", StringComparison.OrdinalIgnoreCase)) return;
        var phase = command.CommandText.Contains("SELECT TOP (1)", StringComparison.OrdinalIgnoreCase) ? "Claim" :
            command.CommandText.Contains("UPDATE TOP", StringComparison.OrdinalIgnoreCase) ? "Repair" :
            command.CommandText.Contains("UPDLOCK, HOLDLOCK", StringComparison.OrdinalIgnoreCase) ? "FinalizeLock" : "ReadOrWrite";
        diagnostics.SqlStarted(data.CommandId, phase);
    }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data,
        InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    { Start(command, data); return ValueTask.FromResult(result); }
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData data,
        InterceptionResult<int> result, CancellationToken ct = default)
    { Start(command, data); return ValueTask.FromResult(result); }
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData data,
        DbDataReader result, CancellationToken ct = default)
    { diagnostics.SqlFinished(data.CommandId); return ValueTask.FromResult(result); }
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData data, int result, CancellationToken ct = default)
    { diagnostics.SqlFinished(data.CommandId); return ValueTask.FromResult(result); }
    public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData data, CancellationToken ct = default)
    {
        diagnostics.SqlFinished(data.CommandId);
        if (command.CommandText.Contains("RealtimeOutbox", StringComparison.OrdinalIgnoreCase))
            diagnostics.Record(Guid.Empty, Guid.Empty, "Sql:" + (data.Exception is SqlException sql ? sql.Number.ToString() : data.Exception.GetType().Name));
        return Task.CompletedTask;
    }
}

public sealed partial class MakanAppWebApplicationFactory
{
    public async Task<T> WaitForRealtimeAsync<T>(Task<T> pending, Guid resourceId, TimeSpan timeout)
    {
        try { return await pending.WaitAsync(timeout); }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            string state;
            try
            {
                using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await using var scope = Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
                var rows = await (from item in db.MessagingRealtimeOutboxMessages.AsNoTracking()
                    join change in db.MessagingChangeEvents.AsNoTracking() on item.ChangeEventId equals change.Id
                    where change.ResourceId == resourceId
                    select new { item.Id, item.AttemptCount, item.ClaimedUntilUtc, item.NextAttemptAtUtc, item.DispatchedAtUtc, change.ChangeType })
                    .ToArrayAsync(budget.Token);
                var workers = Services.GetServices<IHostedService>().OfType<MessagingRealtimeOutboxDispatcher>()
                    .Select(w => w.ExecuteTask?.Status.ToString()).ToArray();
                var sqlWaits = await ReadOwnRealtimeSqlWaitsAsync(budget.Token);
                state = JsonSerializer.Serialize(new { ResourceId = resourceId,
                    RootHostId = Services.GetRequiredService<RealtimeFailureSwitch>().HostId,
                    Publications = RealtimeDiagnostics.ForResource(resourceId), Rows = rows, Workers = workers,
                    Clock = Clock.GetUtcNow(), SqlFailures = RealtimeDiagnostics.RecentSqlFailures(),
                    ActiveSql = RealtimeDiagnostics.ActiveSql(), RecentPublications = RealtimeDiagnostics.RecentPublications(), SqlWaits = sqlWaits });
            }
            catch (Exception diagnosticFailure) { state = "DiagnosticFailure=" + diagnosticFailure.GetType().Name; }
            throw new TimeoutException("REALTIME_WAIT_FAILED " + state, exception);
        }
    }

    private async Task<object> ReadOwnRealtimeSqlWaitsAsync(CancellationToken ct)
    {
        try
        {
            // همان guard سخت LocalDB و نام مستقلِ fixture، پیش از هر اتصال اجرا می‌شود.
            await using var guard = CreateIsolatedSchemaContext();
            await using var connection = new SqlConnection(guard.Database.GetConnectionString());
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandTimeout = 3;
            command.CommandText = """
                SELECT r.session_id AS SessionId, r.blocking_session_id AS BlockingSessionId,
                    r.status AS Status, r.command AS Command, r.wait_type AS WaitType,
                    r.wait_time AS WaitMilliseconds, s.transaction_isolation_level AS IsolationLevel,
                    CASE WHEN q.text LIKE '%RealtimeOutbox%' THEN 'RealtimeQueue'
                         WHEN q.text LIKE '%Conversations%' THEN 'Conversation'
                         WHEN q.text LIKE '%ConversationParticipants%' THEN 'Participant' ELSE 'Other' END AS QueryArea
                FROM sys.dm_exec_requests r JOIN sys.dm_exec_sessions s ON r.session_id=s.session_id
                OUTER APPLY sys.dm_exec_sql_text(r.sql_handle) q
                WHERE r.database_id=DB_ID() AND r.session_id<>@@SPID;
                SELECT request_session_id AS SessionId, resource_type AS ResourceType,
                    request_mode AS LockMode, request_status AS LockStatus, COUNT(*) AS LockCount
                FROM sys.dm_tran_locks WHERE resource_database_id=DB_ID() AND request_session_id<>@@SPID
                GROUP BY request_session_id,resource_type,request_mode,request_status;
                """;
            var tables = new List<object>();
            await using var reader = await command.ExecuteReaderAsync(ct);
            do
            {
                var values = new List<Dictionary<string, object?>>();
                while (await reader.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>();
                    for (var index = 0; index < reader.FieldCount; index++)
                        row[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
                    values.Add(row);
                }
                tables.Add(values);
            } while (await reader.NextResultAsync(ct));
            return new { Status = "OWN_ISOLATED_DATABASE_ONLY", Tables = tables };
        }
        catch (Exception error)
        { return new { Status = "UNAVAILABLE", ErrorType = error.GetType().Name, SqlNumber = (error as SqlException)?.Number }; }
    }
}
