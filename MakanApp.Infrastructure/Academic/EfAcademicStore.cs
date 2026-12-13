using System.Data;
using MakanApp.Application.Academic;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Platform;
using MakanApp.Application.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using AcademicClass = MakanApp.Domain.Academic.Class;

namespace MakanApp.Infrastructure.Academic;

public sealed class EfAcademicStore(MakanDbContext dbContext, MakanApp.Infrastructure.Realtime.RealtimeInvalidationWriter realtime, TimeProvider clock,
    MakanApp.Infrastructure.Messaging.OfficialSpaceEventWriter? officialSpaces = null) : IAcademicStore
{
    public Task<AcademicClass?> FindCreationIntentAsync(Guid organizationId, Guid actorId, Guid operationId, CancellationToken ct) =>
        dbContext.Classes.FromSqlInterpolated($"SELECT * FROM [academic].[Classes] WITH (UPDLOCK,HOLDLOCK) WHERE [OrganizationId]={organizationId} AND [CreatedByUserId]={actorId} AND [ClientOperationId]={operationId}")
            .SingleOrDefaultAsync(ct);

    public async Task EnsureManagerForUpdateAsync(AccessContext context, CancellationToken ct)
    {
        var organization = await dbContext.Organizations.FromSqlInterpolated($"SELECT * FROM [organization].[Organizations] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={context.OrganizationId}").SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (organization?.IsActive != true || context.ActiveRole != OrganizationRole.Manager || context.WorkspaceType != WorkspaceType.Organization ||
            !await dbContext.Memberships.AnyAsync(m => m.Id == context.MembershipId && m.UserId == context.UserId && m.OrganizationId == context.OrganizationId &&
                m.Status == MembershipStatus.Active && m.EndedAtUtc == null &&
                dbContext.RoleAssignments.Any(r => r.MembershipId == m.Id && r.Role == OrganizationRole.Manager && r.Status == RoleAssignmentStatus.Active && r.EndedAtUtc == null) &&
                dbContext.Users.Any(u => u.Id == m.UserId && u.AccountStatus == UserAccountStatus.Active) &&
                dbContext.UserSessions.Any(s => s.Id == context.SessionId && s.UserId == m.UserId && s.RevokedAtUtc == null &&
                    s.ExpiresAtUtc > now && s.AbsoluteExpiresAtUtc > now && s.SelectedMembershipId == m.Id && s.SelectedRole == "Manager"), ct))
            throw new AcademicException(AcademicErrorCodes.ManagerRoleRequired, "مجوز جاری مدیر همان سازمان لازم است.");
    }

    public async Task AuditClassSettingsAsync(AccessContext context, AcademicClass classroom, string reason, DateTime now, CancellationToken ct)
    {
        var personId = await dbContext.Users.Where(u => u.Id == context.UserId).Select(u => u.PersonId).SingleAsync(ct);
        dbContext.AdminAuditLogs.Add(AdminAuditLog.Create(context.UserId, personId, context.SessionId, "organization.class.settings.update",
            "Class", classroom.Id.ToString("D"), classroom.OrganizationId, reason, now, System.Diagnostics.Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"),
            AdminAuditResult.Succeeded, null, "settings=updated"));
    }
    public async Task<IAcademicTransaction> BeginSerializableTransactionAsync(
        CancellationToken cancellationToken)
    {
        var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        return new EfAcademicTransaction(transaction);
    }

    public Task<AcademicPeriod?> GetAcademicPeriodAsync(
        Guid organizationId,
        Guid academicPeriodId,
        CancellationToken cancellationToken) =>
        dbContext.AcademicPeriods.SingleOrDefaultAsync(
            period => period.OrganizationId == organizationId && period.Id == academicPeriodId,
            cancellationToken);

    public Task<Course?> GetCourseAsync(
        Guid organizationId,
        Guid courseId,
        CancellationToken cancellationToken) =>
        dbContext.Courses.SingleOrDefaultAsync(
            course => course.OrganizationId == organizationId && course.Id == courseId,
            cancellationToken);

    public Task<AcademicClass?> GetClassForUpdateAsync(
        Guid organizationId,
        Guid classId,
        CancellationToken cancellationToken) =>
        dbContext.Classes
            .FromSqlInterpolated(
                $"SELECT * FROM [academic].[Classes] WITH (UPDLOCK, HOLDLOCK) WHERE [OrganizationId] = {organizationId} AND [Id] = {classId}")
            .SingleOrDefaultAsync(cancellationToken);

    public Task<OrganizationPerson?> GetActiveOrganizationPersonAsync(
        Guid organizationId,
        Guid organizationPersonId,
        CancellationToken cancellationToken) =>
        dbContext.OrganizationPersons.SingleOrDefaultAsync(
            person => person.OrganizationId == organizationId &&
                      person.Id == organizationPersonId &&
                      person.Status == OrganizationPersonStatus.Active &&
                      person.EndedAtUtc == null,
            cancellationToken);

    public Task<Enrollment?> GetActiveEnrollmentAsync(
        Guid organizationId,
        Guid classId,
        Guid learnerOrganizationPersonId,
        CancellationToken cancellationToken) =>
        dbContext.Enrollments.SingleOrDefaultAsync(
            enrollment => enrollment.OrganizationId == organizationId &&
                          enrollment.ClassId == classId &&
                          enrollment.LearnerOrganizationPersonId == learnerOrganizationPersonId &&
                          enrollment.Status == EnrollmentStatus.Active &&
                          enrollment.EndedAtUtc == null,
            cancellationToken);

    public Task<Enrollment?> GetEnrollmentForUpdateAsync(
        Guid organizationId,
        Guid classId,
        Guid enrollmentId,
        CancellationToken cancellationToken) =>
        dbContext.Enrollments
            .FromSqlInterpolated(
                $"SELECT * FROM [academic].[Enrollments] WITH (UPDLOCK, HOLDLOCK) WHERE [OrganizationId] = {organizationId} AND [ClassId] = {classId} AND [Id] = {enrollmentId}")
            .SingleOrDefaultAsync(cancellationToken);

    public Task<int> CountActiveEnrollmentsAsync(
        Guid organizationId,
        Guid classId,
        CancellationToken cancellationToken) =>
        dbContext.Enrollments.CountAsync(
            enrollment => enrollment.OrganizationId == organizationId &&
                          enrollment.ClassId == classId &&
                          enrollment.Status == EnrollmentStatus.Active &&
                          enrollment.EndedAtUtc == null,
            cancellationToken);

    public Task<bool> HasActiveTeacherAuthorityAsync(
        Guid organizationId,
        Guid membershipId,
        CancellationToken cancellationToken) =>
        (
            from membership in dbContext.Memberships
            join roleAssignment in dbContext.RoleAssignments
                on membership.Id equals roleAssignment.MembershipId
            where membership.Id == membershipId &&
                  membership.OrganizationId == organizationId &&
                  membership.Status == MembershipStatus.Active &&
                  membership.EndedAtUtc == null &&
                  roleAssignment.Role == OrganizationRole.Teacher &&
                  roleAssignment.Status == RoleAssignmentStatus.Active &&
                  roleAssignment.EndedAtUtc == null
            select membership.Id)
            .AnyAsync(cancellationToken);

    public Task<TeacherAssignment?> GetActiveTeacherAssignmentAsync(
        Guid organizationId,
        Guid classId,
        Guid teacherMembershipId,
        CancellationToken cancellationToken) =>
        dbContext.TeacherAssignments.SingleOrDefaultAsync(
            assignment => assignment.OrganizationId == organizationId &&
                          assignment.ClassId == classId &&
                          assignment.TeacherMembershipId == teacherMembershipId &&
                          assignment.Status == TeacherAssignmentStatus.Active &&
                          assignment.EndedAtUtc == null,
            cancellationToken);

    public Task<TeacherAssignment?> GetTeacherAssignmentForUpdateAsync(
        Guid organizationId,
        Guid classId,
        Guid teacherAssignmentId,
        CancellationToken cancellationToken) =>
        dbContext.TeacherAssignments
            .FromSqlInterpolated(
                $"SELECT * FROM [academic].[TeacherAssignments] WITH (UPDLOCK, HOLDLOCK) WHERE [OrganizationId] = {organizationId} AND [ClassId] = {classId} AND [Id] = {teacherAssignmentId}")
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyCollection<AcademicClassRecord>> GetVisibleClassesAsync(AccessContext context,
        Guid? classId, SchoolPageQuery? page, CancellationToken ct)
    {
        var classes = dbContext.Classes.AsNoTracking().Where(c => c.OrganizationId == context.OrganizationId);
        if (classId.HasValue) classes = classes.Where(c => c.Id == classId);
        if (context.ActiveRole != OrganizationRole.Manager)
            classes = classes.Where(c => c.Status == ClassStatus.Active && c.EndedAtUtc == null);
        classes = context.ActiveRole switch
        {
            OrganizationRole.Manager => classes,
            OrganizationRole.Teacher => classes.Where(c => dbContext.TeacherAssignments.Any(a =>
                a.OrganizationId == c.OrganizationId && a.ClassId == c.Id && a.TeacherMembershipId == context.MembershipId &&
                a.Status == TeacherAssignmentStatus.Active && a.EndedAtUtc == null)),
            OrganizationRole.Student => classes.Where(c => (
                from e in dbContext.Enrollments
                join p in dbContext.OrganizationPersons on new { e.OrganizationId, Id = e.LearnerOrganizationPersonId } equals new { p.OrganizationId, p.Id }
                join u in dbContext.Users on p.PersonId equals u.PersonId
                where e.OrganizationId == c.OrganizationId && e.ClassId == c.Id && e.Status == EnrollmentStatus.Active &&
                    e.EndedAtUtc == null && p.Status == OrganizationPersonStatus.Active && p.EndedAtUtc == null && u.Id == context.UserId
                select e.Id).Any()),
            _ => throw new AcademicException(AcademicErrorCodes.AcademicReadNotAllowed, "نقش جاری اجازهٔ خواندن کلاس را ندارد.")
        };
        var query = from c in classes
            join period in dbContext.AcademicPeriods on new { c.OrganizationId, Id = c.AcademicPeriodId } equals new { period.OrganizationId, period.Id }
            join course in dbContext.Courses on new { c.OrganizationId, Id = c.CourseId } equals new { course.OrganizationId, course.Id }
            orderby c.Title, c.Id
            select new AcademicClassRecord(c.Id, c.OrganizationId, period.Id, period.Title, course.Id, course.Title,
                c.Title, c.Capacity, c.Status, c.RowVersion);
        return page is null ? await query.ToArrayAsync(ct)
            : await query.Skip((page.Page - 1) * page.PageSize).Take(page.PageSize).ToArrayAsync(ct);
    }

    public void Add(AcademicPeriod academicPeriod) => dbContext.AcademicPeriods.Add(academicPeriod);
    public void Add(Course course) => dbContext.Courses.Add(course);
    public void Add(AcademicClass academicClass) => dbContext.Classes.Add(academicClass);
    public void Add(Enrollment enrollment) => dbContext.Enrollments.Add(enrollment);
    public void Add(TeacherAssignment teacherAssignment) =>
        dbContext.TeacherAssignments.Add(teacherAssignment);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (officialSpaces is not null) await officialSpaces.CaptureSchoolAsync(cancellationToken);
            await realtime.CaptureSchoolAsync(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AcademicException(
                AcademicErrorCodes.ConcurrencyConflict,
                "اطلاعات هم‌زمان تغییر کرده است؛ دوباره تلاش کنید.");
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 } sqlException &&
                  sqlException.Message.Contains(
                      "UX_Enrollments_Active_Organization_Class_Learner",
                      StringComparison.Ordinal))
        {
            throw new AcademicException(
                AcademicErrorCodes.EnrollmentAlreadyActive,
                "ثبت‌نام فعال از قبل وجود دارد.");
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 } sqlException &&
                  sqlException.Message.Contains(
                      "UX_TeacherAssignments_Active_Organization_Class_Teacher",
                      StringComparison.Ordinal))
        {
            throw new AcademicException(
                AcademicErrorCodes.TeacherAssignmentAlreadyActive,
                "انتساب فعال معلم از قبل وجود دارد.");
        }
    }

    private sealed class EfAcademicTransaction(IDbContextTransaction transaction)
        : IAcademicTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
