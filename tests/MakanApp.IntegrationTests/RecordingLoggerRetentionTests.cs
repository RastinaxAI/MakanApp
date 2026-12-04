using System.Collections;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed class RecordingLoggerRetentionTests
{
    [Fact]
    public void CapturedScopeKeepsItsLogValuesWithoutRetainingTheDisposedRequestOwner()
    {
        var control = new SensitiveLogTestControl();
        using var provider = new RecordingTestLoggerProvider(control);
        var owner = RecordAndReleaseRequestScope(provider.CreateLogger("Synthetic.ScopeRetention"));
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        var entry = Assert.Single(control.Entries());
        var values = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(Assert.Single(entry.Scopes));
        Assert.Contains(values, item => item.Key == "CorrelationId" && Equals(item.Value, "synthetic-retention-correlation"));
        Assert.Contains("synthetic message remains visible", Assert.Single(control.Snapshot()));
        Assert.False(owner.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RecordAndReleaseRequestScope(ILogger logger)
    {
        var owner = new object();
        using (logger.BeginScope(new RequestLikeScope(owner))) logger.LogInformation("synthetic message remains visible");
        return new WeakReference(owner);
    }

    // مانند scope داخلی Hosting، مالک خصوصی در مقادیر قابل ثبت لاگ نقشی ندارد.
    private sealed class RequestLikeScope(object owner) : IEnumerable<KeyValuePair<string, object?>>
    {
        private readonly object _requestOwner = owner;
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
        {
            GC.KeepAlive(_requestOwner);
            yield return new("CorrelationId", "synthetic-retention-correlation");
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
