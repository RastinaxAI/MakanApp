using System.Security.Cryptography;
using System.Text.Json;
using MakanApp.Application.Messaging;
using MakanApp.Application.Organization;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Messaging;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Platform;
using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Organization;

public sealed class EfSchoolPeopleImportStore(MakanDbContext db, IOrganizationPersonStore people, TimeProvider clock) : ISchoolPeopleImportStore
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);
    private sealed record PlannedRow(SchoolImportRowResult Result, SchoolImportRow Row, Guid? DestinationUserId = null, string? PersonHash = null);

    public async Task<SchoolPeopleImportResult> PreviewAsync(AccessContext actor, SchoolImportFile file, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (!await SchoolManagerAccess.ManagedSchool(db, actor, now).AnyAsync(ct))
            throw SchoolManagerAccess.ManagerRequired();
        var (capacity, plan) = await PlanAsync(actor, file, now, ct);
        if (!await SchoolManagerAccess.ManagedSchool(db, actor, clock.GetUtcNow().UtcDateTime).AnyAsync(ct))
            throw SchoolManagerAccess.ManagerRequired();
        return new(actor.OrganizationId!.Value, null, false, capacity, plan.Select(p => p.Result).ToArray());
    }

    public async Task<SchoolPeopleImportResult> ExecuteAsync(AccessContext actor, SchoolImportFile file, Guid operationId, CancellationToken ct)
    {
        await using var tx = await people.BeginAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var school = await SchoolManagerAccess.LockAsync(db, actor, now, ct);
        var previous = await db.SchoolPeopleImportReceipts.AsNoTracking().SingleOrDefaultAsync(r =>
            r.OrganizationId == school.Id && r.ActorUserId == actor.UserId && r.ClientOperationId == operationId, ct);
        if (previous is not null)
        {
            if (previous.RequestHash != file.RequestHash) throw OperationConflict();
            var replay = JsonSerializer.Deserialize<SchoolPeopleImportResult>(previous.ResultJson) ??
                throw new InvalidOperationException("رسید ورود گروهی قابل خواندن نیست.");
            await tx.CommitAsync(ct);
            return replay with { Replayed = true };
        }

        var (capacity, plan) = await PlanAsync(actor, file, now, ct);
        await RetireExpiredInvitationSlotsAsync(school.Id, plan, now, ct);
        var rows = new List<SchoolImportRowResult>(plan.Count);
        foreach (var item in plan)
        {
            if (item.Result.Status == SchoolImportRowStatus.ReadyForPerson)
            {
                var person = Person.Create(item.Row.FirstName, item.Row.LastName, null, now);
                var record = OrganizationPerson.CreateOnboarded(school.Id, person.Id, item.Row.ClientRowId!.Value,
                    item.PersonHash!, now, item.Row.Role);
                people.Add(person, record);
                rows.Add(item.Result with { Status = SchoolImportRowStatus.PersonCreated, OrganizationPersonId = record.Id });
            }
            else if (item.Result.Status == SchoolImportRowStatus.ReadyForInvitation)
            {
                var invitation = Invitation.Create(school.Id, item.DestinationUserId!.Value, actor.UserId, item.Row.Role!.Value,
                    now, now + InvitationLifetime);
                people.Add(invitation);
                rows.Add(item.Result with { Status = SchoolImportRowStatus.InvitationCreated, InvitationId = invitation.Id });
            }
            else rows.Add(item.Result);
        }

        var result = new SchoolPeopleImportResult(school.Id, operationId, false, capacity, rows);
        db.SchoolPeopleImportReceipts.Add(SchoolPeopleImportReceipt.Record(school.Id, actor.UserId, operationId, file.RequestHash,
            JsonSerializer.Serialize(result), now));
        await people.AuditAsync(actor, "organization.people.import", "SchoolPeopleImport", operationId,
            "اجرای ورود گروهی افراد", now, null,
            JsonSerializer.Serialize(new { rows = rows.Count, createdPeople = rows.Count(r => r.Status == SchoolImportRowStatus.PersonCreated),
                createdInvitations = rows.Count(r => r.Status == SchoolImportRowStatus.InvitationCreated) }), ct);
        await people.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return result;
    }

    private async Task<(SchoolImportCapacity Capacity, List<PlannedRow> Rows)> PlanAsync(AccessContext actor, SchoolImportFile file,
        DateTime now, CancellationToken ct)
    {
        var org = actor.OrganizationId!.Value;
        var valid = file.Rows.Where(r => r.Error is null).ToArray();
        var rowKeys = valid.Select(r => r.ClientRowId!.Value).ToArray();
        var known = await db.OrganizationPersons.AsNoTracking().Where(p => p.OrganizationId == org &&
            p.CreationOperationId != null && rowKeys.Contains(p.CreationOperationId.Value))
            .ToDictionaryAsync(p => p.CreationOperationId!.Value, ct);
        var phones = valid.Select(r => r.Phone).OfType<string>().Distinct().ToArray();
        var targets = await FindInvitationTargetsAsync(actor.UserId, phones, now, ct);
        var targetIds = targets.Values.Distinct().ToArray();
        var current = ActiveRoles(org);
        var roles = await current.Where(m => targetIds.Contains(m.UserId)).ToArrayAsync(ct);
        var pendingQuery = PendingInvitations(org, now);
        var pending = await pendingQuery.Where(i => targetIds.Contains(i.DestinationUserId))
            .Select(i => new { i.Id, i.DestinationUserId, i.Role }).ToArrayAsync(ct);
        var capacity = await ReadCapacityAsync(org, now, ct);
        var studentUse = capacity.StudentsUsed;
        var teacherUse = capacity.TeachersUsed;
        var plan = new List<PlannedRow>(file.Rows.Count);
        foreach (var row in file.Rows)
        {
            var result = new SchoolImportRowResult(row.RowNumber, row.ClientRowId, row.Role, SchoolImportRowStatus.Rejected, row.Error);
            if (row.Error is not null)
            {
                plan.Add(new(result, row));
                continue;
            }

            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
                new { row.FirstName, row.LastName, row.Phone, row.Role })));
            if (known.TryGetValue(row.ClientRowId!.Value, out var person))
            {
                plan.Add(person.IsActive && person.CreationRequestHash == hash
                    ? new(result with { Status = SchoolImportRowStatus.AlreadyRegistered, OrganizationPersonId = person.Id }, row)
                    : new(result with { Code = SchoolImportErrorCodes.OperationConflict }, row));
                continue;
            }

            Guid? target = row.Phone is not null && targets.TryGetValue(row.Phone, out var account) ? account : null;
            if (target.HasValue && roles.Any(r => r.UserId == target && r.Role == row.Role))
            {
                plan.Add(new(result with { Status = SchoolImportRowStatus.AlreadyRegistered }, row));
                continue;
            }
            var invitation = target.HasValue ? pending.FirstOrDefault(i => i.DestinationUserId == target && i.Role == row.Role) : null;
            if (invitation is not null)
            {
                plan.Add(new(result with { Status = SchoolImportRowStatus.InvitationPending, InvitationId = invitation.Id }, row));
                continue;
            }

            var learner = row.Role == OrganizationRole.Student;
            var limit = learner ? capacity.StudentLimit : capacity.TeacherLimit;
            if (limit.HasValue && (learner ? studentUse : teacherUse) >= limit.Value)
            {
                plan.Add(new(result with { Code = SchoolImportErrorCodes.CapacityReached }, row));
                continue;
            }
            if (learner) studentUse++;
            else teacherUse++;

            var status = target.HasValue ? SchoolImportRowStatus.ReadyForInvitation : SchoolImportRowStatus.ReadyForPerson;
            plan.Add(new(result with { Status = status }, row, target, hash));
        }
        return (capacity, plan);
    }

    private sealed class RoleSeat
    {
        public Guid UserId { get; init; }
        public OrganizationRole Role { get; init; }
    }

    private IQueryable<RoleSeat> ActiveRoles(Guid org) =>
        from member in db.Memberships.AsNoTracking()
        join assignment in db.RoleAssignments on member.Id equals assignment.MembershipId
        where member.OrganizationId == org && member.Status == MembershipStatus.Active && member.EndedAtUtc == null &&
            assignment.Status == RoleAssignmentStatus.Active && assignment.EndedAtUtc == null &&
            (assignment.Role == OrganizationRole.Student || assignment.Role == OrganizationRole.Teacher)
        select new RoleSeat { UserId = member.UserId, Role = assignment.Role };

    private IQueryable<Invitation> PendingInvitations(Guid org, DateTime now) =>
        db.Invitations.AsNoTracking().Where(i => i.OrganizationId == org && i.Status == InvitationStatus.Pending &&
            i.ExpiresAtUtc > now && (i.Role == OrganizationRole.Student || i.Role == OrganizationRole.Teacher));

    private async Task<SchoolImportCapacity> ReadCapacityAsync(Guid org, DateTime now, CancellationToken ct)
    {
        var approved = await (from provision in db.PlatformProvisioningRequests.AsNoTracking()
            join request in db.SchoolApplications.AsNoTracking() on provision.SchoolApplicationId equals (Guid?)request.Id
            where provision.OrganizationId == org && provision.Status == PlatformProvisioningStatus.Completed &&
                request.Status == SchoolApplicationStatus.Approved
            select new { request.StudentCapacity, request.TeacherCapacity }).SingleOrDefaultAsync(ct);

        // پذیرش دعوت همان صندلی رزروشده را به نقش فعال تبدیل می‌کند. یک حساب و نقش دوبار شمرده نمی‌شوند.
        var active = ActiveRoles(org).Select(r => new { r.UserId, r.Role });
        var pending = PendingInvitations(org, now).Select(i => new { UserId = i.DestinationUserId, i.Role });
        var counts = await active.Union(pending).GroupBy(r => r.Role)
            .Select(g => new { Role = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Role, g => g.Count, ct);
        var offline = db.OrganizationPersons.AsNoTracking().Where(p => p.OrganizationId == org && p.Status == OrganizationPersonStatus.Active &&
            p.EndedAtUtc == null && !db.Users.Any(u => u.PersonId == p.PersonId));
        var learners = await offline.CountAsync(p => p.ImportedRoleIntent == OrganizationRole.Student ||
            db.Enrollments.Any(e => e.OrganizationId == org && e.LearnerOrganizationPersonId == p.Id &&
                e.Status == EnrollmentStatus.Active && e.EndedAtUtc == null), ct);
        var teachers = await offline.CountAsync(p => p.ImportedRoleIntent == OrganizationRole.Teacher, ct);
        return new(approved?.StudentCapacity, approved?.TeacherCapacity, counts.GetValueOrDefault(OrganizationRole.Student) + learners,
            counts.GetValueOrDefault(OrganizationRole.Teacher) + teachers);
    }

    private async Task<Dictionary<string, Guid>> FindInvitationTargetsAsync(Guid actor, string[] phones, DateTime now, CancellationToken ct)
    {
        var matches = await (
            from credential in db.UserCredentials.AsNoTracking()
            join user in MessengerRelationshipQuery.DiscoverableAccounts(db, actor, now) on credential.UserId equals user.Id
            join setting in db.MessagingPrivacySettings.AsNoTracking() on user.Id equals setting.UserId into privacy
            from settings in privacy.DefaultIfEmpty()
            where credential.Kind == CredentialKind.MobilePhone && phones.Contains(credential.NormalizedIdentifier) &&
                user.Id != actor && user.PersonId != null && user.ProfileCompletedAtUtc != null && user.Username != null &&
                !db.UserBlocks.Any(b => b.Status == UserBlockStatus.Active && b.EndedAtUtc == null &&
                    (b.BlockerUserId == actor && b.BlockedUserId == user.Id || b.BlockerUserId == user.Id && b.BlockedUserId == actor))
            select new
            {
                credential.NormalizedIdentifier, user.Id,
                Audience = settings == null ? MessagingPrivacySettings.DefaultPhoneNumberDiscoveryAudience : settings.PhoneNumberDiscoveryAudience,
                HasSavedActor = db.UserContacts.Any(c => c.OwnerUserId == user.Id && c.ContactUserId == actor)
            }).ToArrayAsync(ct);
        return matches.Where(m => MessagingPrivacyPolicy.Allows(m.Audience, m.HasSavedActor))
            .ToDictionary(m => m.NormalizedIdentifier, m => m.Id, StringComparer.Ordinal);
    }

    private async Task RetireExpiredInvitationSlotsAsync(Guid org, List<PlannedRow> rows, DateTime now, CancellationToken ct)
    {
        var planned = rows.Where(r => r.Result.Status == SchoolImportRowStatus.ReadyForInvitation)
            .Select(r => (UserId: r.DestinationUserId!.Value, Role: r.Row.Role!.Value)).ToHashSet();
        if (planned.Count == 0) return;
        var targets = planned.Select(r => r.UserId).Distinct().ToArray();
        var expired = await db.Invitations.Where(i => i.OrganizationId == org && i.Status == InvitationStatus.Pending &&
            i.ExpiresAtUtc <= now && targets.Contains(i.DestinationUserId)).ToArrayAsync(ct);
        foreach (var invitation in expired.Where(i => planned.Contains((i.DestinationUserId, i.Role))))
            invitation.Decline(now);

        // اسلات یکتای دعوت در همین تراکنش و پیش از درج ردیف جایگزین آزاد می‌شود.
        if (db.ChangeTracker.HasChanges()) await people.SaveAsync(ct);
    }

    private static OrganizationException OperationConflict() =>
        new(SchoolImportErrorCodes.OperationConflict, "شناسهٔ عملیات قبلاً برای فایل دیگری استفاده شده است.");
}
