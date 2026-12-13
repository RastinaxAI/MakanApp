using System.Text.Json;
using System.Text.Json.Serialization;
using MakanApp.Application.Ai;
using MakanApp.Domain.Organization;

namespace MakanApp.Infrastructure.Ai;

// قرارداد شبکه مستقل از مدل داخلی است. نشست فقط در بازخوانی Backend و اثرانگشت‌ها حضور دارد.
public sealed record WireBinding(string Version, Guid CorrelationId, Guid RequestId, string Mode,
    string Operation, int Sequence, string AuthorizationRevision, string ContentRevision, string SnapshotRevision);

public sealed record WirePrincipal(Guid ActorUserId, Guid OrganizationId, Guid MembershipId, string EffectiveRole,
    Guid? OrganizationPersonId, Guid? TeacherId, Guid? StudentId, Guid? SelectedChildId, Guid? SelectedClassId, Guid? SchoolId);

public sealed record WireFile(int Number, Guid FileId, Guid UploadedByUserId, string? UploadedByRole,
    string Sha256, long SizeBytes, string ContentType, DateTime CreatedAtUtc);

public sealed record WirePublication(Guid SourceId, int PublishedVersion, Guid CreatedByUserId, Guid? OwnerUserId,
    string Title, DateTime PublishedAtUtc, WireFile[] Versions);

public sealed record WirePublicationGrant(Guid SourceId, int PublishedVersion);

public sealed record WireAuthority(DateTime IssuedAtUtc, DateTime ExpiresAtUtc, string Kind, WirePrincipal Principal,
    string[] Relations, WirePublicationGrant[] AllowedPublications, WirePublication[] Publications)
{
    // فقط برای امکان خواندن نمونه‌های ثبت‌شدهٔ v1 در قرارداد قدیمی nullable است.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WireAdapterBinding? Adapter { get; init; }
}

// هر شاهد یک قطعهٔ متن با نشانی ارجاع به صفحه و نسخهٔ دقیق است. متن خام ایندکس بازگردانده نمی‌شود.
public sealed record WireEvidence(Guid SourceId, int PublishedVersion, Guid FileId, string Sha256,
    string IndexRevision, string ExtractedTextSha256, string ChunkId, string ChunkSha256, int Page, bool RequiresVisualContext);

public sealed record ScopedWireRequest(WireBinding Binding, WireAuthority Authority, string? Question, WireEvidence[] Evidence);
public sealed record ScopedWireResponse(WireBinding Binding, string State, string? Text, WireEvidence[] Evidence);
public sealed record ScopedWireError(string Version, Guid? CorrelationId, Guid? RequestId, string Code);

public static class ScopedWireContract
{
    public const string Version = "scoped-v1.1";
    public const string Route = "/internal/scoped-learning-sources/v1/exchange";
    public const int MaxBytes = 1_048_576;
    public const int MaxFrames = 256;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 16
    };

    public static byte[] Encode(ScopedWireRequest request)
    {
        if (request.Binding.Version == Version && request.Authority.Adapter is null)
            throw AiSourceSelection.Error(AiSourceErrorCodes.Invalid);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(request, Options);
        if (bytes.Length > MaxBytes) throw AiSourceSelection.Error(AiSourceErrorCodes.Invalid);
        return bytes;
    }

    public static T Decode<T>(byte[] bytes) where T : class =>
        JsonSerializer.Deserialize<T>(bytes, Options) ?? throw Invalid();

    public static WireAuthority Map(ScopedSourceSnapshot snapshot)
    {
        var p = snapshot.Read.Principal;
        var shared = snapshot.Kind == ScopedLearningSourceKind.ClassShared;
        string[] relations = (snapshot.Kind, p.Role) switch
        {
            (ScopedLearningSourceKind.ClassShared, OrganizationRole.Manager) => ["manager_class"],
            (ScopedLearningSourceKind.ClassShared, OrganizationRole.Teacher) => ["teacher_assignment"],
            (ScopedLearningSourceKind.ClassShared, OrganizationRole.Student) => ["student_enrollment"],
            (ScopedLearningSourceKind.ClassShared, OrganizationRole.Parent) => ["parent_child", "parent_selected_class"],
            (ScopedLearningSourceKind.TeacherPrivate, OrganizationRole.Teacher) or
            (ScopedLearningSourceKind.StudentPersonal, OrganizationRole.Student) => ["private_ownership"],
            _ => throw AiSourceSelection.Error(AiSourceErrorCodes.NotAllowed)
        };
        if (shared && p.ClassId is null || (p.Role == OrganizationRole.Student) != p.StudentId.HasValue ||
            (p.Role == OrganizationRole.Parent) != p.SelectedChildId.HasValue ||
            snapshot.Read.Publications.IsDefaultOrEmpty)
            throw AiSourceSelection.Error(AiSourceErrorCodes.NotAllowed);

        // تطبیق دقیق پین‌ها حتی اگر Store در آینده از پیاده‌سازی دیگری استفاده کند.
        if (snapshot.Read.Publications.Length != snapshot.Selection.Length ||
            !snapshot.Read.Publications.Select(p => (p.SourceId, p.Version))
                .SequenceEqual(snapshot.Selection.Select(x => (x.SourceId, x.Version))) ||
            snapshot.Read.Publications.Any(s => s.CreatedByUserId == Guid.Empty || s.Versions.IsDefaultOrEmpty ||
                s.PublishedAtUtc > snapshot.IssuedAtUtc.UtcDateTime || s.Versions.Length != s.Version ||
                s.Versions.Where((v, i) => v.Number != i + 1 || v.CreatedAtUtc > snapshot.IssuedAtUtc.UtcDateTime ||
                    v.UploadedByRole.HasValue && !Enum.IsDefined(v.UploadedByRole.Value)).Any()))
            throw AiSourceSelection.Error(AiSourceErrorCodes.NotReady);

        var principal = new WirePrincipal(p.UserId, p.OrganizationId, p.MembershipId, p.Role.ToString(),
            p.StudentId, p.Role == OrganizationRole.Teacher ? p.MembershipId : null, p.StudentId, p.SelectedChildId, p.ClassId, null);
        var publications = snapshot.Read.Publications.Select(s => new WirePublication(s.SourceId, s.Version,
            s.CreatedByUserId, shared ? null : p.UserId, s.Title, s.PublishedAtUtc,
            s.Versions.Select(v => new WireFile(v.Number, v.FileId, v.UploadedByUserId, v.UploadedByRole?.ToString(),
                v.Sha256, v.SizeBytes, v.ContentType, v.CreatedAtUtc)).ToArray())).ToArray();
        return new(snapshot.IssuedAtUtc.UtcDateTime, snapshot.ExpiresAtUtc.UtcDateTime,
            snapshot.Kind.ToString(), principal, relations,
            publications.Select(x => new WirePublicationGrant(x.SourceId, x.PublishedVersion)).ToArray(), publications)
            { Adapter = WireAdapterBinding.FromSnapshot(snapshot) };
    }

    public static void ValidateEvidence(WireAuthority authority, WireEvidence[] evidence)
    {
        if (evidence.Length is < 1 or > 256) throw Invalid();
        var seen = new HashSet<(Guid, string)>();
        var sources = authority.Publications.ToDictionary(x => x.SourceId);
        var indexes = new Dictionary<Guid, (string, string)>();
        foreach (var item in evidence)
        {
            if (item is null || !sources.TryGetValue(item.SourceId, out var source) ||
                source.PublishedVersion != item.PublishedVersion || source.Versions[^1].FileId != item.FileId ||
                source.Versions[^1].Sha256 != item.Sha256 || item.Page < 1 ||
                !Digest(item.ExtractedTextSha256) || !Digest(item.ChunkSha256) ||
                !Key(item.IndexRevision) || !Key(item.ChunkId) || !seen.Add((item.SourceId, item.ChunkId)))
                throw Invalid();
            var identity = (item.IndexRevision, item.ExtractedTextSha256);
            if (!indexes.TryAdd(item.SourceId, identity) && indexes[item.SourceId] != identity) throw Invalid();
        }
        if (indexes.Count != sources.Count) throw Invalid();
    }

    private static bool Digest(string value) => value.Length == 64 && value.All(char.IsAsciiHexDigitLower);
    private static bool Key(string value) => value.Length is >= 1 and <= 128 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');

    internal static AiServiceException Invalid() => AiSourceSelection.Error(AiServiceErrorCodes.ResponseInvalid);
}
