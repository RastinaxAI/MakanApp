using MakanApp.Application.Ai;
using MakanApp.Application.Platform;
using MakanApp.Infrastructure.Ai;
using System.Net;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class UpstreamHealthTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IndependentHealthUsesEvidenceFreshnessAndConfigurationInOrder(bool ai)
    {
        var clock = new Clock();
        var signals = new UpstreamHealth(clock);
        var target = ai ? signals.Ai : signals.Knowledge;
        var peer = ai ? signals.Knowledge : signals.Ai;
        peer.Record(true);
        Assert.Equal(PlatformServiceStatus.Unknown, target.Read(true).Status);
        target.Record(false);
        Assert.Equal(PlatformServiceStatus.Unknown, target.Read(true).Status);
        target.Record(true);
        Assert.Equal(PlatformServiceStatus.Available, target.Read(true).Status);
        clock.Now = clock.Now.AddSeconds(1);
        target.Record(false);
        Assert.Equal(PlatformServiceStatus.Degraded, target.Read(true).Status);
        target.Record(false);
        Assert.Equal(PlatformServiceStatus.Unavailable, target.Read(true).Status);
        Assert.Equal(PlatformServiceStatus.Available, peer.Read(true).Status);
        clock.Now = clock.Now.AddSeconds(180);
        Assert.Equal(PlatformServiceStatus.Unavailable, target.Read(true).Status);
        clock.Now = clock.Now.AddTicks(1);
        Assert.Equal(PlatformServiceStatus.Stale, target.Read(true).Status);
        Assert.Equal(PlatformServiceStatus.Disabled, target.Read(false).Status);
        Assert.Null(target.Read(false).LastCheckedAtUtc);
        target.Record(true);
        var recovered = target.Read(true);
        Assert.Equal(PlatformServiceStatus.Available, recovered.Status);
        Assert.Equal(0, recovered.ConsecutiveFailures);
        Assert.Equal(clock.Now, recovered.LastSuccessfulAtUtc);
        Assert.Equal(60, recovered.RefreshAfterSeconds);
        Assert.Equal(PlatformServiceStatus.Stale, peer.Read(true).Status);
    }

    [Fact]
    public async Task ConcurrentReadersNeverLoseObservationsOrCauseProbes()
    {
        var stream = new UpstreamHealth(new Clock()).Knowledge;
        stream.Record(true);
        await Task.WhenAll(Enumerable.Range(0, 64).Select(_ => Task.Run(() =>
        {
            stream.Record(false);
            var view = stream.Read(true);
            Assert.Equal(view.ConsecutiveFailures == 1 ? PlatformServiceStatus.Degraded : PlatformServiceStatus.Unavailable, view.Status);
        })));
        Assert.Equal(64, stream.Read(true).ConsecutiveFailures);
    }
}

public sealed partial class AiServiceClientTests
{
    [Fact]
    public async Task OperationHealthUsesOnlyValidatedAiExchangesAndExcludesCallerCancellation()
    {
        var signals = new UpstreamHealth(TimeProvider.System);
        var calls = 0;
        var handler = new StubHandler((_, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(JsonResponse(++calls == 1 ? HttpStatusCode.OK : HttpStatusCode.BadGateway, ValidResponse()));
        });
        var options = new AiServiceOptions { Enabled = true, BaseUrl = "http://ai.test" };
        using var http = new HttpClient(handler);
        var client = new AiServiceClient(http, new StubCredentialProvider(), options,
            new AiServiceCircuitBreaker(options, TimeProvider.System, signals));
        await client.ChatAsync(Request(), default);
        Assert.Equal(PlatformServiceStatus.Available, signals.Ai.Read(true).Status);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ChatAsync(Request(), new CancellationToken(true)));
        Assert.Equal(0, signals.Ai.Read(true).ConsecutiveFailures);
        await Assert.ThrowsAsync<AiServiceException>(() => client.ChatAsync(Request(), default));
        Assert.Equal(PlatformServiceStatus.Degraded, signals.Ai.Read(true).Status);
        Assert.Equal(2, calls);
        Assert.Null(signals.Knowledge.Read(true).LastCheckedAtUtc);
    }
}
