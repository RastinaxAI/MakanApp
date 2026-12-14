using MakanApp.Application.Academic;
using MakanApp.Application.Organization;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Assessment;
using MakanApp.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Academic;

public sealed partial class EfAcademicStore
{
    public Task<bool> HasUnresolvedClassesAsync(Guid organizationId, Guid? periodId, Guid? courseId, CancellationToken ct) =>
        dbContext.Classes.AnyAsync(c => c.OrganizationId == organizationId &&
            (!periodId.HasValue || c.AcademicPeriodId == periodId) && (!courseId.HasValue || c.CourseId == courseId) &&
            (c.Status == ClassStatus.Active || c.Status == ClassStatus.Draft), ct);

    public async Task<bool> IsOutsidePeriodRangeAsync(AcademicPeriod period, DateOnly start, DateOnly end, CancellationToken ct)
    {
        var org = period.OrganizationId;
        var ids = dbContext.Classes.Where(c => c.OrganizationId == org && c.AcademicPeriodId == period.Id).Select(c => c.Id);
        if (await dbContext.AcademicSessions.AnyAsync(s => s.OrganizationId == org && ids.Contains(s.ClassId) &&
            (DateOnly.FromDateTime(s.StartUtc) < start || DateOnly.FromDateTime(s.EndUtc) > end), ct) ||
            await dbContext.ScheduleRules.AnyAsync(s => s.OrganizationId == org && ids.Contains(s.ClassId) &&
                (s.EffectiveFrom < start || s.EffectiveUntil > end), ct)) return true;

        var assignments = dbContext.Assignments.Where(a => a.OrganizationId == org && ids.Contains(a.ClassId)).Select(a => a.Id);
        if (await dbContext.AssignmentVersions.AnyAsync(v => v.OrganizationId == org && assignments.Contains(v.AssignmentId) &&
            (DateOnly.FromDateTime(v.DueAtUtc) < start || DateOnly.FromDateTime(v.DueAtUtc) > end), ct)) return true;

        var exams = dbContext.Exams.Where(a => a.OrganizationId == org && ids.Contains(a.ClassId)).Select(a => a.Id);
        return await dbContext.ExamVersions.AnyAsync(v => v.OrganizationId == org && exams.Contains(v.ExamId) &&
            (DateOnly.FromDateTime(v.AvailableFromUtc) < start || DateOnly.FromDateTime(v.AvailableUntilUtc) > end), ct);
    }

    public async Task<string?> GetClassClosureBlockerAsync(Guid organizationId, Guid? classId, Guid? courseId, DateTime now,
        bool includeUnreleased, CancellationToken ct)
    {
        var classIds = dbContext.Classes.Where(c => c.OrganizationId == organizationId &&
            (!classId.HasValue || c.Id == classId) && (!courseId.HasValue || c.CourseId == courseId)).Select(c => c.Id);
        var attempts = dbContext.ExamAttempts.Where(a => a.OrganizationId == organizationId && classIds.Contains(a.ClassId));
        if (await attempts.AnyAsync(a => a.Status == ExamAttemptStatus.InProgress, ct))
            return AcademicLifecycleErrorCodes.ClassHasExamAttempts;

        var exams = dbContext.Exams.Where(a => a.OrganizationId == organizationId && classIds.Contains(a.ClassId));
        if (await (from exam in exams
                   join version in dbContext.ExamVersions on new { exam.OrganizationId, ExamId = exam.Id, Number = exam.LatestPublishedVersionNumber }
                       equals new { version.OrganizationId, version.ExamId, Number = (int?)version.VersionNumber }
                   where exam.Status == ExamStatus.Published && version.Status == ExamVersionStatus.Published &&
                       version.AvailableUntilUtc > now
                   select exam.Id).AnyAsync(ct))
            return AcademicLifecycleErrorCodes.ClassHasOpenExams;

        var assignments = dbContext.Assignments.Where(a => a.OrganizationId == organizationId && classIds.Contains(a.ClassId));
        if (await (from assignment in assignments
                   join version in dbContext.AssignmentVersions on new { assignment.OrganizationId, AssignmentId = assignment.Id }
                       equals new { version.OrganizationId, version.AssignmentId }
                   where assignment.Status == AssignmentStatus.Published && version.PublishedAtUtc != null &&
                       (version.AllowLateSubmission || version.DueAtUtc >= now)
                   select assignment.Id).AnyAsync(ct))
            return AcademicLifecycleErrorCodes.ClassHasOpenAssignments;

        if (await dbContext.AcademicSessions.AnyAsync(s => s.OrganizationId == organizationId && classIds.Contains(s.ClassId) &&
            s.Status == SessionStatus.Scheduled, ct))
            return AcademicLifecycleErrorCodes.ClassHasScheduledSessions;

        // تصحیح تلاش ثبت‌شده پس از تکمیل ممکن است. بایگانی پس از انتشار آخرین نسخهٔ نتیجه انجام می‌شود.
        if (includeUnreleased)
        {
            var assignmentIds = assignments.Select(a => a.Id);
            if (await dbContext.SubmissionAttempts.AnyAsync(a => a.OrganizationId == organizationId && assignmentIds.Contains(a.AssignmentId) &&
                a.Status == SubmissionAttemptStatus.Submitted && (!dbContext.GradeReleases.Any(r => r.SubmissionAttemptId == a.Id) ||
                    dbContext.EvaluationRevisions.Any(v => v.SubmissionAttemptId == a.Id &&
                        v.RevisionNumber == dbContext.EvaluationRevisions.Where(rv => rv.SubmissionAttemptId == a.Id).Max(rv => rv.RevisionNumber) &&
                        !dbContext.GradeReleases.Any(r => r.EvaluationRevisionId == v.Id))), ct) ||
                await attempts.AnyAsync(a => a.Status == ExamAttemptStatus.Finalized && (!dbContext.ExamGradeReleases.Any(r => r.ExamAttemptId == a.Id) ||
                    dbContext.ExamGradeRevisions.Any(v => v.ExamAttemptId == a.Id &&
                        v.RevisionNumber == dbContext.ExamGradeRevisions.Where(rv => rv.ExamAttemptId == a.Id).Max(rv => rv.RevisionNumber) &&
                        !dbContext.ExamGradeReleases.Any(r => r.ExamGradeRevisionId == v.Id))), ct))
                return AcademicLifecycleErrorCodes.ClassHasUnreleasedGrades;
        }

        return null;
    }

    public async Task AuditLifecycleAsync(AccessContext context, string action, string type, Guid id, string reason,
        string safeSummary, DateTime now, CancellationToken ct)
    {
        var person = await dbContext.Users.Where(u => u.Id == context.UserId).Select(u => u.PersonId).SingleAsync(ct);
        dbContext.AdminAuditLogs.Add(AdminAuditLog.Create(context.UserId, person, context.SessionId, action, type,
            id.ToString("D"), context.OrganizationId, reason, now,
            System.Diagnostics.Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"),
            AdminAuditResult.Succeeded, null, safeSummary));
    }
}
