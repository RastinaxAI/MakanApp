using MakanApp.Domain.Knowledge;

namespace MakanApp.Application.Knowledge;

public sealed record SetSourceAllocationCommand(int PublishedVersion, string? ExpectedVersion, string Reason);
public sealed record SourceAllocationQuery(int Page = 1, int PageSize = 50);
public enum SourceAllocationStatus { Active = 1, Revoked, Superseded, SourceUnavailable, TargetInactive }

public sealed record SourceAllocationResult(Guid Id, Guid SourceId, int SourceVersion, Guid OrganizationId,
    SourceAllocationTarget Target, Guid TargetId, SourceAllocationStatus Status, Guid AssignedByUserId,
    DateTime AssignedAtUtc, Guid? RevokedByUserId, DateTime? RevokedAtUtc, string Version, bool Replayed);

public sealed record SourceAllocationPage(int Page, int PageSize, int TotalCount, IReadOnlyList<SourceAllocationResult> Items);
public sealed record SourceAllocationAccess(Guid Id, Guid ClassId, int SourceVersion);
