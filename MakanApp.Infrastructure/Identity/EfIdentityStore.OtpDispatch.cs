using System.Data;
using MakanApp.Application.Identity;
using MakanApp.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Identity;

public sealed partial class EfIdentityStore
{
    public async Task ReserveOtpDispatchAsync(OtpDispatchReservation reservation, string phoneNumber, OtpOptions options, CancellationToken ct)
    {
        var now = reservation.ReservedAtUtc;
        await dbContext.OtpDispatchReservations.Where(r => r.ExpiresAtUtc < now)
            .OrderBy(r => r.ExpiresAtUtc).Take(64).ExecuteDeleteAsync(ct);

        await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await LockDispatchAsync(reservation.RecipientKey, ct);
        var since = now - options.RateLimitWindow;
        var cooldown = now - options.ResendDelay;
        var issued = dbContext.OtpChallenges.Where(c => c.NormalizedPhoneNumber == phoneNumber);
        var pending = dbContext.OtpDispatchReservations.Where(r => r.RecipientKey == reservation.RecipientKey && r.ExpiresAtUtc >= now);
        if (await issued.AnyAsync(c => c.CreatedAtUtc > cooldown, ct) ||
            await pending.AnyAsync(r => r.ReservedAtUtc > cooldown, ct) ||
            await issued.CountAsync(c => c.CreatedAtUtc >= since, ct) + await pending.CountAsync(ct) >= options.MaxRequestsPerWindow)
            throw RateLimited();

        dbContext.OtpDispatchReservations.Add(reservation);
        await dbContext.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        dbContext.Entry(reservation).State = EntityState.Detached;
    }

    public async Task CompleteOtpDispatchAsync(OtpDispatchReservation reservation, OtpChallenge challenge, CancellationToken ct)
    {
        await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await LockDispatchAsync(reservation.RecipientKey, ct);
        if (challenge.CreatedAtUtc > reservation.ExpiresAtUtc ||
            !await dbContext.OtpDispatchReservations.AnyAsync(r => r.Id == reservation.Id, ct) ||
            await dbContext.OtpDispatchReservations.AnyAsync(r => r.RecipientKey == reservation.RecipientKey &&
                r.ReservedAtUtc > reservation.ReservedAtUtc, ct))
            throw RateLimited();

        var latest = await dbContext.OtpChallenges.FromSqlInterpolated(
            $"SELECT * FROM [identity].[OtpChallenges] WITH (UPDLOCK) WHERE [NormalizedPhoneNumber]={challenge.NormalizedPhoneNumber}")
            .OrderByDescending(c => c.CreatedAtUtc).ThenByDescending(c => c.Id).FirstOrDefaultAsync(ct);
        if (latest?.CreatedAtUtc > reservation.ReservedAtUtc) throw RateLimited();
        latest?.Supersede(challenge.CreatedAtUtc);
        dbContext.OtpChallenges.Add(challenge);
        await dbContext.OtpDispatchReservations.Where(r => r.Id == reservation.Id).ExecuteDeleteAsync(ct);
        await dbContext.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public Task ReleaseRejectedOtpDispatchAsync(OtpDispatchReservation reservation, CancellationToken ct) =>
        dbContext.OtpDispatchReservations.Where(r => r.Id == reservation.Id).ExecuteDeleteAsync(ct);

    private Task LockDispatchAsync(string recipientKey, CancellationToken ct) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource={"otp-dispatch:" + recipientKey}, @LockMode='Exclusive',
                @LockOwner='Transaction', @LockTimeout=10000;
            IF @result < 0 THROW 51000, 'OTP dispatch lock unavailable.', 1;
            """, ct);

    private static IdentityException RateLimited() =>
        new(IdentityErrorCodes.OtpRateLimited, "درخواست ارسال کد باید در بازهٔ مجاز انجام شود.");
}
