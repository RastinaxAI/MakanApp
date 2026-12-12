using MakanApp.Application.Knowledge;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Knowledge;

public sealed partial class EfEducationalSourceStore
{
    private sealed record PrivateOwner(PrivateLearningKind Kind, Guid Organization, Guid Membership, Guid? Learner)
    {
        public bool Matches(EducationalSource source) => source.PrivateKind == Kind && source.PrivateOrganizationId == Organization &&
            source.PrivateMembershipId == Membership && source.PrivateLearnerId == Learner;
    }

    private async Task<PrivateOwner?> PrivateOwnerAsync(SourceActor actor, CancellationToken ct)
    {
        var context = actor.Organization;
        if (context?.OrganizationId is not Guid org || context.MembershipId is not Guid member ||
            context.ActiveRole is not (OrganizationRole.Teacher or OrganizationRole.Student)) return null;

        var active = await (from m in db.Memberships join r in db.RoleAssignments on m.Id equals r.MembershipId
                            join o in db.Organizations on m.OrganizationId equals o.Id
                            where m.Id == member && m.UserId == actor.UserId && m.OrganizationId == org && o.Status == OrganizationStatus.Active &&
                                m.Status == MembershipStatus.Active && m.EndedAtUtc == null && r.Role == context.ActiveRole &&
                                r.Status == RoleAssignmentStatus.Active && r.EndedAtUtc == null
                            select m.Id).AnyAsync(ct);
        if (!active) return null;
        if (context.ActiveRole == OrganizationRole.Teacher) return new(PrivateLearningKind.TeacherPrivate, org, member, null);
        var learner = await (from p in db.OrganizationPersons join u in db.Users on p.PersonId equals u.PersonId
                             where u.Id == actor.UserId && p.OrganizationId == org && p.Status == OrganizationPersonStatus.Active && p.EndedAtUtc == null
                             select (Guid?)p.Id).SingleOrDefaultAsync(ct);
        return learner.HasValue ? new(PrivateLearningKind.StudentPersonal, org, member, learner) : null;
    }
}
