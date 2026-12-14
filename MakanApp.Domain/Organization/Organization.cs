namespace MakanApp.Domain.Organization;

public sealed class Organization
{
    private Organization()
    {
    }

    private Organization(Guid id, string name, DateTime createdAtUtc)
    {
        Id = id;
        Name = name;
        Status = OrganizationStatus.Active;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public const int MaximumNameLength = 200;
    public const int MaximumDescriptionLength = 4000;
    public const int MaximumRulesLength = 4000;
    public const int MaximumAddressLength = 500;
    public const int MaximumContactPhoneLength = 32;

    public string? Description { get; private set; }
    public string? Rules { get; private set; }
    public string? ContactPhone { get; private set; }
    public string? Address { get; private set; }
    public DateTime? SettingsUpdatedAtUtc { get; private set; }

    public OrganizationStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsActive => Status == OrganizationStatus.Active;

    public static Organization Create(string name, DateTime createdAtUtc)
    {
        var normalizedName = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedName) || normalizedName.Length > MaximumNameLength)
        {
            throw new ArgumentException("نام سازمان معتبر نیست.", nameof(name));
        }

        return new Organization(Guid.NewGuid(), normalizedName, createdAtUtc);
    }

    public IReadOnlyCollection<string> UpdateSettings(string name, string? description, string? rules,
        string? normalizedContactPhone, string? address, DateTime nowUtc)
    {
        if (!IsActive) throw new InvalidOperationException("آموزشگاه برای تغییر مشخصات فعال نیست.");
        if (nowUtc.Kind != DateTimeKind.Utc || nowUtc < CreatedAtUtc || nowUtc < SettingsUpdatedAtUtc)
            throw new ArgumentException("زمان معتبر برای ویرایش لازم است.");
        var title = Optional(name, MaximumNameLength) ?? throw new ArgumentException("نام نمایشی الزامی است.");
        var nextDescription = Optional(description, MaximumDescriptionLength);
        var nextRules = Optional(rules, MaximumRulesLength);
        var nextPhone = Optional(normalizedContactPhone, MaximumContactPhoneLength);
        var nextAddress = Optional(address, MaximumAddressLength);
        var changed = new List<string>(5);
        if (Name != title) changed.Add(nameof(Name));
        if (Description != nextDescription) changed.Add(nameof(Description));
        if (Rules != nextRules) changed.Add(nameof(Rules));
        if (ContactPhone != nextPhone) changed.Add(nameof(ContactPhone));
        if (Address != nextAddress) changed.Add(nameof(Address));
        if (changed.Count == 0) return changed;

        Name = title;
        Description = nextDescription;
        Rules = nextRules;
        ContactPhone = nextPhone;
        Address = nextAddress;
        SettingsUpdatedAtUtc = nowUtc;
        return changed;
    }

    private static string? Optional(string? value, int maximumLength)
    {
        var normalized = value?.Trim();
        if (normalized?.Length > maximumLength)
            throw new ArgumentException("طول یکی از فیلدهای مشخصات آموزشگاه بیش از حد مجاز است.");
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    public void Suspend() => Status = OrganizationStatus.Suspended;

    public void Reactivate() => Status = OrganizationStatus.Active;
}
