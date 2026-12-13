using MakanApp.Api.Authentication;
using MakanApp.Application.Identity;
using MakanApp.Domain.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MakanApp.Api.Controllers;

[ApiController]
[Authorize(Policy = PlatformPermissionKeys.Access)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/admin/v1/terms")]
public sealed class PlatformTermsController(TermsService service) : ControllerBase
{
    private SessionIdentity Actor => new(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TermsDocument>>> List(CancellationToken ct, [FromQuery] int page = 1) =>
        Ok(await service.ListAsync(Actor, page, ct));

    [HttpPost]
    [ProducesResponseType<TermsDocument>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TermsDocument>> Draft(CreateTermsCommand command, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await service.CreateAsync(Actor, command, HttpContext.TraceIdentifier, ct));

    [HttpPost("{id:guid}/publish")]
    public async Task<ActionResult<TermsDocument>> Publish(Guid id, CancellationToken ct) =>
        Ok(await service.PublishAsync(Actor, id, HttpContext.TraceIdentifier, ct));
}
