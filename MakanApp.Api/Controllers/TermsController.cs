using MakanApp.Api.Authentication;
using MakanApp.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MakanApp.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v1/terms")]
public sealed class TermsController(TermsService service) : ControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<TermsStatus>> Current(CancellationToken ct) =>
        Ok(await service.CurrentAsync(AuthenticatedSession.GetUserId(User), ct));

    [HttpPost("acceptances")]
    public async Task<ActionResult<TermsStatus>> Accept(AcceptTermsCommand command, CancellationToken ct) =>
        Ok(await service.AcceptAsync(AuthenticatedSession.GetUserId(User), command, ct));
}
