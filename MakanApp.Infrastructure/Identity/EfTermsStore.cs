using System.Data;
using MakanApp.Application.Identity;
using MakanApp.Application.Platform;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Platform;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Identity;

public sealed class EfTermsStore(MakanDbContext db, IPlatformIamStore iam, TimeProvider clock) : ITermsStore
{
    private DbSet<TermsRelease> Releases => db.Set<TermsRelease>();

    public async Task<TermsStatus> CurrentAsync(Guid user, Guid? accept, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (accept.HasValue)
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT Id FROM [identity].[Users] WITH (UPDLOCK,HOLDLOCK) WHERE Id={user}", ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var current = await Releases.AsNoTracking().Where(x => x.PublishedAtUtc <= now && x.EffectiveAtUtc <= now)
            .OrderByDescending(x => x.EffectiveAtUtc).FirstOrDefaultAsync(ct);
        if (accept.HasValue && current?.Id != accept) throw Conflict();
        var accepted = current is null ? null : await db.Set<TermsAcceptance>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == user && x.ReleaseId == current.Id, ct);
        if (accept.HasValue && accepted is null)
        {
            accepted = TermsAcceptance.Accept(user, current!, now);
            db.Add(accepted);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return new(current is null ? null : Document(current), Utc(accepted?.AcceptedAtUtc));
    }

    public async Task<IReadOnlyList<TermsDocument>> ListAsync(SessionIdentity actor, int page, CancellationToken ct)
    {
        await Owner(actor.UserId, ct);
        var rows = await Releases.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 10).Take(10).ToArrayAsync(ct);
        return rows.Select(Document).ToArray();
    }

    public async Task<TermsDocument> ManageAsync(SessionIdentity actor, TermsRelease? draft, Guid? publish,
        string correlation, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var owner = await Owner(actor.UserId, ct);
        // ایجاد و انتشار کم‌تکرارند. این قفل رقابت دو نویسنده روی نسخه یا زمان اثر یکسان را مرتب می‌کند.
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource='identity:terms', @LockMode='Exclusive',
                @LockOwner='Transaction', @LockTimeout=10000;
            IF @result < 0 THROW 51000, 'Terms lock unavailable.', 1;
            """, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        TermsRelease item;
        if (draft is not null)
        {
            // نسخهٔ تکراری هر سند باید متن یکسان داشته باشد، حتی اگر سند دیگر تغییر کند.
            if (await Releases.AnyAsync(x => x.TermsVersion == draft.TermsVersion &&
                x.PrivacyVersion == draft.PrivacyVersion, ct)) throw Conflict();
            var terms = await Releases.Where(x => x.TermsVersion == draft.TermsVersion)
                .Select(x => x.TermsText).FirstOrDefaultAsync(ct);
            var privacy = await Releases.Where(x => x.PrivacyVersion == draft.PrivacyVersion)
                .Select(x => x.PrivacyText).FirstOrDefaultAsync(ct);
            if (terms != null && terms != draft.TermsText || privacy != null && privacy != draft.PrivacyText)
                throw Conflict();
            item = draft;
            db.Add(item);
        }
        else
        {
            item = await Releases.SingleOrDefaultAsync(x => x.Id == publish, ct) ?? throw Conflict();
            if (item.PublishedAtUtc.HasValue) return Document(item);
            if (await Releases.AnyAsync(x => x.PublishedAtUtc != null && x.EffectiveAtUtc == item.EffectiveAtUtc, ct))
                throw Conflict();
            item.Publish(now);
        }
        db.AdminAuditLogs.Add(AdminAuditLog.Create(actor.UserId, owner.PersonId, actor.SessionId,
            draft is null ? "terms.publish" : "terms.create", nameof(TermsRelease), item.Id.ToString("D"), null,
            draft is null ? "انتشار نسخه شرایط و حریم خصوصی" : "ایجاد پیش‌نویس شرایط و حریم خصوصی",
            now, correlation, AdminAuditResult.Succeeded, null, null));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Document(item);
    }

    private async Task<PlatformAuthorizationSnapshot> Owner(Guid user, CancellationToken ct)
    {
        var owner = await iam.GetAuthorizationSnapshotAsync(user, ct);
        return owner is not null && owner.Roles.Contains(PlatformRoleKeys.PlatformOwner) &&
            owner.Permissions.Contains(PlatformPermissionKeys.Access) ? owner
            : throw new PlatformException(PlatformErrorCodes.AccessDenied, "فقط مالک فعال پلتفرم مجاز است.");
    }

    private static DateTime? Utc(DateTime? t) => t.HasValue ? DateTime.SpecifyKind(t.Value, DateTimeKind.Utc) : null;
    private static TermsDocument Document(TermsRelease item) => new(item.Id, item.TermsVersion, item.PrivacyVersion,
        item.TermsText, item.PrivacyText, DateTime.SpecifyKind(item.EffectiveAtUtc, DateTimeKind.Utc), Utc(item.PublishedAtUtc));
    private static IdentityException Conflict() => new(IdentityErrorCodes.TermsConflict, "نسخهٔ شرایط قابل ثبت نیست. وضعیت جاری را بخوانید.");
}
