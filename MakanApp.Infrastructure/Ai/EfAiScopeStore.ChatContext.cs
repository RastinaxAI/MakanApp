using MakanApp.Domain.Intelligence;
using MakanApp.Application.Ai;
using MakanApp.Application.Organization;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Assessment;
using MakanApp.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfAiScopeStore
{
    // همان حدود کلاس در هر دو خواندن. کنترل شروع زمانی اضافه فقط برای تصویر آموزشی داخلی است.
    private IQueryable<Class> AuthorizedClasses(Guid organizationId, Guid membershipId, OrganizationRole? role,
        Guid? learnerId, DateTime? asOf)
    {
        var classes = dbContext.Classes.AsNoTracking().Where(c => c.OrganizationId == organizationId &&
            c.Status == ClassStatus.Active && c.EndedAtUtc == null);
        if (role is OrganizationRole.Student or OrganizationRole.Parent && learnerId is Guid learner)
            return classes.Where(c => dbContext.Enrollments.Any(e => e.OrganizationId == organizationId &&
                e.ClassId == c.Id && e.LearnerOrganizationPersonId == learner && e.Status == EnrollmentStatus.Active &&
                e.EndedAtUtc == null && (asOf == null || e.EnrolledAtUtc <= asOf)) &&
                dbContext.OrganizationPersons.Any(p => p.Id == learner && p.OrganizationId == organizationId &&
                    p.Status == OrganizationPersonStatus.Active && p.EndedAtUtc == null && (asOf == null || p.ActivatedAtUtc <= asOf)));
        if (role == OrganizationRole.Teacher)
            return classes.Where(c => dbContext.TeacherAssignments.Any(a => a.OrganizationId == organizationId &&
                a.ClassId == c.Id && a.TeacherMembershipId == membershipId && a.Status == TeacherAssignmentStatus.Active &&
                a.EndedAtUtc == null && (asOf == null || a.AssignedAtUtc <= asOf)));
        return role == OrganizationRole.Manager ? classes : classes.Where(_ => false);
    }

    public async Task<IReadOnlyCollection<AiLearnerClassScope>> GetAuthorizedChatClassesAsync(
        AccessContext context, Guid? learnerId, IReadOnlyCollection<Guid>? classIds, int maximumCount,
        CancellationToken cancellationToken)
    {
        if (context.WorkspaceType != WorkspaceType.Organization || context.OrganizationId is not Guid organizationId ||
            context.MembershipId is not Guid membershipId || maximumCount is < 1 or > AiConversation.MaximumEducationalClasses || classIds?.Count > AiConversation.MaximumEducationalClasses)
            throw new AiServiceException(AiServiceErrorCodes.ContextNotAllowed, "بافت مجاز کلاس لازم است.");
        if (classIds is { Count: > 0 } && dbContext.Database.CurrentTransaction is not null)
            await HoldChatAuthorizationAsync(context, learnerId, classIds, cancellationToken);
        var classes = AuthorizedClasses(organizationId, membershipId, context.ActiveRole, learnerId, null);
        if (context.AssistantClassId is Guid selected) classes = classes.Where(c => c.Id == selected);
        if (classIds is not null) classes = classes.Where(c => classIds.Contains(c.Id));
        return await (from c in classes.TagWith("AiGenericAuthorizedClasses")
            join course in dbContext.Courses on new { c.OrganizationId, Id = c.CourseId } equals new { course.OrganizationId, course.Id }
            orderby c.Title, c.Id
            select new AiLearnerClassScope(c.Id, c.Title, course.Title)).Take(maximumCount).ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<AiChatPublishedAssignment>> GetPublishedChatAssignmentsAsync(
        Guid organizationId, Guid classId, DateTime nowUtc, int maximumCount, CancellationToken cancellationToken) =>
        await (from a in dbContext.Assignments
            join v in dbContext.AssignmentVersions on new { a.OrganizationId, AssignmentId = a.Id, VersionNumber = a.CurrentVersionNumber }
                equals new { v.OrganizationId, v.AssignmentId, v.VersionNumber }
            where a.OrganizationId == organizationId && a.ClassId == classId && v.PublishedAtUtc != null &&
                (a.Status == AssignmentStatus.Published || a.Status == AssignmentStatus.Closed)
            orderby v.DueAtUtc < nowUtc, v.DueAtUtc >= nowUtc ? v.DueAtUtc : DateTime.MaxValue, v.DueAtUtc descending, a.Id
            select new AiChatPublishedAssignment(a.Id, a.ClassId, v.Title, v.DueAtUtc, a.Status.ToString(), v.MaxScore))
        .AsNoTracking().Take(Math.Clamp(maximumCount, 1, AiContextLimits.Assignments)).ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<AiChatPublishedExam>> GetPublishedChatExamsAsync(
        Guid organizationId, Guid classId, DateTime nowUtc, int maximumCount, CancellationToken cancellationToken) =>
        await (from e in dbContext.Exams
            join v in dbContext.ExamVersions on new { e.OrganizationId, ExamId = e.Id, VersionNumber = e.LatestPublishedVersionNumber }
                equals new { v.OrganizationId, v.ExamId, VersionNumber = (int?)v.VersionNumber }
            where e.OrganizationId == organizationId && e.ClassId == classId && e.Status == ExamStatus.Published && v.Status == ExamVersionStatus.Published
            orderby v.AvailableUntilUtc < nowUtc, v.AvailableUntilUtc >= nowUtc ? v.AvailableFromUtc : DateTime.MaxValue,
                v.AvailableUntilUtc descending, e.Id
            select new AiChatPublishedExam(e.Id, e.ClassId, v.Title, v.AvailableFromUtc, v.AvailableUntilUtc, e.Status.ToString(), v.MaxScore))
        .AsNoTracking().Take(Math.Clamp(maximumCount, 1, AiContextLimits.Exams)).ToArrayAsync(cancellationToken);
}
