using MakanApp.Application.Academic;
using MakanApp.Application.Knowledge;
using MakanApp.Application.Organization;
using MakanApp.Application.Storage;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Storage;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Knowledge;

public sealed partial class EfEducationalSourceStore
{
    public async Task<EducationalSourceResult> GetAsync(SourceActor actor, Guid id, int? revision, CancellationToken ct,
        Guid? allocationClassId = null)
    {
        if (revision is < 1) throw Error(SourceErrorCodes.Invalid);
        var source = await db.EducationalSources.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct) ?? throw Error(SourceErrorCodes.NotFound);
        var writer = await Writer(actor, source, ct);
        var native = writer || await Reader(actor, source, ct);
        var useTarget = allocationClassId.HasValue && source.Scope == EducationalSourceScope.Class && source.ClassId != allocationClassId;
        var allocation = !native || useTarget ? await FindClassAllocationAsync(actor, source, revision, allocationClassId, ct) : null;
        if (!native && allocation is null) throw Error(SourceErrorCodes.NotFound);
        writer = writer && allocation is null;
        var number = revision ?? allocation?.SourceVersion ?? (writer ? source.CurrentVersion : source.PublishedVersion);
        var version = await db.EducationalSourceVersions.AsNoTracking().SingleOrDefaultAsync(v => v.SourceId == id && v.Number == number, ct) ?? throw Error(SourceErrorCodes.NotFound);
        if (!writer && version.PublicationStatus != SourcePublicationStatus.Published) throw Error(SourceErrorCodes.NotFound);
        return WithAllocation(await Result(actor, source, version, writer, ct), allocation);
    }

    private async Task<EducationalSourceAllocation?> FindClassAllocationAsync(SourceActor actor, EducationalSource source, int? revision,
        Guid? classId, CancellationToken ct)
    {
        var context = actor.Organization;
        if (context?.OrganizationId is not Guid org || source.OrganizationId != org ||
            context.ActiveRole is not (OrganizationRole.Manager or OrganizationRole.Teacher or OrganizationRole.Student) ||
            !actor.RequiresSelectedWorkspace && classId is null ||
            revision.HasValue && revision != source.PublishedVersion ||
            !await IsAllocationSessionCurrentAsync(actor, ct))
            return null;
        var grants = await EducationalSourceAllocationQuery.ActiveClassGrants(db, org)
            .Where(a => a.SourceId == source.Id && a.SourceVersion == source.PublishedVersion &&
                (!classId.HasValue || a.ClassId == classId))
            .OrderBy(a => a.Id).ToArrayAsync(ct);
        foreach (var grant in grants)
        {
            var target = grant.ClassId!.Value;
            if (context.ActiveRole == OrganizationRole.Student
                ? await school.CanStudyClassAsync(context, target, ct)
                : await school.CanManageClassAsync(context, target, ct))
                return grant;
        }
        return null;
    }

    private static EducationalSourceResult WithAllocation(EducationalSourceResult result, EducationalSourceAllocation? allocation) =>
        allocation is null ? result : result with
        {
            Allocation = new(allocation.Id, allocation.ClassId!.Value, allocation.SourceVersion),
            AllocationStamp = Convert.ToBase64String(allocation.RowVersion)
        };

    public async Task<SourcePage> ListAsync(SourceActor actor, SourceCatalogQuery query, bool libraryManagement, CancellationToken ct)
    {
        var scope = query.Scope;
        var queryable = db.EducationalSources.AsNoTracking().Where(s => s.Scope == scope);
        var drafts = scope == EducationalSourceScope.Personal;
        var selectedClass = scope == EducationalSourceScope.Class ? query.ClassId : null;
        if (scope == EducationalSourceScope.Personal)
        {
            var owner = await PrivateOwnerAsync(actor, ct);
            queryable = queryable.Where(s => s.OwnerUserId == actor.UserId);
            queryable = owner is null ? queryable.Where(s => s.PrivateKind == null)
                : queryable.Where(s => s.PrivateKind == null || s.PrivateKind == owner.Kind && s.PrivateOrganizationId == owner.Organization &&
                    s.PrivateMembershipId == owner.Membership && s.PrivateLearnerId == owner.Learner);
        }
        else if (scope == EducationalSourceScope.Library)
        {
            if (libraryManagement && !await LibraryManager(actor.UserId, ct)) throw Error(SourceErrorCodes.NotAllowed);
            drafts = libraryManagement;
            if (!drafts) queryable = queryable.Where(s => s.Visibility == SourceVisibility.Public && s.Status == EducationalSourceStatus.Active && s.PublishedVersion != null);
        }
        else
        {
            var context = actor.Organization;
            if (context?.OrganizationId is not Guid org) throw Error(SourceErrorCodes.NotFound);
            queryable = queryable.Where(s => s.OrganizationId == org && s.ClassId == query.ClassId);
            drafts = scope == EducationalSourceScope.Organization ? await school.CanManageOrganizationAsync(context, ct)
                : await school.CanManageClassAsync(context, query.ClassId!.Value, ct);
            if (!drafts && (scope != EducationalSourceScope.Class || !await school.CanStudyClassAsync(context, query.ClassId!.Value, ct))) throw Error(SourceErrorCodes.NotFound);
            if (selectedClass.HasValue && await IsAllocationSessionCurrentAsync(actor, ct))
            {
                var allocated = EducationalSourceAllocationQuery.ActiveClassGrants(db, org)
                    .Where(a => a.ClassId == selectedClass).Select(a => a.SourceId);
                queryable = db.EducationalSources.AsNoTracking().Where(s => s.OrganizationId == org &&
                    (s.Scope == EducationalSourceScope.Class && s.ClassId == selectedClass || allocated.Contains(s.Id)));
            }
            if (!drafts) queryable = queryable.Where(s => s.Status == EducationalSourceStatus.Active && s.PublishedVersion != null);
        }
        if (query.Status.HasValue) queryable = queryable.Where(s => s.Status == query.Status);
        var versions = db.EducationalSourceVersions.AsNoTracking();
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : EducationalSourceVersion.NormalizeTitle(query.Search);
        var list = from source in queryable
                   join version in versions on new
                   {
                       SourceId = source.Id,
                       Number = drafts && (!selectedClass.HasValue || source.ClassId == selectedClass)
                           ? (int?)source.CurrentVersion : source.PublishedVersion
                   }
                       equals new { version.SourceId, Number = (int?)version.Number }
                   where (search == null || version.NormalizedTitle.Contains(search)) && (!query.SourceType.HasValue || version.SourceType == query.SourceType)
                   select new { Source = source, Version = version };
        var count = await list.CountAsync(ct);
        var rows = await list.OrderByDescending(x => x.Source.CreatedAtUtc).ThenBy(x => x.Source.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        var items = new List<EducationalSourceResult>();
        foreach (var row in rows)
        {
            if (selectedClass.HasValue && row.Source.ClassId != selectedClass)
            {
                var allocation = await FindClassAllocationAsync(actor, row.Source, row.Version.Number, selectedClass, ct);
                if (allocation is not null)
                    items.Add(WithAllocation(await Result(actor, row.Source, row.Version, false, ct), allocation));
                continue;
            }
            items.Add(await Result(actor, row.Source, row.Version, await Writer(actor, row.Source, ct), ct));
        }
        return new(query.Page, query.PageSize, count, items);
    }
    private async Task<EducationalSourceResult> Result(SourceActor actor, EducationalSource source, EducationalSourceVersion revision, bool writer, CancellationToken ct)
    {
        var file = await db.FileAssets.AsNoTracking().SingleAsync(f => f.Id == revision.FileAssetId, ct);
        var ready = file.Status == FileAssetStatus.Ready;
        var safety = file.Status == FileAssetStatus.Rejected ? SourceSafetyStatus.Rejected
            : ready && revision.SafetyStatus == SourceSafetyStatus.PendingValidation ? SourceSafetyStatus.FileValidated : revision.SafetyStatus;
        var sourceReady = source.Status == EducationalSourceStatus.Active && ready && safety == SourceSafetyStatus.FileValidated;
        var download = sourceReady && (source.Scope != EducationalSourceScope.Library || writer);
        var current = revision.Number == source.CurrentVersion;
        var editable = writer && current && source.Status == EducationalSourceStatus.Active && revision.PublicationStatus == SourcePublicationStatus.Draft;
        return new(source.Id, source.Scope, source.OwnerUserId, source.OrganizationId, source.ClassId, source.Status, source.Visibility,
            writer ? source.CurrentVersion : source.PublishedVersion ?? revision.Number, source.PublishedVersion, revision.Number, revision.Title, revision.Description, revision.SourceType, revision.PublicationStatus,
            safety, revision.ProcessingStatus, revision.ProcessingFailureCode, ready, sourceReady, false,
            new SourceCapabilities(true, editable, editable && sourceReady, writer && source.Status == EducationalSourceStatus.Active, download, false)
            { CanCreateVersion = writer && source.Status == EducationalSourceStatus.Active,
                CanChangeVisibility = writer && source.Scope == EducationalSourceScope.Library && source.Status == EducationalSourceStatus.Active },
            source.Scope == EducationalSourceScope.Library && !writer ? null : new SourceFileMetadata(file.Id, file.OriginalFileName, file.ContentType, file.SizeBytes, file.Status.ToString()),
            source.CreatedByUserId, source.CreatedAtUtc, revision.PublishedAtUtc, Convert.ToBase64String(source.RowVersion)) { PrivateKind = source.PrivateKind };
    }
    public async Task<FileDownloadResult> DownloadAsync(SourceActor actor, Guid id, int? revision, CancellationToken ct)
    {
        var result = await GetAsync(actor, id, revision, ct);
        if (!result.Capabilities.CanDownload) throw Error(result.Scope == EducationalSourceScope.Library ? SourceErrorCodes.NotAllowed : SourceErrorCodes.NotReady);
        var file = await db.FileAssets.AsNoTracking().SingleAsync(f => f.Id == result.File!.FileAssetId, ct);
        if (result.Allocation is { } grant)
        {
            var current = await GetAsync(actor, id, result.Revision, ct, grant.ClassId);
            if (current.Allocation != grant || current.AllocationStamp != result.AllocationStamp || !current.Capabilities.CanDownload)
                throw Error(SourceErrorCodes.NotFound);
        }
        var stream = await storage.OpenReadAsync(file.StorageKey, ct);
        return new(stream, file.ContentType, file.OriginalFileName, file.SizeBytes);
    }
    public async Task<bool> CanReadFileAsync(Guid fileId, AccessContext context, CancellationToken ct)
    {
        var versions = await db.EducationalSourceVersions.AsNoTracking().Where(v => v.FileAssetId == fileId).Select(v => new { v.SourceId, v.Number }).ToArrayAsync(ct);
        var actor = new SourceActor(context.UserId, context.SessionId, context, context);
        foreach (var version in versions)
        {
            try { if ((await GetAsync(actor, version.SourceId, version.Number, ct)).Capabilities.CanDownload) return true; }
            catch (EducationalSourceException e) when (e.Code == SourceErrorCodes.NotFound) { }
        }
        return false;
    }
}
