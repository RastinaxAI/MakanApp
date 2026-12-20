using MakanApp.Application.Platform;

namespace MakanApp.Infrastructure.Ai;

// فقط سیگنال‌های تبادل واقعی کلاینت‌ها پذیرفته می‌شوند. خواندن این وضعیت هیچ ترافیکی ایجاد نمی‌کند.
public sealed class UpstreamHealth(TimeProvider clock)
{
    public Observations Ai { get; } = new(clock);
    public Observations Knowledge { get; } = new(clock);

    public sealed class Observations(TimeProvider clock)
    {
        private const int RefreshSeconds = 60;
        private static readonly TimeSpan Freshness = TimeSpan.FromSeconds(180);
        private readonly object _sync = new();
        private DateTimeOffset? _last, _success, _failure;
        private int _failures;

        public void Record(bool success)
        {
            lock (_sync)
            {
                var now = clock.GetUtcNow();
                if (now < _last) return;
                _last = now;
                if (success)
                {
                    _success = now;
                    _failures = 0;
                }
                else
                {
                    _failure = now;
                    if (_failures < int.MaxValue) _failures++;
                }
            }
        }

        public PlatformServiceHealth Read(bool enabled)
        {
            if (!enabled) return new(false, PlatformServiceStatus.Disabled, null, null, null, 0, RefreshSeconds);
            lock (_sync)
            {
                var age = clock.GetUtcNow() - _last;
                var status = age is null || age < TimeSpan.Zero ? PlatformServiceStatus.Unknown :
                    age > Freshness ? PlatformServiceStatus.Stale :
                    _failures >= 2 ? PlatformServiceStatus.Unavailable :
                    _success is null ? PlatformServiceStatus.Unknown :
                    _failures == 1 ? PlatformServiceStatus.Degraded : PlatformServiceStatus.Available;
                return new(true, status, _last, _success, _failure, _failures, RefreshSeconds);
            }
        }
    }
}
