namespace MakanApp.Domain.Academic;

public sealed class Course
{
    private Course()
    {
    }

    private Course(Guid id, Guid organizationId, string title, DateTime createdAtUtc)
    {
        Id = id;
        OrganizationId = organizationId;
        Title = title;
        Status = CourseStatus.Active;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public CourseStatus Status { get; private set; }
    public const int MaximumDescriptionLength = 4000;
    public string? Description { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsActive => Status == CourseStatus.Active;

    public static Course Create(Guid organizationId, string title, DateTime createdAtUtc, string? description = null)
    {
        var normalizedTitle = ValidTitle(title);
        return new Course(Guid.NewGuid(), organizationId, normalizedTitle, createdAtUtc) { Description = NormalizeDescription(description) };
    }

    public void UpdateDetails(string title, string? description)
    {
        if (!IsActive) throw new InvalidOperationException("درس بایگانی‌شده قابل ویرایش نیست.");
        var normalizedTitle = ValidTitle(title);
        var normalizedDescription = NormalizeDescription(description);
        Title = normalizedTitle;
        Description = normalizedDescription;
    }

    private static string ValidTitle(string title)
    {
        var normalizedTitle = title?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedTitle) || normalizedTitle.Length > 200)
        {
            throw new ArgumentException("عنوان درس معتبر نیست.", nameof(title));
        }

        return normalizedTitle;
    }

    private static string? NormalizeDescription(string? description)
    {
        var normalized = description?.Trim();
        if (normalized?.Length > MaximumDescriptionLength) throw new ArgumentException("توضیحات حداکثر ۴۰۰۰ نویسه دارند.");
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    public void Archive() => Status = CourseStatus.Archived;
}
