using MakanApp.Application.Identity;
using MakanApp.Domain.Identity;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Identity;

public sealed class EfSessionActivityRecorder(MakanDbContext db, TimeProvider clock) : ISessionActivityRecorder
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    public Task RecordAsync(SessionIdentity session, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = now - Interval;
        // بررسی سریع برای درخواست‌های متوالی، سپس قفل کلید و تکرار شرط برای درخواست‌های هم‌زمان.
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            IF NOT EXISTS (SELECT 1 FROM [identity].[SessionActivities]
                           WHERE SessionId={session.SessionId} AND LastActivityAtUtc>{cutoff})
            BEGIN
                MERGE [identity].[SessionActivities] WITH (HOLDLOCK) AS target
                USING (SELECT s.Id FROM [identity].[UserSessions] s
                       JOIN [identity].[Users] u ON s.UserId=u.Id
                       WHERE s.Id={session.SessionId} AND s.UserId={session.UserId}
                         AND u.AccountStatus={(int)UserAccountStatus.Active}
                         AND s.RevokedAtUtc IS NULL AND s.ExpiresAtUtc>{now} AND s.AbsoluteExpiresAtUtc>{now}) AS valid
                ON target.SessionId=valid.Id
                WHEN MATCHED AND target.LastActivityAtUtc<={cutoff}
                    THEN UPDATE SET LastActivityAtUtc={now}
                WHEN NOT MATCHED BY TARGET THEN INSERT (SessionId,LastActivityAtUtc) VALUES (valid.Id,{now});
            END
            """, ct);
    }
}
