using System.Text.Json.Serialization;
using MakanApp.Application.Identity;

namespace MakanApp.Application.Organization;

public sealed record SchoolSettingsResult(Guid OrganizationId, string Name, string? Description, string? Rules,
    string? ContactPhone, string? Address, DateTime? UpdatedAtUtc, string Version);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateSchoolSettingsCommand(string ExpectedVersion, string Name, string? Description = null,
    string? Rules = null, string? ContactPhone = null, string? Address = null);

public interface ISchoolSettingsStore
{
    Task<SchoolSettingsResult> ReadAsync(AccessContext actor, CancellationToken ct);
    Task<SchoolSettingsResult> UpdateAsync(AccessContext actor, UpdateSchoolSettingsCommand command, CancellationToken ct);
}

public sealed class SchoolSettingsService(SchoolManagementAccessResolver access, ISchoolSettingsStore store)
{
    public async Task<SchoolSettingsResult> ReadAsync(Guid userId, Guid sessionId, Guid organizationId, CancellationToken ct) =>
        await store.ReadAsync(await ResolveAsync(userId, sessionId, organizationId, ct), ct);

    public async Task<SchoolSettingsResult> UpdateAsync(Guid userId, Guid sessionId, Guid organizationId,
        UpdateSchoolSettingsCommand command, CancellationToken ct)
    {
        var actor = await ResolveAsync(userId, sessionId, organizationId, ct);
        string? normalizedPhone = null;
        if (!string.IsNullOrWhiteSpace(command.ContactPhone) &&
            (command.ContactPhone.Length > 64 || !PhoneNumberNormalizer.TryNormalize(command.ContactPhone, out normalizedPhone)))
            throw SchoolOnboardingValidation.Invalid("شمارهٔ تماس عمومی آموزشگاه معتبر نیست.");
        return await store.UpdateAsync(actor, command with { ContactPhone = normalizedPhone }, ct);
    }

    private async Task<AccessContext> ResolveAsync(Guid userId, Guid sessionId, Guid org, CancellationToken ct)
    {
        var actor = await access.ResolveAsync(userId, sessionId, ct);
        if (actor.OrganizationId != org)
            throw new OrganizationException(OrganizationErrorCodes.OrganizationNotFound, "آموزشگاه در دسترس نیست.");
        return actor;
    }
}
