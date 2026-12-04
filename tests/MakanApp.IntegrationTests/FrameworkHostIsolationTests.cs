using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace MakanApp.IntegrationTests;

[Collection(WorkerRecoverySqlCollection.Name)]
public sealed class FrameworkHostIsolationTests
{
    [Fact]
    public async Task IsolatedSchemaPrecedesHostAndChildHostsCannotFollowAnotherProcessDatabaseSetting()
    {
        using var observation = new HostObservation();
        await using var factory = MakanAppWebApplicationFactory.CreateKnowledgeProbe();
        var initialized = false;
        var original = Environment.GetEnvironmentVariable("ConnectionStrings__MakanDatabase");
        try
        {
            await ((IAsyncLifetime)factory).InitializeAsync(); initialized = true;
            // مشاهدهٔ Host نباید خودش باعث ساخته‌شدن Host شود؛ ترتیب چرخهٔ عمر واقعاً بررسی می‌شود.
            var host = Assert.IsAssignableFrom<IHost>(observation.BuiltHost);
            Assert.True(host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.IsCancellationRequested);
            Assert.NotNull(Assert.Single(host.Services.GetServices<IHostedService>().OfType<MessagingRealtimeOutboxDispatcher>()).ExecuteTask);
            string expected;
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
                expected = db.Database.GetConnectionString()!;
                var sql = new SqlConnectionStringBuilder(expected);
                Assert.StartsWith(MakanAppWebApplicationFactory.KnowledgeProbeDatabasePrefix, sql.InitialCatalog);
                Assert.True(await db.Database.CanConnectAsync());
                Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
            }
            // مقصد جایگزین نیز فقط نام مصنوعی و ساخته‌نشدهٔ LocalDB است؛ هیچ دیتابیس عادی لمس نمی‌شود.
            var decoy = new SqlConnectionStringBuilder(expected)
            { InitialCatalog = MakanAppWebApplicationFactory.KnowledgeProbeDatabasePrefix + Guid.NewGuid().ToString("N") };
            Environment.SetEnvironmentVariable("ConnectionStrings__MakanDatabase", decoy.ConnectionString);
            using var child = factory.WithWebHostBuilder(_ => { });
            using var client = child.CreateClient();
            await using (var scope = child.Services.CreateAsyncScope())
            {
                var actual = scope.ServiceProvider.GetRequiredService<MakanDbContext>().Database.GetConnectionString();
                var expectedSql = new SqlConnectionStringBuilder(expected); var actualSql = new SqlConnectionStringBuilder(actual);
                Assert.Equal(expectedSql.DataSource, actualSql.DataSource);
                Assert.Equal(expectedSql.InitialCatalog, actualSql.InitialCatalog);
            }
            using var ready = await client.GetAsync("/health/ready");
            Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__MakanDatabase", original);
            if (initialized) await ((IAsyncLifetime)factory).DisposeAsync();
        }
    }

    private sealed class HostObservation : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly ConcurrentBag<IDisposable> _subscriptions = [];
        private IHost? _host;
        public HostObservation() => _subscriptions.Add(DiagnosticListener.AllListeners.Subscribe(this));
        public IHost? BuiltHost => Volatile.Read(ref _host);
        public void OnNext(DiagnosticListener listener)
        { if (listener.Name == "Microsoft.Extensions.Hosting") _subscriptions.Add(listener.Subscribe(this)); }
        public void OnNext(KeyValuePair<string, object?> entry)
        { if (entry.Key == "HostBuilt" && entry.Value is IHost host) Interlocked.CompareExchange(ref _host, host, null); }
        public void OnError(Exception error) { }
        public void OnCompleted() { }
        public void Dispose() { foreach (var subscription in _subscriptions) subscription.Dispose(); }
    }
}
