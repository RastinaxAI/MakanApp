using MakanApp.Domain.Academic;

namespace MakanApp.Application.Academic;

public sealed record CreateAcademicPeriodCommand(
    string Title,
    DateOnly StartDate,
    DateOnly EndDate)
{
    public string? Description { get; init; }
}

public sealed record AcademicPeriodResult(
    Guid Id,
    Guid OrganizationId,
    string Title,
    DateOnly StartDate,
    DateOnly EndDate,
    AcademicPeriodStatus Status)
{
    public string? Description { get; init; }
    public string Version { get; init; } = string.Empty;
}

public sealed record CreateCourseCommand(string Title)
{
    public string? Description { get; init; }
}

public sealed record CourseResult(
    Guid Id,
    Guid OrganizationId,
    string Title,
    CourseStatus Status)
{
    public string? Description { get; init; }
    public string Version { get; init; } = string.Empty;
}

public sealed record UpdateAcademicPeriodCommand(string Title, DateOnly StartDate, DateOnly EndDate, string ExpectedVersion, string? Description = null);
public sealed record UpdateCourseCommand(string Title, string ExpectedVersion, string? Description = null);
public sealed record AcademicLifecycleCommand(string ExpectedVersion, string Reason);

public sealed record CreateClassCommand(
    Guid AcademicPeriodId,
    Guid CourseId,
    string Title,
    int Capacity,
    bool ActivateImmediately,
    Guid ClientOperationId);

public sealed record ActivateClassCommand(string ExpectedVersion);
public sealed record UpdateClassSettingsCommand(string Title, int Capacity, string ExpectedVersion, string Reason);
public sealed record EndTeacherAssignmentCommand(string ExpectedVersion);

public sealed record ClassResult(
    Guid Id,
    Guid OrganizationId,
    Guid AcademicPeriodId,
    string AcademicPeriodTitle,
    Guid CourseId,
    string CourseTitle,
    string Title,
    int Capacity,
    ClassStatus Status,
    string Version = "");

public sealed record EnrollLearnerCommand(Guid LearnerOrganizationPersonId);

public sealed record EnrollmentResult(
    Guid Id,
    Guid OrganizationId,
    Guid ClassId,
    Guid LearnerOrganizationPersonId,
    EnrollmentStatus Status,
    DateTime EnrolledAtUtc,
    DateTime? EndedAtUtc,
    string Version = "");

public sealed record EndEnrollmentCommand(EnrollmentStatus FinalStatus, string? ExpectedVersion = null);

public sealed record AssignTeacherCommand(Guid TeacherMembershipId);

public sealed record TeacherAssignmentResult(
    Guid Id,
    Guid OrganizationId,
    Guid ClassId,
    Guid TeacherMembershipId,
    TeacherAssignmentStatus Status,
    DateTime AssignedAtUtc,
    DateTime? EndedAtUtc,
    string Version = "");

public sealed record AcademicClassRecord(
    Guid Id,
    Guid OrganizationId,
    Guid AcademicPeriodId,
    string AcademicPeriodTitle,
    Guid CourseId,
    string CourseTitle,
    string Title,
    int Capacity,
    ClassStatus Status,
    byte[]? RowVersion = null);
