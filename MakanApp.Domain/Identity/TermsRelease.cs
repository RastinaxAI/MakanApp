namespace MakanApp.Domain.Identity;

public sealed class TermsRelease
{
    private TermsRelease() { }
    public Guid Id { get; private set; }
    public string TermsVersion { get; private set; } = null!;
    public string PrivacyVersion { get; private set; } = null!;
    public string TermsText { get; private set; } = null!;
    public string PrivacyText { get; private set; } = null!;
    public DateTime EffectiveAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }

    public static TermsRelease Draft(string termsVersion, string privacyVersion, string termsText,
        string privacyText, DateTime effectiveAtUtc, DateTime now)
    {
        if (effectiveAtUtc.Kind != DateTimeKind.Utc || now.Kind != DateTimeKind.Utc ||
            effectiveAtUtc == default || !VersionValid(termsVersion) || !VersionValid(privacyVersion) ||
            !DocumentValid(termsText) || !DocumentValid(privacyText))
            throw new ArgumentException("متن، نسخه یا تاریخ اثر معتبر نیست.");
        return new() { Id = Guid.NewGuid(), TermsVersion = termsVersion, PrivacyVersion = privacyVersion,
            TermsText = termsText, PrivacyText = privacyText, EffectiveAtUtc = effectiveAtUtc, CreatedAtUtc = now };
    }

    private static bool VersionValid(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 64 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
    private static bool DocumentValid(string value) => !string.IsNullOrWhiteSpace(value) &&
        value.Length <= 100_000 && !value.Contains('\0');

    public void Publish(DateTime now)
    {
        if (now.Kind != DateTimeKind.Utc || now < CreatedAtUtc) throw new ArgumentException("زمان انتشار معتبر نیست.");
        PublishedAtUtc ??= now;
    }

    public bool IsEffective(DateTime now) => PublishedAtUtc <= now && EffectiveAtUtc <= now;
}

public sealed class TermsAcceptance
{
    private TermsAcceptance() { }
    public Guid UserId { get; private set; }
    public Guid ReleaseId { get; private set; }
    public DateTime AcceptedAtUtc { get; private set; }

    public static TermsAcceptance Accept(Guid userId, TermsRelease release, DateTime now)
    {
        if (userId == Guid.Empty || now.Kind != DateTimeKind.Utc || !release.IsEffective(now))
            throw new InvalidOperationException("نسخه برای پذیرش معتبر نیست.");
        return new() { UserId = userId, ReleaseId = release.Id, AcceptedAtUtc = now };
    }
}
