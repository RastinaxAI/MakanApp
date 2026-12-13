using System.Security.Cryptography;
using System.Text;
using MakanApp.Application.Ai;

namespace MakanApp.Infrastructure.Ai;

// کلیدهای متنی نمایش قطعی همان پین هستند. این رکورد مجوز انتشار مستقل یا دسترسی به فایل نمی‌سازد.
public sealed record WireSourceBinding(Guid SourceId, int PublishedVersion, Guid SourceAssetId, string PublicationId,
    string[] SourceVersionIds, Guid? PrivateOwnerUserId, Guid? PrivateOrganizationId, Guid? PrivateMembershipId,
    Guid? PrivateLearnerId);

public sealed record WireAdapterBinding(string SessionBindingId, DateTime EffectiveSessionExpiresAtUtc,
    WireSourceBinding[] Bindings)
{
    internal static WireAdapterBinding FromSnapshot(ScopedSourceSnapshot snapshot)
    {
        var p = snapshot.Read.Principal;
        var shared = snapshot.Kind == ScopedLearningSourceKind.ClassShared;
        // مرجع یک‌طرفه فقط در عمر همین snapshot قابل مقایسه است و جای بازخوانی نشست را نمی‌گیرد.
        var input = $"{ScopedWireContract.Version}|{p.UserId:D}|{p.SessionId:D}|{snapshot.SnapshotRevision}";
        var session = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
        var bindings = snapshot.Read.Publications.Select(source => new WireSourceBinding(
            source.SourceId, source.Version, source.SourceId, Key(source.SourceId, source.Version),
            source.Versions.Select(v => Key(source.SourceId, v.Number)).ToArray(),
            shared ? null : p.UserId, shared ? null : p.OrganizationId,
            shared ? null : p.MembershipId, shared ? null : p.StudentId)).ToArray();
        return new(session, snapshot.Read.SessionExpiresAtUtc.UtcDateTime, bindings);
    }

    private static string Key(Guid source, int number) => FormattableString.Invariant($"{source:D}:{number}");
}
