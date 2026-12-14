using MakanApp.Application.Organization;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using School = MakanApp.Domain.Organization.Organization;

namespace MakanApp.Infrastructure.Organization;

internal static class SchoolManagerAccess
{
    internal static IQueryable<School> ManagedSchool(MakanDbContext db, AccessContext actor, DateTime now) =>
        db.Organizations.Where(o => o.Id == actor.OrganizationId && o.Status == OrganizationStatus.Active &&
            actor.WorkspaceType == WorkspaceType.Organization && actor.ActiveRole == OrganizationRole.Manager &&
            db.Memberships.Any(m => m.Id == actor.MembershipId && m.UserId == actor.UserId && m.OrganizationId == o.Id &&
                m.Status == MembershipStatus.Active && m.EndedAtUtc == null &&
                db.RoleAssignments.Any(r => r.MembershipId == m.Id && r.Role == OrganizationRole.Manager &&
                    r.Status == RoleAssignmentStatus.Active && r.EndedAtUtc == null) &&
                db.Users.Any(u => u.Id == m.UserId && u.AccountStatus == UserAccountStatus.Active) &&
                db.UserSessions.Any(s => s.Id == actor.SessionId && s.UserId == m.UserId && s.RevokedAtUtc == null &&
                    s.ExpiresAtUtc > now && s.AbsoluteExpiresAtUtc > now &&
                    s.SelectedMembershipId == m.Id && s.SelectedRole == "Manager")));

    internal static async Task<School> LockAsync(MakanDbContext db, AccessContext actor, DateTime now, CancellationToken ct)
    {
        var organization = await db.Organizations.FromSqlInterpolated(
            $"SELECT * FROM [organization].[Organizations] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={actor.OrganizationId}")
            .SingleOrDefaultAsync(ct);
        if (organization is null || !await ManagedSchool(db, actor, now).AnyAsync(ct))
            throw ManagerRequired();
        return organization;
    }

    internal static OrganizationException ManagerRequired() =>
        new(OrganizationErrorCodes.WorkspaceNotAllowed, "مجوز جاری مدیر همان سازمان لازم است.");
}
