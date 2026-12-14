using MakanApp.Api.Authentication;
using MakanApp.Application.Organization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MakanApp.Api.Controllers;

[ApiController, Authorize, Route("api/v1/organization/people/import")]
[EnableRateLimiting("school-people-import")]
[RequestSizeLimit(SchoolPeopleImportService.MaximumMultipartBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = SchoolPeopleImportService.MaximumFileBytes + 1)]
[Consumes("multipart/form-data")]
public sealed class SchoolPeopleImportController(SchoolPeopleImportService imports) : ControllerBase
{
    [HttpPost("preview")]
    public async Task<ActionResult<SchoolPeopleImportResult>> Preview(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await imports.PreviewAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), stream, ct));
    }

    [HttpPost("execute")]
    public async Task<ActionResult<SchoolPeopleImportResult>> Execute(IFormFile file, [FromForm] Guid clientOperationId, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await imports.ExecuteAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), stream, clientOperationId, ct));
    }
}
