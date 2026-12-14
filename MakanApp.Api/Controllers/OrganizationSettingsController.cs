using MakanApp.Api.Authentication;
using MakanApp.Application.Organization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MakanApp.Api.Controllers;

[ApiController, Authorize, Route("api/v1/organizations/{organizationId:guid}/settings")]
public sealed class OrganizationSettingsController(SchoolSettingsService settings) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SchoolSettingsResult>> Get(Guid organizationId, CancellationToken ct) =>
        Ok(await settings.ReadAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), organizationId, ct));

    [HttpPut]
    public async Task<ActionResult<SchoolSettingsResult>> Update(Guid organizationId, UpdateSchoolSettingsCommand command, CancellationToken ct) =>
        Ok(await settings.UpdateAsync(AuthenticatedSession.GetUserId(User), AuthenticatedSession.GetSessionId(User), organizationId, command, ct));
}
