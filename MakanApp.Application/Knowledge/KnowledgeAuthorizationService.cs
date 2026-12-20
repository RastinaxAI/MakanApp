using System.Security.Cryptography;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Commerce;
using MakanApp.Application.Organization;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;

namespace MakanApp.Application.Knowledge;

public sealed record KnowledgeAuthorizedSources(SourceActor Actor, IReadOnlyList<EducationalSourceResult> Sources,
    IReadOnlyList<KnowledgeSourceVersion> Versions, AiQuotaPreflightCommand Commerce)
{
    internal bool HasSameSourceAuthority(KnowledgeAuthorizedSources other) =>
        Sources.Select(s => (s.SourceId, s.Revision, s.Version, s.File?.FileAssetId, s.Allocation, s.AllocationStamp))
            .SequenceEqual(other.Sources.Select(s => (s.SourceId, s.Revision, s.Version, s.File?.FileAssetId, s.Allocation, s.AllocationStamp)));
}

public sealed class KnowledgeAuthorizationService(IAccountOperationContextResolver accounts, IAccessContextResolver contexts,
    IEducationalSourceStore sources, IAiSourceSelectionStore pins, AiUsageOptions aiUsage)
{
    public async Task<KnowledgeAuthorizedSources> ResolveAsync(Guid user, Guid session,
        IReadOnlyList<KnowledgeSourceVersion>? requested, AiPayerSelection? payer, CancellationToken ct)
        => await ResolveCoreAsync(user, session, requested, payer, false, ct);

    public Task<KnowledgeAuthorizedSources> ResolveForChatAsync(Guid user, Guid session,
        IReadOnlyList<KnowledgeSourceVersion> requested, AiPayerSelection? payer, CancellationToken ct) =>
        ResolveCoreAsync(user, session, requested, payer, true, ct);

    public async Task<IReadOnlyList<KnowledgeSourceVersion>> PublishedVersionsAsync(Guid user, Guid session,
        IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var account = await accounts.PersonalAsync(user, session, ct);
        var context = await contexts.ResolveAsync(user, session, ct);
        var actor = new SourceActor(user, session, account, context.WorkspaceType == WorkspaceType.Organization ? context : null) { UsesAssistantContext = true };
        var versions = new List<KnowledgeSourceVersion>();
        foreach (var id in ids)
        {
            var source = await sources.GetAsync(actor, id, null, ct, actor.Organization?.AssistantClassId);
            RequireAllocationClass(source, actor.Organization?.AssistantClassId);
            versions.Add(new(id, source.PublishedVersion ?? source.Revision));
        }
        return versions;
    }

    internal Task<KnowledgeAuthorizedSources> RecheckHistoryAsync(Guid user, Guid session,
        IReadOnlyList<KnowledgeSourceVersion> requested, AiPayerSelection? payer, CancellationToken ct) =>
        ResolveCoreAsync(user, session, requested, payer, false, ct, readOnly: true);

    private async Task<KnowledgeAuthorizedSources> ResolveCoreAsync(Guid user, Guid session,
        IReadOnlyList<KnowledgeSourceVersion>? requested, AiPayerSelection? payer, bool allowPending, CancellationToken ct, bool readOnly = false)
    {
        if (requested is null || requested.Count is < 1 or > AiSourceSelection.MaximumSources ||
            requested.Any(x => x is null || x.SourceId == Guid.Empty || x.Version < 1) ||
            requested.Select(x => x.SourceId).Distinct().Count() != requested.Count || payer.HasValue && !Enum.IsDefined(payer.Value))
            throw new AiKnowledgeException(KnowledgeErrorCodes.InvalidRequest, 422);
        payer = aiUsage.NormalizePayer(payer);
        var account = await accounts.PersonalAsync(user, session, ct);
        var current = readOnly
            ? await AssistantContextResolver.ResolveForReadAsync(contexts, user, session, ct)
            : await contexts.ResolveAsync(user, session, ct);
        var organization = current.WorkspaceType == WorkspaceType.Organization ? current : null;
        var actor = new SourceActor(user, session, account, organization) { UsesAssistantContext = true };
        var results = new List<EducationalSourceResult>();
        foreach (var version in requested.OrderBy(x => x.SourceId))
        {
            var source = await sources.GetAsync(actor, version.SourceId, version.Version, ct, organization?.AssistantClassId);
            RequireAllocationClass(source, organization?.AssistantClassId);
            if (organization?.AssistantClassId is Guid selectedClass && source.Scope == EducationalSourceScope.Class &&
                (source.Allocation?.ClassId ?? source.ClassId) != selectedClass ||
                source.PrivateKind.HasValue || source.Scope == EducationalSourceScope.Library || !source.Capabilities.CanRead ||
                source.Scope == EducationalSourceScope.Personal && source.OwnerUserId != user ||
                source.Scope is EducationalSourceScope.Class or EducationalSourceScope.Organization &&
                    (organization?.OrganizationId is null || organization.OrganizationId != source.OrganizationId))
                throw new EducationalSourceException(SourceErrorCodes.NotFound);
            if (source.Status != EducationalSourceStatus.Active)
                throw new EducationalSourceException(SourceErrorCodes.NotReady);
            if (!allowPending && (source.PublicationStatus != SourcePublicationStatus.Published ||
                !source.SourceReady || !source.FileReady || source.SafetyStatus != SourceSafetyStatus.FileValidated ||
                !source.Capabilities.CanDownload))
                throw new EducationalSourceException(SourceErrorCodes.NotReady);
            if (source.Revision != version.Version) throw new EducationalSourceException(SourceErrorCodes.NotFound);
            results.Add(source);
        }
        var quota = organization is null ? new AiQuotaPreflightCommand(CommerceContextType.Personal, user, payer)
            : new AiQuotaPreflightCommand(CommerceContextType.Organization, organization.OrganizationId, payer);
        return new(actor, results, results.Select(x => new KnowledgeSourceVersion(x.SourceId, x.Revision)).ToArray(), quota);
    }

    public async Task PinAsync(KnowledgeAuthorizedSources authorized, Guid operation, object payload, CancellationToken ct)
    {
        if (operation == Guid.Empty) throw new AiKnowledgeException(KnowledgeErrorCodes.InvalidRequest, 422);
        var hash = Fingerprint(authorized, payload);
        var old = await pins.FindPinnedAsync(authorized.Actor.UserId, operation, hash, ct);
        if (old is not null && !old.OrderBy(x => x.SourceId).Select(x => new KnowledgeSourceVersion(x.SourceId, x.Number)).SequenceEqual(authorized.Versions))
            throw AiSourceSelection.Error(AiSourceErrorCodes.OperationConflict);
        var saved = await pins.PinAsync(authorized.Actor.UserId, operation, hash,
            authorized.Versions.Select(x => new AiSourceVersionIdentity(x.SourceId, x.Version)).ToArray(), ct);
        if (!saved.Pins.OrderBy(x => x.SourceId).Select(x => new KnowledgeSourceVersion(x.SourceId, x.Number)).SequenceEqual(authorized.Versions))
            throw AiSourceSelection.Error(AiSourceErrorCodes.OperationConflict);
    }

    public async Task ReauthorizeAsync(KnowledgeAuthorizedSources before, CancellationToken ct)
    {
        var current = await ResolveAsync(before.Actor.UserId, before.Actor.SessionId, before.Versions, before.Commerce.Payer, ct);
        if (before.Actor.Account != current.Actor.Account || before.Actor.Organization != current.Actor.Organization ||
            !before.HasSameSourceAuthority(current))
            throw AiSourceSelection.Error(AiSourceErrorCodes.ContextMismatch);
    }

    // برای استفاده از تخصیص در دستیار، همان کلاس باید بافت تأییدشدهٔ عملیات باشد.
    private static void RequireAllocationClass(EducationalSourceResult source, Guid? classId)
    {
        if (source.Allocation is { } grant && grant.ClassId != classId)
            throw new EducationalSourceException(SourceErrorCodes.NotFound);
    }

    public static byte[] Fingerprint(KnowledgeAuthorizedSources context, object payload) => SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        Kind = "knowledge-v1", context.Actor.UserId, context.Actor.Organization?.OrganizationId,
        context.Actor.Organization?.MembershipId, context.Actor.Organization?.ActiveRole, context.Commerce,
        context.Versions, Payload = payload
    }));
}
