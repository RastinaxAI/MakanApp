namespace MakanApp.Domain.Academic;

public sealed class AcademicPeriod
{
    private AcademicPeriod()
    {
    }

    private AcademicPeriod(
        Guid id,
        Guid organizationId,
        string title,
        DateOnly startDate,
        DateOnly endDate,
        DateTime createdAtUtc)
    {
        Id = id;
        OrganizationId = organizationId;
        Title = title;
        StartDate = startDate;
        EndDate = endDate;
        Status = AcademicPeriodStatus.Active;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public AcademicPeriodStatus Status { get; private set; }
    public const int MaximumDescriptionLength = 4000;
    public string? Description { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsActive => Status == AcademicPeriodStatus.Active;

    public static AcademicPeriod Create(
        Guid organizationId,
        string title,
        DateOnly startDate,
        DateOnly endDate,
        DateTime createdAtUtc, string? description = null)
    {
        var normalizedTitle = ValidTitle(title);
        if (endDate <= startDate)
        {
            throw new ArgumentException("تاریخ پایان باید بعد از تاریخ شروع باشد.", nameof(endDate));
        }

        return new AcademicPeriod(
            Guid.NewGuid(),
            organizationId,
            normalizedTitle,
            startDate,
            endDate,
            createdAtUtc) { Description = NormalizeDescription(description) };
    }

    public void UpdateDetails(string title, DateOnly startDate, DateOnly endDate, string? description)
    {
        if (!IsActive) throw new InvalidOperationException("ترم بسته قابل ویرایش نیست.");
        var normalizedTitle = ValidTitle(title);
        if (endDate <= startDate) throw new ArgumentException("تاریخ پایان باید بعد از تاریخ شروع باشد.");
        var normalizedDescription = NormalizeDescription(description);
        Title = normalizedTitle;
        StartDate = startDate;
        EndDate = endDate;
        Description = normalizedDescription;
    }

    private static string ValidTitle(string title)
    {
        var normalizedTitle = title?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedTitle) || normalizedTitle.Length > 200)
        {
            throw new ArgumentException("عنوان دوره تحصیلی معتبر نیست.", nameof(title));
        }

        return normalizedTitle;
    }

    private static string? NormalizeDescription(string? description)
    {
        var normalized = description?.Trim();
        if (normalized?.Length > MaximumDescriptionLength) throw new ArgumentException("توضیحات حداکثر ۴۰۰۰ نویسه دارند.");
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    public void Close() => Status = AcademicPeriodStatus.Closed;
}
