using System.Collections.Immutable;
using System.Data;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Guardian;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfScopedLearningSourceStore(MakanDbContext db, AssistantContextResolver contexts,
    IAiScopeStore scopes, TimeProvider clock) : IScopedLearningSourceStore
{
    public async Task<ScopedSourceRead> ReadAsync(Guid user, Guid session, ScopedLearningSourceKind kind,
        ImmutableArray<KnowledgeSourceVersion> selection, CancellationToken ct)
    {
        // تمام خواندن‌ها روی همان DbContext انجام می‌شوند. در این تراکنش هیچ تماس شبکه‌ای انجام نمی‌شود.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var selected = await contexts.ReadAsync(user, session, ct);
        if (selected?.Role is not OrganizationRole role || selected.OrganizationId is not Guid org ||
            selected.MembershipId is not Guid member || kind == ScopedLearningSourceKind.ClassShared && selected.ClassId is null ||
            kind == ScopedLearningSourceKind.TeacherPrivate && role != OrganizationRole.Teacher ||
            kind == ScopedLearningSourceKind.StudentPersonal && role != OrganizationRole.Student)
            throw Denied();

        // زمینهٔ خصوصی باید از ابتدا بدون کلاس انتخاب شده باشد؛ این قاعده در بازخوانی نیز اعمال می‌شود.
        if (selected.ClassId.HasValue && kind is ScopedLearningSourceKind.TeacherPrivate or ScopedLearningSourceKind.StudentPersonal)
            throw Denied();

        var now = clock.GetUtcNow().UtcDateTime;
        var active = await (from s in db.UserSessions
                            join u in db.Users on s.UserId equals u.Id
                            join m in db.Memberships on u.Id equals m.UserId
                            join o in db.Organizations on m.OrganizationId equals o.Id
                            join a in db.RoleAssignments on m.Id equals a.MembershipId
                            where s.Id == session && u.Id == user && u.AccountStatus == UserAccountStatus.Active &&
                                s.RevokedAtUtc == null && s.ExpiresAtUtc > now && s.AbsoluteExpiresAtUtc > now &&
                                o.Id == org && o.Status == OrganizationStatus.Active && m.Id == member &&
                                m.Status == MembershipStatus.Active && m.EndedAtUtc == null &&
                                a.Role == role && a.Status == RoleAssignmentStatus.Active && a.EndedAtUtc == null
                            select new { Account = u.RowVersion, Session = s.RowVersion, Organization = o.RowVersion,
                                Membership = m.RowVersion, Role = a.RowVersion, s.ExpiresAtUtc, s.AbsoluteExpiresAtUtc })
            .SingleOrDefaultAsync(ct) ?? throw Denied();
        var student = role == OrganizationRole.Student
            ? await scopes.GetActiveLearnerOrganizationPersonIdAsync(org, user, ct) ?? throw Denied() : (Guid?)null;
        var principal = new ScopedSourcePrincipal(user, session, org, member, role, selected.ClassId, student, selected.SubjectOrganizationPersonId);
        var relations = await RelationVersionsAsync(principal, now, ct);
        var result = await ReadPublicationsAsync(principal, kind, selection, ct);
        var auth = ScopedLearningSourceService.Revision(new { principal, selected.Version, active.Account,
            active.Session, active.Organization, active.Membership, active.Role, relations, kind, selection, result.PublicationGrants });
        var content = ScopedLearningSourceService.Revision(result.Publications);
        var expires = DateTime.SpecifyKind(active.ExpiresAtUtc < active.AbsoluteExpiresAtUtc ? active.ExpiresAtUtc : active.AbsoluteExpiresAtUtc, DateTimeKind.Utc);
        await tx.CommitAsync(ct);
        return new(principal, auth, content, expires, result.Publications);
    }

    private async Task<List<byte[]>> RelationVersionsAsync(ScopedSourcePrincipal actor, DateTime now, CancellationToken ct)
    {
        var versions = new List<byte[]>();
        var learner = actor.StudentId ?? actor.SelectedChildId;
        if (learner.HasValue)
        {
            versions.Add(await db.OrganizationPersons.Where(p => p.Id == learner && p.OrganizationId == actor.OrganizationId &&
                p.Status == OrganizationPersonStatus.Active && p.EndedAtUtc == null).Select(p => p.RowVersion).SingleOrDefaultAsync(ct) ?? throw Denied());
        }
        if (actor.Role == OrganizationRole.Parent)
        {
            versions.Add(await db.GuardianRelations.Where(g => g.OrganizationId == actor.OrganizationId && g.GuardianUserId == actor.UserId &&
                g.LearnerOrganizationPersonId == actor.SelectedChildId && g.Status == GuardianRelationStatus.Active &&
                g.ValidFromUtc <= now && g.EndedAtUtc == null).Select(g => g.RowVersion).SingleOrDefaultAsync(ct) ?? throw Denied());
        }
        if (actor.ClassId is not Guid cls) return versions;
        versions.Add(await db.Classes.Where(c => c.Id == cls && c.OrganizationId == actor.OrganizationId && c.Status == ClassStatus.Active &&
            c.EndedAtUtc == null).Select(c => c.RowVersion).SingleOrDefaultAsync(ct) ?? throw Denied());
        if (actor.Role == OrganizationRole.Teacher)
            versions.Add(await db.TeacherAssignments.Where(t => t.OrganizationId == actor.OrganizationId && t.ClassId == cls &&
                t.TeacherMembershipId == actor.MembershipId && t.Status == TeacherAssignmentStatus.Active && t.EndedAtUtc == null)
                .Select(t => t.RowVersion).SingleOrDefaultAsync(ct) ?? throw Denied());
        if (learner.HasValue)
            versions.Add(await db.Enrollments.Where(e => e.OrganizationId == actor.OrganizationId && e.ClassId == cls &&
                e.LearnerOrganizationPersonId == learner && e.Status == EnrollmentStatus.Active && e.EndedAtUtc == null)
                .Select(e => e.RowVersion).SingleOrDefaultAsync(ct) ?? throw Denied());
        return versions;
    }

    private static AiServiceException Denied() => AiSourceSelection.Error(AiSourceErrorCodes.NotAllowed);
}
