using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.IntegrationTests;

// مالکیت به یک ایجاد موفق، نمونهٔ سرور و نسل مشخصی از دیتابیس محدود است.
internal sealed class OwnedTestDatabase : IAsyncDisposable
{
    private const string Marker = "MakanTestOwner";
    private readonly string _name;
    private readonly string _master;
    private readonly string _pool;
    private readonly Guid _marker;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Identity? _identity;

    private sealed record Identity(string Server, Guid Master, Guid Database);

    internal OwnedTestDatabase(SqlConnectionStringBuilder target)
        : this(target, Guid.NewGuid()) { }

    private OwnedTestDatabase(SqlConnectionStringBuilder target, Guid marker)
    {
        IsolatedTestSql.RequireTarget(target);
        _name = target.InitialCatalog;
        _pool = IsolatedTestSql.ForDatabase(_name, target.Pooling, target.MultipleActiveResultSets).ConnectionString;
        var admin = IsolatedTestSql.ForDatabase(_name, pooling: false);
        admin.InitialCatalog = "master";
        _master = admin.ConnectionString;
        _marker = marker;
    }

    internal static async Task<bool> CanConnectAsync(SqlConnectionStringBuilder target)
    {
        IsolatedTestSql.RequireTarget(target);
        // نتیجهٔ منفی ورود قبل از CREATE نباید در pool مهاجرت یا میزبان ذخیره شود.
        var probe = IsolatedTestSql.ForDatabase(target.InitialCatalog, pooling: false,
            mars: target.MultipleActiveResultSets);
        await using var db = new MakanDbContext(new DbContextOptionsBuilder<MakanDbContext>()
            .UseSqlServer(probe.ConnectionString).Options);
        return await db.Database.CanConnectAsync();
    }

    internal static async Task RunAsync(SqlConnectionStringBuilder target, Func<Task> test)
    {
        var owner = new OwnedTestDatabase(target);
        await owner.InitializeAsync(test);
        await owner.DisposeAsync();
    }

    internal async Task InitializeAsync(Func<Task> initialize, CancellationToken cancellation = default)
    {
        await ClaimAsync(null, cancellation);
        await WithCleanupOnFailureAsync(initialize, DisposeAsync);
    }

    internal static async Task WithCleanupOnFailureAsync(Func<Task> action, Func<ValueTask> cleanup)
    {
        try { await action(); }
        catch (Exception original)
        {
            try { await cleanup(); }
            catch (Exception secondary) { throw new AggregateException(original, secondary); }
            throw;
        }
    }

    // فقط Restore واقعی که از همین منبع، با مقصد تازه و بدون REPLACE انجام شده است.
    internal async Task<OwnedTestDatabase> RestoreAsync(string name, Func<Task> restore)
    {
        var source = _identity ?? throw new InvalidOperationException("منبع مالکیت ندارد.");
        var target = new OwnedTestDatabase(IsolatedTestSql.ForDatabase(name), _marker);
        await target.ClaimAsync((source, restore), CancellationToken.None);
        return target;
    }

    private async Task ClaimAsync((Identity Source, Func<Task> Restore)? backup, CancellationToken cancellation)
    {
        await _gate.WaitAsync(cancellation);
        try
        {
            if (_identity != null) throw new InvalidOperationException("مالکیت قبلاً ثبت شده است.");
            await using var master = new SqlConnection(_master);
            await LockAsync(master, cancellation);
            await using var command = master.CreateCommand();
            command.CommandText = "SELECT DB_ID(@name)";
            command.Parameters.AddWithValue("@name", _name);
            if (await command.ExecuteScalarAsync(cancellation) is not DBNull)
                throw new InvalidOperationException("نام دیتابیس آزمایش از قبل موجود است.");

            // بعد از آغاز DDL، ثبت رسید را با لغو نیمه‌کاره رها نمی‌کنیم.
            cancellation.ThrowIfCancellationRequested();
            if (backup is { } copy)
                await copy.Restore();
            else
            {
                command.CommandText = $"CREATE DATABASE [{_name}]";
                await command.ExecuteNonQueryAsync();
            }

            // نام پیش از ورود به هر عبارت SQL با فهرست مجاز محدود شده است.
            command.Parameters.AddWithValue("@marker", _marker);
            command.CommandText = $"""
                USE [{_name}];
                {(backup is null ? $"EXEC sys.sp_addextendedproperty @name=N'{Marker}', @value=@marker;" : "")}
                SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')), m.database_guid, d.database_guid
                FROM master.sys.database_recovery_status d CROSS JOIN master.sys.database_recovery_status m
                WHERE m.database_id=1 AND d.database_id=DB_ID() AND DB_NAME()=@name
                AND EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0
                            AND name=N'{Marker}' AND CONVERT(uniqueidentifier,value)=@marker);
                """;
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) throw new InvalidOperationException("رسید ایجاد دیتابیس معتبر نیست.");
            var id = new Identity(reader.GetString(0), reader.GetGuid(1), reader.GetGuid(2));
            if (backup is { } previous && (previous.Source.Server != id.Server ||
                previous.Source.Master != id.Master || previous.Source.Database == id.Database))
                throw new InvalidOperationException("هویت بازیابی مستقل نیست.");
            _identity = id;
            using var pool = new SqlConnection(_pool);
            SqlConnection.ClearPool(pool);
        }
        finally { _gate.Release(); }

        if (backup is null)
        {
            await WithCleanupOnFailureAsync(async () =>
            {
                cancellation.ThrowIfCancellationRequested();
                await using var master = new SqlConnection(_master);
                await master.OpenAsync(cancellation);
                await using var command = master.CreateCommand();
                // رفتار ساخت دیتابیس توسط EF Core SQL Server حفظ می‌شود.
                command.CommandText = $"ALTER DATABASE [{_name}] SET READ_COMMITTED_SNAPSHOT ON";
                await command.ExecuteNonQueryAsync(cancellation);
            }, DisposeAsync);
        }
    }

    private async Task LockAsync(SqlConnection master, CancellationToken cancellation)
    {
        await master.OpenAsync(cancellation);
        await using var cmd = master.CreateCommand();
        cmd.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource=@resource, @LockMode='Exclusive',
                @LockOwner='Session', @LockTimeout=15000;
            IF @result < 0 THROW 51000, 'TEST_DATABASE_LOCK_FAILED', 1;
            """;
        cmd.Parameters.AddWithValue("@resource", "MakanFixture:" + _name.ToUpperInvariant());
        await cmd.ExecuteNonQueryAsync(cancellation);
    }

    // قابلیت فقط‌خواندنی برای آزمون نسل قبلی، بدون انتقال اجازهٔ حذف.
    internal Func<Task> CaptureVerifier()
    {
        var captured = _identity ?? throw new InvalidOperationException("رسید موجود نیست.");
        return async () =>
        {
            await using var master = new SqlConnection(_master);
            await LockAsync(master, CancellationToken.None);
            await using var command = master.CreateCommand();
            Verify(command, captured);
            await command.ExecuteNonQueryAsync();
        };
    }

    private void Verify(SqlCommand command, Identity id)
    {
        command.Parameters.AddWithValue("@server", id.Server);
        command.Parameters.AddWithValue("@master", id.Master);
        command.Parameters.AddWithValue("@database", id.Database);
        command.Parameters.AddWithValue("@marker", _marker);
        command.Parameters.AddWithValue("@name", _name);
        // قفل نشست تا پایان batch برقرار است. داخل خود مقصد پیش از قطع اتصال‌ها
        // و دوباره در master بلافاصله پیش از DROP، هویت کنترل می‌شود.
        command.CommandText = $"""
            USE [{_name}];
            IF DB_NAME()<>@name OR NOT EXISTS (
                SELECT 1 FROM master.sys.database_recovery_status d CROSS JOIN master.sys.database_recovery_status m
                WHERE d.database_id=DB_ID() AND d.database_guid=@database
                  AND m.database_id=1 AND m.database_guid=@master AND SERVERPROPERTY('ServerName')=@server)
               OR NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0
                              AND name=N'{Marker}' AND TRY_CONVERT(uniqueidentifier,value)=@marker)
                THROW 51001, 'TEST_DATABASE_OWNERSHIP_LOST', 1;
            """;
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_identity is not { } id) return;
            await using var master = new SqlConnection(_master);
            await LockAsync(master, CancellationToken.None);
            await using var command = master.CreateCommand();
            Verify(command, id);
            command.CommandText += Environment.NewLine + $"""
                ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                USE master;
                IF NOT EXISTS (SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID(@name) AND database_guid=@database)
                    THROW 51001, 'TEST_DATABASE_OWNERSHIP_LOST', 1;
                DROP DATABASE [{_name}];
                """;
            await command.ExecuteNonQueryAsync();
            _identity = null;
            using var pool = new SqlConnection(_pool);
            SqlConnection.ClearPool(pool);
        }
        finally { _gate.Release(); }
    }
}
