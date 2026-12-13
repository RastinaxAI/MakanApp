using System.Text.Json.Serialization;
using MakanApp.Domain.Identity;

namespace MakanApp.Application.Identity;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AcceptTermsCommand(Guid ReleaseId);
public sealed record CreateTermsCommand(string TermsVersion, string PrivacyVersion, string TermsText,
    string PrivacyText, DateTimeOffset EffectiveAtUtc);
public sealed record TermsDocument(Guid Id, string TermsVersion, string PrivacyVersion, string TermsText,
    string PrivacyText, DateTime EffectiveAtUtc, DateTime? PublishedAtUtc);
public sealed record TermsStatus(TermsDocument? Current, DateTime? AcceptedAtUtc)
{
    public bool Accepted => AcceptedAtUtc.HasValue;
}

public interface ITermsStore
{
    Task<TermsStatus> CurrentAsync(Guid user, Guid? accept, CancellationToken ct);
    Task<TermsDocument> ManageAsync(SessionIdentity actor, TermsRelease? draft, Guid? publish,
        string correlation, CancellationToken ct);
    Task<IReadOnlyList<TermsDocument>> ListAsync(SessionIdentity actor, int page, CancellationToken ct);
}

public sealed class TermsService(ITermsStore store, TimeProvider clock)
{
    public Task<TermsStatus> CurrentAsync(Guid user, CancellationToken ct) => store.CurrentAsync(user, null, ct);

    public Task<TermsStatus> AcceptAsync(Guid user, AcceptTermsCommand command, CancellationToken ct) =>
        command.ReleaseId == Guid.Empty ? throw Invalid() : store.CurrentAsync(user, command.ReleaseId, ct);

    public Task<TermsDocument> CreateAsync(SessionIdentity actor, CreateTermsCommand command, string correlation, CancellationToken ct)
    {
        TermsRelease draft;
        try
        {
            draft = TermsRelease.Draft(command.TermsVersion, command.PrivacyVersion, command.TermsText,
                command.PrivacyText, command.EffectiveAtUtc.UtcDateTime, clock.GetUtcNow().UtcDateTime);
        }
        catch (ArgumentException) { throw Invalid(); }
        return store.ManageAsync(actor, draft, null, correlation, ct);
    }

    public Task<TermsDocument> PublishAsync(SessionIdentity actor, Guid id, string correlation, CancellationToken ct) =>
        id == Guid.Empty ? throw Invalid() : store.ManageAsync(actor, null, id, correlation, ct);

    public Task<IReadOnlyList<TermsDocument>> ListAsync(SessionIdentity actor, int page, CancellationToken ct) =>
        page is < 1 or > 10000 ? throw Invalid() : store.ListAsync(actor, page, ct);

    private static IdentityException Invalid() => new(IdentityErrorCodes.TermsInvalid, "نسخه، متن یا ورودی شرایط معتبر نیست.");
}
