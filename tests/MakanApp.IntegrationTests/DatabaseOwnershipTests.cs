using Microsoft.Data.SqlClient;
using Xunit;

namespace MakanApp.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class DatabaseOwnershipTests
{
    private static SqlConnectionStringBuilder Target() =>
        IsolatedTestSql.ForDatabase($"MakanApp_Owner_{Guid.NewGuid():N}", pooling: false);

    private static async Task<object?> ScalarAsync(SqlConnectionStringBuilder settings, string sql)
    {
        IsolatedTestSql.RequireTarget(settings);
        await using var db = new SqlConnection(settings.ConnectionString);
        await db.OpenAsync();
        await using var command = db.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }

    private static async Task<bool> ExistsAsync(SqlConnectionStringBuilder settings)
    {
        IsolatedTestSql.RequireTarget(settings);
        var master = new SqlConnectionStringBuilder(settings.ConnectionString) { InitialCatalog = "master" };
        await using var db = new SqlConnection(master.ConnectionString);
        await db.OpenAsync();
        await using var command = db.CreateCommand();
        command.CommandText = "SELECT DB_ID(@name)";
        command.Parameters.AddWithValue("@name", settings.InitialCatalog);
        return await command.ExecuteScalarAsync() is not (null or DBNull);
    }

    [Fact]
    public async Task SuccessfulDatabaseCreationAndCleanup()
    {
        var settings = Target();
        await OwnedTestDatabase.RunAsync(settings, async () => Assert.True(await ExistsAsync(settings)));
        Assert.False(await ExistsAsync(settings));
    }

    [Fact]
    public async Task ExistingDatabaseCollisionDoesNotAcquireOwnership()
    {
        var settings = Target();
        await OwnedTestDatabase.RunAsync(settings, async () =>
        {
            var other = new OwnedTestDatabase(settings);
            await Assert.ThrowsAsync<InvalidOperationException>(() => other.InitializeAsync(() => Task.CompletedTask));
            await other.DisposeAsync();
            Assert.True(await ExistsAsync(settings));
        });
    }

    [Fact]
    public async Task FailedDatabaseCreationNeverClaimsOwnership()
    {
        var settings = Target();
        var owner = new OwnedTestDatabase(settings);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            owner.InitializeAsync(() => Task.CompletedTask, new CancellationToken(true)));
        await OwnedTestDatabase.RunAsync(settings, async () =>
        {
            await owner.DisposeAsync();
            Assert.True(await ExistsAsync(settings));
        });
    }

    [Fact]
    public async Task InitializationFailureAfterCreationRetainsOriginalError()
    {
        var settings = Target();
        var failure = new InvalidDataException();
        var thrown = await Assert.ThrowsAsync<InvalidDataException>(() =>
            OwnedTestDatabase.RunAsync(settings, () => throw failure));
        Assert.Same(failure, thrown);
        Assert.False(await ExistsAsync(settings));
    }

    [Fact]
    public async Task CleanupWithoutOwnershipLeavesExistingDatabaseAlone()
    {
        var settings = Target();
        await OwnedTestDatabase.RunAsync(settings, async () =>
        {
            await new OwnedTestDatabase(settings).DisposeAsync();
            Assert.True(await ExistsAsync(settings));
        });
    }

    [Fact]
    public async Task RepeatedDisposalIsIdempotent()
    {
        var settings = Target();
        var owner = new OwnedTestDatabase(settings);
        await owner.InitializeAsync(() => Task.CompletedTask);
        await Task.WhenAll(owner.DisposeAsync().AsTask(), owner.DisposeAsync().AsTask());
        await owner.DisposeAsync();
        Assert.False(await ExistsAsync(settings));
    }

    [Fact]
    public async Task ParallelFixtureIsolation()
    {
        var settings = new[] { Target(), Target() };
        var gates = settings.Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        await Task.WhenAll(settings.Select((db, i) => OwnedTestDatabase.RunAsync(db, async () =>
        {
            await ScalarAsync(db, $"CREATE TABLE dbo.Sentinel (v int NOT NULL); INSERT dbo.Sentinel VALUES ({i});");
            gates[i].SetResult();
            await gates[1 - i].Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(i, await ScalarAsync(db, "SELECT v FROM dbo.Sentinel"));
        })));
        foreach (var db in settings) Assert.False(await ExistsAsync(db));
    }

    [Fact]
    public async Task ChangedConnectionTargetCannotRedirectCleanup()
    {
        var original = Target();
        var changed = new SqlConnectionStringBuilder(original.ConnectionString);
        var foreign = Target();
        await OwnedTestDatabase.RunAsync(foreign, async () =>
        {
            await OwnedTestDatabase.RunAsync(changed, () =>
            {
                changed.InitialCatalog = foreign.InitialCatalog;
                changed.DataSource = "not-a-server";
                return Task.CompletedTask;
            });
            Assert.False(await ExistsAsync(original));
            Assert.True(await ExistsAsync(foreign));
            Assert.Throws<InvalidOperationException>(() => new OwnedTestDatabase(changed));
        });
    }

    [Fact]
    public async Task CancellationDuringInitializationReleasesCreatedDatabase()
    {
        var settings = Target();
        using var cts = new CancellationTokenSource();
        var owner = new OwnedTestDatabase(settings);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => owner.InitializeAsync(async () =>
        {
            Assert.True(await ExistsAsync(settings));
            cts.Cancel();
            cts.Token.ThrowIfCancellationRequested();
        }, cts.Token));
        Assert.False(await ExistsAsync(settings));
    }

    [Fact]
    public async Task ForeignDatabasePreservationAfterFailedRestore()
    {
        var source = Target();
        var other = Target();
        await using var owner = new OwnedTestDatabase(source);
        await owner.InitializeAsync(() => Task.CompletedTask);
        await OwnedTestDatabase.RunAsync(other, async () =>
        {
            await ScalarAsync(other, "CREATE TABLE dbo.Sentinel(v int); INSERT dbo.Sentinel VALUES (73)");
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                owner.RestoreAsync(other.InitialCatalog, () => throw new InvalidDataException()));
            Assert.Equal(73, await ScalarAsync(other, "SELECT v FROM dbo.Sentinel"));
        });
    }

    [Fact]
    public async Task LostOwnershipEvidenceStopsCleanupBeforeSingleUser()
    {
        var settings = Target();
        await using var owner = new OwnedTestDatabase(settings);
        await owner.InitializeAsync(() => Task.CompletedTask);
        var marker = Assert.IsType<Guid>(await ScalarAsync(settings,
            "SELECT CONVERT(uniqueidentifier,value) FROM sys.extended_properties WHERE class=0 AND name=N'MakanTestOwner'"));
        try
        {
            await ScalarAsync(settings, "EXEC sys.sp_dropextendedproperty @name=N'MakanTestOwner'");
            var ex = await Assert.ThrowsAsync<SqlException>(() => owner.DisposeAsync().AsTask());
            Assert.Equal(51001, ex.Number);
            Assert.Equal(0, await ScalarAsync(settings, "SELECT CONVERT(int,user_access) FROM sys.databases WHERE database_id=DB_ID()"));
        }
        finally
        {
            await ScalarAsync(settings, $"DECLARE @v uniqueidentifier='{marker:D}'; EXEC sys.sp_addextendedproperty @name=N'MakanTestOwner', @value=@v;");
        }
    }

    [Fact]
    public async Task DatabaseRecreatedWithSameNameRejectsPreviousReceipt()
    {
        var settings = Target();
        var first = new OwnedTestDatabase(settings);
        await first.InitializeAsync(() => Task.CompletedTask);
        var verifyFirst = first.CaptureVerifier();
        await verifyFirst();
        await first.DisposeAsync();
        await OwnedTestDatabase.RunAsync(settings, async () =>
        {
            var error = await Assert.ThrowsAsync<SqlException>(verifyFirst);
            Assert.Equal(51001, error.Number);
            await first.DisposeAsync();
            Assert.True(await ExistsAsync(settings));
        });
    }

    [Fact]
    public async Task SecondaryCleanupErrorDoesNotHideOriginal()
    {
        var original = new InvalidDataException();
        var cleanup = new IOException();
        var combined = await Assert.ThrowsAsync<AggregateException>(() =>
            OwnedTestDatabase.WithCleanupOnFailureAsync(() => throw original, () => throw cleanup));
        Assert.Equal(new Exception[] { original, cleanup }, combined.InnerExceptions);
    }

    [Fact]
    public async Task ConcurrentIndependentObserversUseOriginalLoginWithoutDisclosure()
    {
        var settings = Target();
        await OwnedTestDatabase.RunAsync(settings, async () =>
        {
            await using var blocker = new SqlConnection(settings.ConnectionString);
            await blocker.OpenAsync();
            await using var transaction = await blocker.BeginTransactionAsync();
            var observer = IsolatedTestSql.Observer(blocker);
            Assert.False(observer.PersistSecurityInfo);
            Assert.False(observer.Pooling);
            Assert.False(observer.Enlist);
            Assert.Equal(settings.Encrypt, observer.Encrypt);
            Assert.Equal(settings.IntegratedSecurity, observer.IntegratedSecurity);
            Assert.Equal(settings.InitialCatalog, observer.InitialCatalog);
            Assert.True(string.IsNullOrEmpty(new SqlConnectionStringBuilder(blocker.ConnectionString).Password));
            await using var first = new SqlConnection(observer.ConnectionString);
            await using var second = new SqlConnection(IsolatedTestSql.Observer(blocker).ConnectionString);
            await Task.WhenAll(first.OpenAsync(), second.OpenAsync());
            Assert.Equal(3, new[] { blocker.ServerProcessId, first.ServerProcessId, second.ServerProcessId }.Distinct().Count());
            Assert.True(string.IsNullOrEmpty(new SqlConnectionStringBuilder(first.ConnectionString).Password));
            await using var command = first.CreateCommand();
            command.CommandText = "SELECT @@TRANCOUNT";
            Assert.Equal(0, await command.ExecuteScalarAsync());
            await transaction.RollbackAsync();
        });
    }

    [Fact]
    public void ClosedObserverDoesNotExposeCredentials()
    {
        var settings = Target();
        using var sql = new SqlConnection(settings.ConnectionString);
        var error = Assert.Throws<InvalidOperationException>(() => IsolatedTestSql.Observer(sql));
        Assert.DoesNotContain("Password", error.Message);
        if (settings.Password.Length > 0) Assert.False(error.ToString().Contains(settings.Password, StringComparison.Ordinal));
    }
}
