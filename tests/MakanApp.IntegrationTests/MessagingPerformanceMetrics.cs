using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MakanApp.IntegrationTests;

// شمارش واقعی SQL فقط برای درخواست دارای شناسهٔ تصادفیِ ثبت‌شدهٔ همین آزمون است؛ متن/پارامتر SQL ثبت نمی‌شود.
public sealed class MessagingPerformanceMetrics(IHttpContextAccessor context) : DbCommandInterceptor
{
    public const string HeaderName = "X-Makan-Performance-Id";
    private readonly ConcurrentDictionary<Guid, Sample> _samples = new();
    public Sample Begin(string operation, int inputCount = 1)
    {
        var sample = new Sample(operation, inputCount, id => _samples.TryRemove(id, out _));
        _samples[sample.Id] = sample; return sample;
    }
    private void Count()
    {
        if (Guid.TryParse(context.HttpContext?.Request.Headers[HeaderName].ToString(), out var id) && _samples.TryGetValue(id, out var sample))
            Interlocked.Increment(ref sample.QueryCount);
    }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    { Count(); return ValueTask.FromResult(result); }
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    { Count(); return ValueTask.FromResult(result); }
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<object> result, CancellationToken ct = default)
    { Count(); return ValueTask.FromResult(result); }
    public sealed class Sample(string operation, int inputCount, Action<Guid> completed) : IDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();
        private readonly long _started = Stopwatch.GetTimestamp();
        private readonly long _allocatedBefore = GC.GetTotalAllocatedBytes(false);
        public int QueryCount;
        private object? _result;
        public object Finish(int status)
        {
            completed(Id);
            return _result ??= new { operation, inputCount, status, elapsedMs = Math.Round(Stopwatch.GetElapsedTime(_started).TotalMilliseconds, 3), sqlCommands = QueryCount,
                processAllocatedBytesDuringSample = Math.Max(0, GC.GetTotalAllocatedBytes(false) - _allocatedBefore), managedHeapBytesObserved = GC.GetGCMemoryInfo().HeapSizeBytes };
        }
        public void Dispose() => completed(Id);
    }
}
