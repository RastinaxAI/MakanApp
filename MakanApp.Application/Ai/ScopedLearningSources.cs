using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Organization;

namespace MakanApp.Application.Ai;

public enum ScopedLearningSourceKind { TeacherPrivate, ClassShared, StudentPersonal }

public sealed record ScopedSourcePrincipal(Guid UserId, Guid SessionId, Guid OrganizationId, Guid MembershipId,
    OrganizationRole Role, Guid? ClassId, Guid? StudentId, Guid? SelectedChildId);

public sealed record ScopedSourceFileVersion(int Number, Guid FileId, Guid UploadedByUserId, OrganizationRole? UploadedByRole,
    string Sha256, long SizeBytes, string ContentType, DateTime CreatedAtUtc);

public sealed record ScopedPublication(Guid SourceId, int Version, string Title, DateTime PublishedAtUtc,
    ImmutableArray<ScopedSourceFileVersion> Versions, Guid CreatedByUserId);

public sealed record ScopedSourceRead(ScopedSourcePrincipal Principal, string AuthorizationRevision,
    string ContentRevision, DateTimeOffset SessionExpiresAtUtc, ImmutableArray<ScopedPublication> Publications);

public interface IScopedLearningSourceStore
{
    Task<ScopedSourceRead> ReadAsync(Guid user, Guid session, ScopedLearningSourceKind kind,
        ImmutableArray<KnowledgeSourceVersion> selection, CancellationToken ct);
}

// فقط در فرایند Backend ساخته می‌شود؛ هیچ مجوز قابل‌انتقال یا دادهٔ دانلودی در این شیء وجود ندارد.
public sealed class ScopedSourceSnapshot
{
    internal ScopedSourceSnapshot(ScopedSourceRead read, ScopedLearningSourceKind kind,
        ImmutableArray<KnowledgeSourceVersion> selection, DateTimeOffset issued, DateTimeOffset expires)
    {
        Read = read;
        Kind = kind;
        Selection = selection;
        IssuedAtUtc = issued;
        ExpiresAtUtc = expires;
        SnapshotRevision = ScopedLearningSourceService.Revision(new { Contract = "scoped-source-manifest-v1",
            read.Principal, kind, selection, read.AuthorizationRevision, read.ContentRevision, issued, expires });
    }

    public ScopedSourceRead Read { get; }
    public ScopedLearningSourceKind Kind { get; }
    public ImmutableArray<KnowledgeSourceVersion> Selection { get; }
    public DateTimeOffset IssuedAtUtc { get; }
    public DateTimeOffset ExpiresAtUtc { get; }
    public string SnapshotRevision { get; }
}

public sealed class ScopedLearningSourceService(IScopedLearningSourceStore store, TimeProvider clock)
{
    public const int MaximumVersions = 256;
    private static readonly TimeSpan MaximumLifetime = TimeSpan.FromMinutes(5);

    public async Task<ScopedSourceSnapshot> PrepareAsync(Guid user, Guid session, ScopedLearningSourceKind kind,
        IReadOnlyCollection<KnowledgeSourceVersion> sources, CancellationToken ct)
    {
        if (user == Guid.Empty || session == Guid.Empty || !Enum.IsDefined(kind) || sources is null ||
            sources.Count is < 1 or > AiSourceSelection.MaximumSources ||
            sources.Any(x => x is null || x.SourceId == Guid.Empty || x.Version < 1) ||
            sources.Select(x => x.SourceId).Distinct().Count() != sources.Count)
            throw AiSourceSelection.Error(AiSourceErrorCodes.Invalid);

        var pins = sources.OrderBy(x => x.SourceId).ToImmutableArray();
        var issued = clock.GetUtcNow();
        var read = await store.ReadAsync(user, session, kind, pins, ct);
        var expires = issued + MaximumLifetime;
        if (read.SessionExpiresAtUtc < expires) expires = read.SessionExpiresAtUtc;
        EnsureFresh(issued, expires);
        return new(read, kind, pins, issued, expires);
    }

    public async Task RevalidateAsync(Guid user, Guid session, ScopedSourceSnapshot snapshot, CancellationToken ct)
    {
        if (snapshot.Read.Principal.UserId != user || snapshot.Read.Principal.SessionId != session)
            throw AiSourceSelection.Error(AiSourceErrorCodes.NotAllowed);
        EnsureFresh(snapshot.IssuedAtUtc, snapshot.ExpiresAtUtc);
        var current = await store.ReadAsync(user, session, snapshot.Kind, snapshot.Selection, ct);
        if (current.SessionExpiresAtUtc < snapshot.ExpiresAtUtc ||
            current.Principal != snapshot.Read.Principal ||
            current.AuthorizationRevision != snapshot.Read.AuthorizationRevision ||
            current.ContentRevision != snapshot.Read.ContentRevision)
            throw AiSourceSelection.Error(AiSourceErrorCodes.ContextMismatch);
        EnsureFresh(snapshot.IssuedAtUtc, snapshot.ExpiresAtUtc);
    }

    private void EnsureFresh(DateTimeOffset issued, DateTimeOffset expires)
    {
        var now = clock.GetUtcNow();
        if (now < issued || now >= expires) throw AiSourceSelection.Error(AiSourceErrorCodes.ContextMismatch);
    }

    public static string Revision<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
}
