using MakanApp.Api.Authentication;
using MakanApp.Application.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MakanApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/academic/courses")]
public sealed class CoursesController(IAcademicService academicService, SchoolReadService schoolReads) : ControllerBase
{
    [HttpGet("{courseId:guid}")]
    public async Task<ActionResult<CourseResult>> GetDetails(Guid courseId, CancellationToken ct) =>
        Ok(await academicService.GetCourseDetailsAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), courseId, ct));

    [HttpPatch("{courseId:guid}")]
    public async Task<ActionResult<CourseResult>> Update(Guid courseId, UpdateCourseCommand command, CancellationToken ct) =>
        Ok(await academicService.UpdateCourseAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), courseId, command, ct));

    [HttpPost("{courseId:guid}/archive")]
    public async Task<ActionResult<CourseResult>> Archive(Guid courseId, AcademicLifecycleCommand command, CancellationToken ct) =>
        Ok(await academicService.ArchiveCourseAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), courseId, command, ct));

    [HttpGet]
    [ProducesResponseType<SchoolPage<CourseResult>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SchoolPage<CourseResult>>> Get([FromQuery] SchoolPageQuery query,
        [FromQuery] MakanApp.Domain.Academic.CourseStatus? status = null, CancellationToken ct = default) =>
        Ok(await schoolReads.CoursesAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), query, Request.Query.ContainsKey(nameof(status)) ? status : MakanApp.Domain.Academic.CourseStatus.Active, ct));

    [HttpPost]
    [ProducesResponseType<CourseResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CourseResult>> Create(
        CreateCourseCommand command,
        CancellationToken cancellationToken)
    {
        var result = await academicService.CreateCourseAsync(
            AuthenticatedSession.GetUserId(User),
            AuthenticatedSession.GetSessionId(User),
            command,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
