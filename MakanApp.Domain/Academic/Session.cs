namespace MakanApp.Domain.Academic;

public sealed class Session
{
    private Session()
    {
    }

    private Session(
        Guid id,
        Guid organizationId,
        Guid classId,
        Guid? scheduleRuleId,
        DateOnly? occurrenceLocalDate,
        string title,
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        string? meetingUrl,
        DateTime createdAtUtc)
    {
        Id = id;
        OrganizationId = organizationId;
        ClassId = classId;
        ScheduleRuleId = scheduleRuleId;
        OccurrenceLocalDate = occurrenceLocalDate;
        Title = title;
        StartUtc = startUtc;
        EndUtc = endUtc;
        TimeZoneId = timeZoneId;
        MeetingUrl = meetingUrl;
        Status = SessionStatus.Scheduled;
        ActivityRevision = 1;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid ClassId { get; private set; }
    public Guid? ScheduleRuleId { get; private set; }
    public DateOnly? OccurrenceLocalDate { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateTime StartUtc { get; private set; }
    public DateTime EndUtc { get; private set; }
    public string TimeZoneId { get; private set; } = string.Empty;
    public const int MaximumPhysicalLocationLength = 500;
    public string? PhysicalLocation { get; private set; }
    public string? MeetingUrl { get; private set; }
    public SessionStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public int ActivityRevision { get; private set; }

    public bool IsScheduled => Status == SessionStatus.Scheduled;

    public static Session CreateScheduled(
        Guid organizationId,
        Guid classId,
        string title,
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        string? meetingUrl,
        DateTime createdAtUtc,
        Guid? scheduleRuleId = null,
        DateOnly? occurrenceLocalDate = null,
        string? physicalLocation = null)
    {
        Validate(title, startUtc, endUtc, timeZoneId, meetingUrl);
        return new Session(
            Guid.NewGuid(),
            organizationId,
            classId,
            scheduleRuleId,
            occurrenceLocalDate,
            title.Trim(),
            startUtc,
            endUtc,
            timeZoneId.Trim(),
            NormalizeMeetingUrl(meetingUrl),
            createdAtUtc) { PhysicalLocation = NormalizePhysicalLocation(physicalLocation) };
    }

    public void Update(
        string title,
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        string? meetingUrl,
        DateTime nowUtc, string? physicalLocation = null)
    {
        if (!IsScheduled || StartUtc <= nowUtc)
        {
            throw new InvalidOperationException("فقط جلسه برنامه‌ریزی‌شده آینده قابل ویرایش است.");
        }

        Validate(title, startUtc, endUtc, timeZoneId, meetingUrl);
        var normalizedTitle = title.Trim();
        var normalizedTimeZone = timeZoneId.Trim();
        var normalizedMeetingUrl = NormalizeMeetingUrl(meetingUrl);
        var normalizedLocation = NormalizePhysicalLocation(physicalLocation);
        if (Title != normalizedTitle || StartUtc != startUtc || EndUtc != endUtc ||
            TimeZoneId != normalizedTimeZone || MeetingUrl != normalizedMeetingUrl || PhysicalLocation != normalizedLocation)
            ActivityRevision = checked(ActivityRevision + 1);
        Title = normalizedTitle;
        StartUtc = startUtc;
        EndUtc = endUtc;
        TimeZoneId = normalizedTimeZone;
        MeetingUrl = normalizedMeetingUrl;
        PhysicalLocation = normalizedLocation;
    }

    public void Cancel(DateTime cancelledAtUtc)
    {
        if (!IsScheduled)
        {
            throw new InvalidOperationException("فقط جلسه برنامه‌ریزی‌شده قابل لغو است.");
        }

        Status = SessionStatus.Cancelled;
        ActivityRevision = checked(ActivityRevision + 1);
        CancelledAtUtc = cancelledAtUtc;
    }

    public void Complete(DateTime completedAtUtc)
    {
        if (!IsScheduled)
        {
            throw new InvalidOperationException("فقط جلسه برنامه‌ریزی‌شده قابل تکمیل است.");
        }

        Status = SessionStatus.Completed;
        ActivityRevision = checked(ActivityRevision + 1);
        CompletedAtUtc = completedAtUtc;
    }

    private static string? NormalizePhysicalLocation(string? value)
    {
        var normalized = value?.Trim();
        if (normalized is null or "") return null;
        if (normalized.Length > MaximumPhysicalLocationLength || normalized.Any(char.IsControl))
            throw new ArgumentException("محل جلسه باید متن تک‌خطی و حداکثر ۵۰۰ نویسه باشد.");
        return normalized;
    }

    private static void Validate(
        string title,
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        string? meetingUrl)
    {
        var normalizedTitle = title?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedTitle) || normalizedTitle.Length > 200)
        {
            throw new ArgumentException("عنوان جلسه معتبر نیست.", nameof(title));
        }

        if (startUtc.Kind != DateTimeKind.Utc || endUtc.Kind != DateTimeKind.Utc || endUtc <= startUtc)
        {
            throw new ArgumentException("زمان پایان جلسه باید بعد از زمان شروع و هر دو UTC باشند.");
        }

        var normalizedTimeZoneId = timeZoneId?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedTimeZoneId) || normalizedTimeZoneId.Length > 100)
        {
            throw new ArgumentException("منطقه زمانی جلسه معتبر نیست.", nameof(timeZoneId));
        }

        _ = TimeZoneInfo.FindSystemTimeZoneById(normalizedTimeZoneId);

        if (!string.IsNullOrWhiteSpace(meetingUrl) &&
            (!Uri.TryCreate(meetingUrl.Trim(), UriKind.Absolute, out var uri) ||
             uri.Scheme != Uri.UriSchemeHttps ||
             meetingUrl.Trim().Length > 1000))
        {
            throw new ArgumentException("پیوند جلسه باید یک نشانی HTTPS معتبر باشد.", nameof(meetingUrl));
        }
    }

    private static string? NormalizeMeetingUrl(string? meetingUrl) =>
        string.IsNullOrWhiteSpace(meetingUrl) ? null : meetingUrl.Trim();
}
