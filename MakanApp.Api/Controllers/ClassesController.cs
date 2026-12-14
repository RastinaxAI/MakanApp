using MakanApp.Api.Authentication;
using MakanApp.Application.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MakanApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/academic/classes")]
public sealed class ClassesController(IAcademicService academicService, SchoolReadService schoolReads) : ControllerBase
{
    [HttpPost("{classId:guid}/complete")]
    public async Task<ActionResult<ClassResult>> Complete(Guid classId, AcademicLifecycleCommand command, CancellationToken ct) =>
        Ok(await academicService.ChangeClassLifecycleAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), classId, command, archive: false, ct));

    [HttpPost("{classId:guid}/archive")]
    public async Task<ActionResult<ClassResult>> Archive(Guid classId, AcademicLifecycleCommand command, CancellationToken ct) =>
        Ok(await academicService.ChangeClassLifecycleAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), classId, command, archive: true, ct));

    [HttpPost("{classId:guid}/activate")]
    public async Task<ActionResult<ClassResult>> Activate(Guid classId, ActivateClassCommand command, CancellationToken ct) =>
        Ok(await academicService.ActivateClassAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), classId, command, ct));

    [HttpPatch("{classId:guid}")]
    [ProducesResponseType<ClassResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassResult>> Update(Guid classId, UpdateClassSettingsCommand command, CancellationToken ct) =>
        Ok(await academicService.UpdateClassSettingsAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), classId, command, ct));
    [HttpGet("{classId:guid}/learners")]
    [ProducesResponseType<SchoolPage<ClassLearnerResult>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SchoolPage<ClassLearnerResult>>> GetLearners(Guid classId, [FromQuery] SchoolPageQuery query,
        [FromQuery] MakanApp.Domain.Academic.EnrollmentStatus? status = null, CancellationToken ct = default) =>
        Ok(await schoolReads.LearnersAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), classId, query, Request.Query.ContainsKey(nameof(status)) ? status : MakanApp.Domain.Academic.EnrollmentStatus.Active, ct));

    [HttpGet("{classId:guid}/teachers")]
    [ProducesResponseType<SchoolPage<ClassTeacherResult>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SchoolPage<ClassTeacherResult>>> GetTeachers(Guid classId, [FromQuery] SchoolPageQuery query,
        [FromQuery] MakanApp.Domain.Academic.TeacherAssignmentStatus? status = null, CancellationToken ct = default) =>
        Ok(await schoolReads.TeachersAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), classId, query, Request.Query.ContainsKey(nameof(status)) ? status : MakanApp.Domain.Academic.TeacherAssignmentStatus.Active, ct));

    [HttpPost]
    [ProducesResponseType<ClassResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ClassResult>> Create(
        CreateClassCommand command,
        CancellationToken cancellationToken)
    {
        var result = await academicService.CreateClassAsync(
            AuthenticatedSession.GetUserId(User),
            AuthenticatedSession.GetSessionId(User),
            command,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyCollection<ClassResult>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<ClassResult>>> GetClasses(
        CancellationToken cancellationToken, [FromQuery] int? page = null, [FromQuery] int? pageSize = null, [FromQuery] Guid? classId = null)
    {
        var result = await academicService.GetClassesAsync(
            AuthenticatedSession.GetUserId(User),
            AuthenticatedSession.GetSessionId(User),
            cancellationToken, page, pageSize, classId);
        return Ok(result);
    }

    [HttpPost("{classId:guid}/enrollments")]
    [ProducesResponseType<EnrollmentResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<EnrollmentResult>> EnrollLearner(
        Guid classId,
        EnrollLearnerCommand command,
        CancellationToken cancellationToken)
    {
        var result = await academicService.EnrollLearnerAsync(
            AuthenticatedSession.GetUserId(User),
            AuthenticatedSession.GetSessionId(User),
            classId,
            command,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("{classId:guid}/enrollments/{enrollmentId:guid}/end")]
    [ProducesResponseType<EnrollmentResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EnrollmentResult>> EndEnrollment(
        Guid classId,
        Guid enrollmentId,
        EndEnrollmentCommand command,
        CancellationToken cancellationToken)
    {
        var result = await academicService.EndEnrollmentAsync(
            AuthenticatedSession.GetUserId(User),
            AuthenticatedSession.GetSessionId(User),
            classId,
            enrollmentId,
            command,
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("{classId:guid}/teachers")]
    [ProducesResponseType<TeacherAssignmentResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeacherAssignmentResult>> AssignTeacher(
        Guid classId,
        AssignTeacherCommand command,
        CancellationToken cancellationToken)
    {
        var result = await academicService.AssignTeacherAsync(
            AuthenticatedSession.GetUserId(User),
            AuthenticatedSession.GetSessionId(User),
            classId,
            command,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("{classId:guid}/teachers/{teacherAssignmentId:guid}/end")]
    [ProducesResponseType<TeacherAssignmentResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeacherAssignmentResult>> EndTeacherAssignment(
        Guid classId,
        Guid teacherAssignmentId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EndTeacherAssignmentCommand? command,
        CancellationToken cancellationToken)
    {
        var result = await academicService.EndTeacherAssignmentAsync(
            AuthenticatedSession.GetUserId(User),
            AuthenticatedSession.GetSessionId(User),
            classId,
            teacherAssignmentId,
            cancellationToken, command?.ExpectedVersion);
        return Ok(result);
    }
}
