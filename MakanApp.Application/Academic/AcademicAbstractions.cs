using MakanApp.Domain.Academic;
using MakanApp.Application.Organization;
using MakanApp.Domain.Organization;

namespace MakanApp.Application.Academic;

public interface IAcademicService
{
    Task<AcademicPeriodResult> GetPeriodAsync(Guid userId, Guid sessionId, Guid periodId, CancellationToken ct);
    Task<AcademicPeriodResult> UpdatePeriodAsync(Guid userId, Guid sessionId, Guid periodId, UpdateAcademicPeriodCommand command, CancellationToken ct);
    Task<AcademicPeriodResult> ClosePeriodAsync(Guid userId, Guid sessionId, Guid periodId, AcademicLifecycleCommand command, CancellationToken ct);
    Task<CourseResult> GetCourseDetailsAsync(Guid userId, Guid sessionId, Guid courseId, CancellationToken ct);
    Task<CourseResult> UpdateCourseAsync(Guid userId, Guid sessionId, Guid courseId, UpdateCourseCommand command, CancellationToken ct);
    Task<CourseResult> ArchiveCourseAsync(Guid userId, Guid sessionId, Guid courseId, AcademicLifecycleCommand command, CancellationToken ct);
    Task<ClassResult> ChangeClassLifecycleAsync(Guid userId, Guid sessionId, Guid classId, AcademicLifecycleCommand command, bool archive, CancellationToken ct);

    Task<AcademicPeriodResult> CreateAcademicPeriodAsync(
        Guid userId,
        Guid sessionId,
        CreateAcademicPeriodCommand command,
        CancellationToken cancellationToken);

    Task<CourseResult> CreateCourseAsync(
        Guid userId,
        Guid sessionId,
        CreateCourseCommand command,
        CancellationToken cancellationToken);

    Task<ClassResult> CreateClassAsync(
        Guid userId,
        Guid sessionId,
        CreateClassCommand command,
        CancellationToken cancellationToken);

    Task<ClassResult> UpdateClassSettingsAsync(Guid userId, Guid sessionId, Guid classId,
        UpdateClassSettingsCommand command, CancellationToken cancellationToken);

    Task<EnrollmentResult> EnrollLearnerAsync(
        Guid userId,
        Guid sessionId,
        Guid classId,
        EnrollLearnerCommand command,
        CancellationToken cancellationToken);

    Task<EnrollmentResult> EndEnrollmentAsync(
        Guid userId,
        Guid sessionId,
        Guid classId,
        Guid enrollmentId,
        EndEnrollmentCommand command,
        CancellationToken cancellationToken);

    Task<TeacherAssignmentResult> AssignTeacherAsync(
        Guid userId,
        Guid sessionId,
        Guid classId,
        AssignTeacherCommand command,
        CancellationToken cancellationToken);

    Task<TeacherAssignmentResult> EndTeacherAssignmentAsync(
        Guid userId,
        Guid sessionId,
        Guid classId,
        Guid teacherAssignmentId,
        CancellationToken cancellationToken, string? expectedVersion = null);

    Task<IReadOnlyCollection<ClassResult>> GetClassesAsync(Guid userId, Guid sessionId, CancellationToken ct,
        int? page = null, int? pageSize = null, Guid? classId = null);
    Task<ClassResult> ActivateClassAsync(Guid userId, Guid sessionId, Guid classId, ActivateClassCommand command, CancellationToken ct);
}

public interface IAcademicTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}

public interface IAcademicStore
{
    Task<Class?> FindCreationIntentAsync(Guid organizationId, Guid actorId, Guid operationId, CancellationToken ct);
    Task EnsureManagerForUpdateAsync(AccessContext context, CancellationToken ct);
    Task AuditClassSettingsAsync(AccessContext context, Class classroom, string reason, DateTime now, CancellationToken ct);
    Task<IAcademicTransaction> BeginSerializableTransactionAsync(
        CancellationToken cancellationToken);

    Task<bool> IsOutsidePeriodRangeAsync(AcademicPeriod period, DateOnly start, DateOnly end, CancellationToken ct);
    Task<bool> HasUnresolvedClassesAsync(Guid organizationId, Guid? periodId, Guid? courseId, CancellationToken ct);
    Task<string?> GetClassClosureBlockerAsync(Guid organizationId, Guid? classId, Guid? courseId, DateTime now, bool includeUnreleased, CancellationToken ct);
    Task AuditLifecycleAsync(AccessContext context, string action, string type, Guid id, string reason, string safeSummary, DateTime now, CancellationToken ct);

    Task<AcademicPeriod?> GetAcademicPeriodAsync(
        Guid organizationId,
        Guid academicPeriodId,
        CancellationToken cancellationToken);

    Task<Course?> GetCourseAsync(
        Guid organizationId,
        Guid courseId,
        CancellationToken cancellationToken);

    Task<Class?> GetClassForUpdateAsync(
        Guid organizationId,
        Guid classId,
        CancellationToken cancellationToken);

    Task<OrganizationPerson?> GetActiveOrganizationPersonAsync(
        Guid organizationId,
        Guid organizationPersonId,
        CancellationToken cancellationToken);

    Task<Enrollment?> GetActiveEnrollmentAsync(
        Guid organizationId,
        Guid classId,
        Guid learnerOrganizationPersonId,
        CancellationToken cancellationToken);

    Task<Enrollment?> GetEnrollmentForUpdateAsync(
        Guid organizationId,
        Guid classId,
        Guid enrollmentId,
        CancellationToken cancellationToken);

    Task<int> CountActiveEnrollmentsAsync(
        Guid organizationId,
        Guid classId,
        CancellationToken cancellationToken);

    Task<bool> HasActiveTeacherAuthorityAsync(
        Guid organizationId,
        Guid membershipId,
        CancellationToken cancellationToken);

    Task<TeacherAssignment?> GetActiveTeacherAssignmentAsync(
        Guid organizationId,
        Guid classId,
        Guid teacherMembershipId,
        CancellationToken cancellationToken);

    Task<TeacherAssignment?> GetTeacherAssignmentForUpdateAsync(
        Guid organizationId,
        Guid classId,
        Guid teacherAssignmentId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AcademicClassRecord>> GetVisibleClassesAsync(AccessContext context, Guid? classId,
        SchoolPageQuery? page, CancellationToken ct);

    void Add(AcademicPeriod academicPeriod);
    void Add(Course course);
    void Add(Class academicClass);
    void Add(Enrollment enrollment);
    void Add(TeacherAssignment teacherAssignment);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
