using System.Data;
using System.Text.Json;
using MakanApp.Application.Organization;
using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Persistence;
using MakanApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;
using School = MakanApp.Domain.Organization.Organization;

namespace MakanApp.Infrastructure.Organization;

public sealed class EfSchoolSettingsStore(MakanDbContext db, IOrganizationPersonStore audit,
    RealtimeInvalidationWriter realtime, OfficialSpaceEventWriter officialSpaces, TimeProvider clock) : ISchoolSettingsStore
{
    public async Task<SchoolSettingsResult> ReadAsync(AccessContext actor, CancellationToken ct)
    {
        var settings = await SchoolManagerAccess.ManagedSchool(db, actor, clock.GetUtcNow().UtcDateTime)
            .AsNoTracking().SingleOrDefaultAsync(ct) ?? throw SchoolManagerAccess.ManagerRequired();
        return Map(settings);
    }

    public async Task<SchoolSettingsResult> UpdateAsync(AccessContext actor, UpdateSchoolSettingsCommand command, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var school = await SchoolManagerAccess.LockAsync(db, actor, now, ct);
        SchoolOnboardingValidation.Version(school.RowVersion, command.ExpectedVersion);
        IReadOnlyCollection<string> fields;
        try { fields = school.UpdateSettings(command.Name, command.Description, command.Rules, command.ContactPhone, command.Address, now); }
        catch (ArgumentException e) { throw SchoolOnboardingValidation.Invalid(e.Message); }
        if (fields.Count != 0)
        {
            await audit.AuditAsync(actor, "organization.settings.update", "Organization", school.Id, "ویرایش مشخصات آموزشگاه",
                now, null, JsonSerializer.Serialize(new { changedFields = fields }), ct);
            await officialSpaces.CaptureSchoolAsync(ct);
            await realtime.CaptureSchoolAsync(ct);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return Map(school);
    }

    private static SchoolSettingsResult Map(School school) => new(school.Id, school.Name, school.Description, school.Rules,
        school.ContactPhone, school.Address, school.SettingsUpdatedAtUtc is DateTime value ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : null,
        Convert.ToBase64String(school.RowVersion));
}
