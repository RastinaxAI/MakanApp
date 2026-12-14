using MakanApp.Application.Knowledge;
using MakanApp.Domain.Knowledge;
using Microsoft.AspNetCore.Mvc;

namespace MakanApp.Api.Controllers;

public sealed partial class EducationalSourcesController
{
    [HttpGet("{id:guid}/allocations")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SourceAllocationPage>> Allocations(Guid id, [FromQuery] SourceAllocationQuery query, CancellationToken ct) =>
        Ok(await service.ListAllocationsAsync(Actor, Session, id, query, ct));

    [HttpPut("{id:guid}/allocations/{target}/{targetId:guid}")]
    public async Task<ActionResult<SourceAllocationResult>> SetAllocation(Guid id, SourceAllocationTarget target, Guid targetId,
        SetSourceAllocationCommand command, CancellationToken ct) =>
        Ok(await service.SetAllocationAsync(Actor, Session, id, target, targetId, command, ct));

    [HttpPost("{id:guid}/allocations/{allocationId:guid}/revoke")]
    public async Task<ActionResult<SourceAllocationResult>> RevokeAllocation(Guid id, Guid allocationId,
        SourceMutationCommand command, CancellationToken ct) =>
        Ok(await service.RevokeAllocationAsync(Actor, Session, id, allocationId, command, ct));
}
