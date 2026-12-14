using System.Collections.Immutable;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Storage;
using MakanApp.Infrastructure.Knowledge;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfScopedLearningSourceStore
{
    private sealed record SourceReadResult(ImmutableArray<ScopedPublication> Publications, ImmutableArray<string> PublicationGrants);

    private async Task<SourceReadResult> ReadPublicationsAsync(ScopedSourcePrincipal actor, ScopedLearningSourceKind kind,
        ImmutableArray<KnowledgeSourceVersion> selection, CancellationToken ct)
    {
        var ids = selection.Select(s => s.SourceId).ToArray();
        var query = db.EducationalSources.AsNoTracking().Where(s => ids.Contains(s.Id) &&
            s.Status == EducationalSourceStatus.Active && s.PublishedVersion != null);
        var privateKind = kind == ScopedLearningSourceKind.TeacherPrivate ? PrivateLearningKind.TeacherPrivate : PrivateLearningKind.StudentPersonal;
        var allocations = kind == ScopedLearningSourceKind.ClassShared
            ? await EducationalSourceAllocationQuery.ActiveClassGrants(db, actor.OrganizationId)
                .Where(a => a.ClassId == actor.ClassId && ids.Contains(a.SourceId)).ToDictionaryAsync(a => a.SourceId, ct)
            : new Dictionary<Guid, EducationalSourceAllocation>();
        var allocatedSourceIds = allocations.Keys.ToArray();
        query = kind == ScopedLearningSourceKind.ClassShared
            ? query.Where(s => s.OrganizationId == actor.OrganizationId &&
                (s.Scope == EducationalSourceScope.Class && s.ClassId == actor.ClassId || allocatedSourceIds.Contains(s.Id)))
            : query.Where(s => s.Scope == EducationalSourceScope.Personal && s.OwnerUserId == actor.UserId && s.PrivateKind == privateKind &&
                s.PrivateOrganizationId == actor.OrganizationId && s.PrivateMembershipId == actor.MembershipId && s.PrivateLearnerId == actor.StudentId);

        var rows = await (from s in query
                          join v in db.EducationalSourceVersions on s.Id equals v.SourceId
                          join f in db.FileAssets on v.FileAssetId equals f.Id
                          where v.Number <= s.PublishedVersion
                          orderby s.Id, v.Number
                          select new { s.Id, Creator = s.CreatedByUserId, s.PublishedVersion, SourceStamp = s.RowVersion, v.Number, v.Title, v.CreatedAtUtc, v.PublishedAtUtc,
                              v.PublicationStatus, v.SafetyStatus, v.CreatedByUserId, VersionStamp = v.RowVersion, f.UploadedByUserId, f.UploadedByRole,
                              FileId = f.Id, f.Status, f.Sha256Hash, f.SizeBytes, f.ContentType, f.OrganizationId, f.PersonalClassId,
                              FileStamp = f.RowVersion })
            .Take(ScopedLearningSourceService.MaximumVersions + 1).ToListAsync(ct);
        if (rows.Count > ScopedLearningSourceService.MaximumVersions)
            throw AiSourceSelection.Error(AiSourceErrorCodes.NotReady);
        var bySource = rows.ToLookup(v => v.Id);
        var publications = ImmutableArray.CreateBuilder<ScopedPublication>();
        var grants = ImmutableArray.CreateBuilder<string>();
        foreach (var requested in selection)
        {
            var chain = bySource[requested.SourceId].ToArray();
            if (chain.Length == 0) throw Denied();
            var last = chain[^1];
            if (last.PublishedVersion != requested.Version || last.Number != requested.Version ||
                last.PublishedAtUtc is not DateTime published || chain.Length != requested.Version)
                throw AiSourceSelection.Error(AiSourceErrorCodes.NotReady);
            var versions = ImmutableArray.CreateBuilder<ScopedSourceFileVersion>();
            foreach (var row in chain)
            {
                if (row.Number != versions.Count + 1 || versions.Count > 0 && versions[^1].CreatedAtUtc > row.CreatedAtUtc ||
                    row.PublicationStatus != SourcePublicationStatus.Published || row.SafetyStatus != SourceSafetyStatus.FileValidated ||
                    row.Status != FileAssetStatus.Ready || row.PersonalClassId.HasValue || row.SizeBytes <= 0 ||
                    row.Sha256Hash is not { Length: 64 } digest || !digest.All(char.IsAsciiHexDigit) ||
                    row.CreatedByUserId != row.UploadedByUserId)
                    throw AiSourceSelection.Error(AiSourceErrorCodes.NotReady);
                if (kind == ScopedLearningSourceKind.ClassShared ? row.OrganizationId != actor.OrganizationId :
                    row.OrganizationId.HasValue || row.UploadedByUserId != actor.UserId)
                    throw Denied();
                versions.Add(new(row.Number, row.FileId, row.UploadedByUserId, row.UploadedByRole, digest.ToLowerInvariant(),
                    row.SizeBytes, row.ContentType, DateTime.SpecifyKind(row.CreatedAtUtc, DateTimeKind.Utc)));
            }
            publications.Add(new(requested.SourceId, requested.Version, last.Title, DateTime.SpecifyKind(published, DateTimeKind.Utc),
                versions.ToImmutable(), last.Creator));
            grants.Add(allocations.TryGetValue(requested.SourceId, out var allocation)
                ? ScopedLearningSourceService.Revision(new { last.Id, last.PublishedVersion, last.SourceStamp, last.VersionStamp,
                    last.FileStamp, AllocationId = allocation.Id, AllocationStamp = allocation.RowVersion })
                : ScopedLearningSourceService.Revision(new { last.Id, last.PublishedVersion, last.SourceStamp, last.VersionStamp, last.FileStamp }));
        }
        return new(publications.ToImmutable(), grants.ToImmutable());
    }
}
