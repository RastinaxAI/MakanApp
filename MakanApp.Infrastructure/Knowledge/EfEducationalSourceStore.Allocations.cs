using System.Data;
using System.Diagnostics;
using MakanApp.Application.Knowledge;
using MakanApp.Application.Organization;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Knowledge;

public sealed partial class EfEducationalSourceStore
{
    public async Task<SourceAllocationPage> ListAllocationsAsync(SourceActor actor, Guid sourceId,
        SourceAllocationQuery query, CancellationToken ct)
    {
        var context = actor.Organization ?? throw Error(SourceErrorCodes.NotFound);
        var source = await AllocationSourceAsync(context.OrganizationId, sourceId, false, ct);
        await RequireAllocationManagerAsync(actor, source, false, ct);
        var org = source.OrganizationId!.Value;
        var rows = db.EducationalSourceAllocations.AsNoTracking().Where(a => a.SourceId == source.Id && a.OrganizationId == org);
        var activeClasses = EducationalSourceAllocationQuery.ActiveClasses(db, org);
        if (context.ActiveRole == OrganizationRole.Teacher)
            rows = rows.Where(a => a.ClassId != null && activeClasses.Any(c => c.Id == a.ClassId &&
                db.TeacherAssignments.Any(t => t.OrganizationId == org && t.ClassId == c.Id &&
                    t.TeacherMembershipId == context.MembershipId && t.Status == TeacherAssignmentStatus.Active && t.EndedAtUtc == null)));
        var total = await rows.CountAsync(ct);
        var items = await rows.OrderByDescending(a => a.AssignedAtUtc).ThenBy(a => a.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        var classIds = items.Select(a => a.ClassId).OfType<Guid>().ToArray();
        var courseIds = items.Select(a => a.CourseId).OfType<Guid>().ToArray();
        var activeClassIds = (await activeClasses.Where(c => classIds.Contains(c.Id)).Select(c => c.Id).ToArrayAsync(ct)).ToHashSet();
        var activeCourseIds = (await db.Courses.Where(c => c.OrganizationId == org && courseIds.Contains(c.Id) &&
            c.Status == CourseStatus.Active).Select(c => c.Id).ToArrayAsync(ct)).ToHashSet();
        var approved = await IsApprovedPublicationAsync(source, ct);
        return new(query.Page, query.PageSize, total, items.Select(a => AllocationResult(a, source,
            a.ClassId is Guid cls ? activeClassIds.Contains(cls) : activeCourseIds.Contains(a.CourseId!.Value), approved, false)).ToArray());
    }

    public async Task<SourceAllocationResult> SetAllocationAsync(SourceActor actor, Guid sourceId, SourceAllocationTarget target,
        Guid targetId, SetSourceAllocationCommand command, CancellationToken ct)
    {
        Reason(command.Reason);
        var expected = command.ExpectedVersion is null ? null : Decode(command.ExpectedVersion);
        var context = actor.Organization ?? throw Error(SourceErrorCodes.NotFound);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var source = await AllocationSourceAsync(context.OrganizationId, sourceId, true, ct);
        await RequireAllocationManagerAsync(actor, source, true, ct);
        await RequireAllocationTargetAsync(context, source, target, targetId, true, ct);
        if (source.PublishedVersion != command.PublishedVersion || !await IsApprovedPublicationAsync(source, ct))
            throw Error(SourceErrorCodes.NotReady);
        if (target == SourceAllocationTarget.Class && source.ClassId == targetId)
            throw Error(SourceErrorCodes.Invalid);

        var allocation = await db.EducationalSourceAllocations.SingleOrDefaultAsync(a => a.OrganizationId == source.OrganizationId &&
            a.SourceId == source.Id && (target == SourceAllocationTarget.Class ? a.ClassId == targetId : a.CourseId == targetId), ct);
        if (allocation is { RevokedAtUtc: null } && allocation.SourceVersion == command.PublishedVersion)
        {
            await tx.CommitAsync(ct);
            return AllocationResult(allocation, source, true, true, true);
        }

        var before = allocation is null ? null : AllocationAuditState(allocation);
        if (allocation is null)
        {
            if (expected is not null) throw Error(SourceErrorCodes.Conflict);
            allocation = EducationalSourceAllocation.Create(source.OrganizationId!.Value, source.Id, target,
                targetId, command.PublishedVersion, actor.UserId, Now);
            db.EducationalSourceAllocations.Add(allocation);
        }
        else
        {
            if (expected is null || !allocation.RowVersion.SequenceEqual(expected))
                throw Error(SourceErrorCodes.Conflict);
            allocation.Assign(command.PublishedVersion, actor.UserId, Now);
        }
        AuditAllocation(actor, allocation, "assign", command.Reason, before);
        await SaveAllocationAsync(ct);
        await tx.CommitAsync(ct);
        return AllocationResult(allocation, source, true, true, false);
    }

    public async Task<SourceAllocationResult> RevokeAllocationAsync(SourceActor actor, Guid sourceId, Guid allocationId,
        SourceMutationCommand command, CancellationToken ct)
    {
        Reason(command.Reason);
        var expected = Decode(command.ExpectedVersion);
        var context = actor.Organization ?? throw Error(SourceErrorCodes.NotFound);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var source = await AllocationSourceAsync(context.OrganizationId, sourceId, true, ct);
        await RequireAllocationManagerAsync(actor, source, false, ct);
        var allocation = await db.EducationalSourceAllocations.SingleOrDefaultAsync(a => a.Id == allocationId &&
            a.OrganizationId == source.OrganizationId && a.SourceId == source.Id, ct) ?? throw Error(SourceErrorCodes.NotFound);
        await RequireAllocationTargetAsync(context, source, TargetType(allocation), TargetId(allocation), false, ct);
        var replay = allocation.RevokedAtUtc.HasValue;
        if (!replay)
        {
            if (!allocation.RowVersion.SequenceEqual(expected)) throw Error(SourceErrorCodes.Conflict);
            var before = AllocationAuditState(allocation);
            allocation.Revoke(actor.UserId, Now);
            AuditAllocation(actor, allocation, "revoke", command.Reason, before);
            await SaveAllocationAsync(ct);
        }
        await tx.CommitAsync(ct);
        return AllocationResult(allocation, source, false, false, replay);
    }

    private async Task<EducationalSource> AllocationSourceAsync(Guid? org, Guid sourceId, bool write, CancellationToken ct)
    {
        if (org is null) throw Error(SourceErrorCodes.NotFound);
        // همهٔ Writeهای تخصیص و تغییر نسخهٔ منبع روی همان ردیف سریال می‌شوند.
        var query = write
            ? db.EducationalSources.FromSqlInterpolated(
                $"SELECT * FROM [knowledge].[EducationalSources] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={sourceId} AND [OrganizationId]={org}")
            : db.EducationalSources.AsNoTracking().Where(s => s.Id == sourceId && s.OrganizationId == org);
        var source = await query.SingleOrDefaultAsync(ct);
        if (source is null || source.Scope is not (EducationalSourceScope.Organization or EducationalSourceScope.Class))
            throw Error(SourceErrorCodes.NotFound);
        return source;
    }

    private async Task RequireAllocationManagerAsync(SourceActor actor, EducationalSource source, bool assign, CancellationToken ct)
    {
        var context = actor.Organization!;
        if (!await IsAllocationSessionCurrentAsync(actor, ct))
            throw Error(SourceErrorCodes.NotFound);
        if (context.ActiveRole == OrganizationRole.Manager && await school.CanManageOrganizationAsync(context, ct))
        {
            if (assign && source.ClassId is Guid cls && !await school.CanManageClassAsync(context, cls, ct))
                throw Error(SourceErrorCodes.NotReady);
            return;
        }
        if (context.ActiveRole != OrganizationRole.Teacher || source.ClassId is not Guid origin ||
            !await school.CanManageClassAsync(context, origin, ct))
            throw Error(SourceErrorCodes.NotFound);
    }

    private async Task RequireAllocationTargetAsync(AccessContext context, EducationalSource source, SourceAllocationTarget target,
        Guid targetId, bool assign, CancellationToken ct)
    {
        var org = source.OrganizationId!.Value;
        if (target == SourceAllocationTarget.Course)
        {
            if (context.ActiveRole != OrganizationRole.Manager) throw Error(SourceErrorCodes.NotFound);
            var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.OrganizationId == org && c.Id == targetId, ct)
                ?? throw Error(SourceErrorCodes.NotFound);
            if (assign && !course.IsActive) throw Error(SourceErrorCodes.NotReady);
            return;
        }

        if (context.ActiveRole == OrganizationRole.Teacher && !await school.CanManageClassAsync(context, targetId, ct))
            throw Error(SourceErrorCodes.NotFound);
        if (!await db.Classes.AnyAsync(c => c.OrganizationId == org && c.Id == targetId, ct))
            throw Error(SourceErrorCodes.NotFound);
        if (assign && !await EducationalSourceAllocationQuery.ActiveClasses(db, org).AnyAsync(c => c.Id == targetId, ct))
            throw Error(SourceErrorCodes.NotReady);
    }

    private Task<bool> IsApprovedPublicationAsync(EducationalSource source, CancellationToken ct) =>
        EducationalSourceAllocationQuery.ApprovedVersions(db, source.OrganizationId!.Value)
            .AnyAsync(v => v.SourceId == source.Id && v.Number == source.PublishedVersion, ct);

    private Task<bool> IsAllocationSessionCurrentAsync(SourceActor actor, CancellationToken ct)
    {
        var context = actor.Organization;
        if (context?.WorkspaceType != WorkspaceType.Organization || context.MembershipId is null || context.ActiveRole is null)
            return Task.FromResult(false);
        var role = context.ActiveRole.Value.ToString();
        var now = Now;
        return db.UserSessions.AnyAsync(s => s.Id == actor.SessionId && s.UserId == actor.UserId &&
            s.RevokedAtUtc == null && s.ExpiresAtUtc > now && s.AbsoluteExpiresAtUtc > now &&
            (!actor.RequiresSelectedWorkspace || s.SelectedMembershipId == context.MembershipId && s.SelectedRole == role), ct);
    }

    private async Task SaveAllocationAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw Error(SourceErrorCodes.Conflict); }
    }

    private static SourceAllocationTarget TargetType(EducationalSourceAllocation row) =>
        row.ClassId.HasValue ? SourceAllocationTarget.Class : SourceAllocationTarget.Course;
    private static Guid TargetId(EducationalSourceAllocation row) => row.ClassId ?? row.CourseId!.Value;
    private static string AllocationAuditState(EducationalSourceAllocation row) =>
        $"{TargetType(row)}/{TargetId(row):D}/{row.SourceId:D}/{row.SourceVersion}/{(row.RevokedAtUtc is null ? "active" : "revoked")}";

    private void AuditAllocation(SourceActor actor, EducationalSourceAllocation row, string action, string reason, string? before) =>
        db.AdminAuditLogs.Add(AdminAuditLog.Create(actor.UserId, null, actor.SessionId, "knowledge.allocation." + action,
            "EducationalSourceAllocation", row.Id.ToString("D"), row.OrganizationId, reason.Trim(), Now,
            Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"), AdminAuditResult.Succeeded, before, AllocationAuditState(row)));

    private static SourceAllocationResult AllocationResult(EducationalSourceAllocation row, EducationalSource source,
        bool activeTarget, bool approved, bool replay)
    {
        var status = row.RevokedAtUtc.HasValue ? SourceAllocationStatus.Revoked
            : source.Status != EducationalSourceStatus.Active || source.PublishedVersion is null ? SourceAllocationStatus.SourceUnavailable
            : source.PublishedVersion != row.SourceVersion ? SourceAllocationStatus.Superseded
            : !approved ? SourceAllocationStatus.SourceUnavailable
            : activeTarget ? SourceAllocationStatus.Active : SourceAllocationStatus.TargetInactive;
        return new(row.Id, row.SourceId, row.SourceVersion, row.OrganizationId, TargetType(row), TargetId(row), status,
            row.AssignedByUserId, DateTime.SpecifyKind(row.AssignedAtUtc, DateTimeKind.Utc), row.RevokedByUserId,
            row.RevokedAtUtc is DateTime revoked ? DateTime.SpecifyKind(revoked, DateTimeKind.Utc) : null,
            Convert.ToBase64String(row.RowVersion), replay);
    }
}
