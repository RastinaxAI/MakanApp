using MakanApp.Domain.Knowledge;

namespace MakanApp.Application.Knowledge;

public sealed partial class EducationalSourceService
{
    public async Task<SourceAllocationPage> ListAllocationsAsync(Guid user, Guid session, Guid id,
        SourceAllocationQuery query, CancellationToken ct)
    {
        if (id == Guid.Empty || query.Page is < 1 or > 100000 || query.PageSize is < 1 or > 100)
            throw new EducationalSourceException(SourceErrorCodes.Invalid);
        return await store.ListAllocationsAsync(await ResourceActor(user, session, ct), id, query, ct);
    }

    public async Task<SourceAllocationResult> SetAllocationAsync(Guid user, Guid session, Guid id,
        SourceAllocationTarget target, Guid targetId, SetSourceAllocationCommand command, CancellationToken ct)
    {
        if (id == Guid.Empty || targetId == Guid.Empty || !Enum.IsDefined(target) || command.PublishedVersion < 1)
            throw new EducationalSourceException(SourceErrorCodes.Invalid);
        return await store.SetAllocationAsync(await ResourceActor(user, session, ct), id, target, targetId, command, ct);
    }

    public async Task<SourceAllocationResult> RevokeAllocationAsync(Guid user, Guid session, Guid id, Guid allocationId,
        SourceMutationCommand command, CancellationToken ct)
    {
        if (id == Guid.Empty || allocationId == Guid.Empty) throw new EducationalSourceException(SourceErrorCodes.Invalid);
        return await store.RevokeAllocationAsync(await ResourceActor(user, session, ct), id, allocationId, command, ct);
    }
}
