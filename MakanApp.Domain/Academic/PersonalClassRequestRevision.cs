namespace MakanApp.Domain.Academic;

// شماره از اولین ارسال ثبت‌شده آغاز می‌شود. از شمارش رخدادهای قدیمی، محتوای نسخه ساخته نمی‌شود.
public sealed class PersonalClassRequestRevision
{
    private PersonalClassRequestRevision() { }

    public Guid RequestId { get; private set; }
    public int RevisionNumber { get; private set; }
    public Guid SubmittedByUserId { get; private set; }
    public DateTime SubmittedAtUtc { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Purpose { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? Rules { get; private set; }
    public int SuggestedCapacity { get; private set; }
    public Guid? SuggestedManagerUserId { get; private set; }
    public Guid? SuggestedTeacherUserId { get; private set; }

    public static PersonalClassRequestRevision Capture(PersonalClassRequest request)
    {
        if (request.Status != PersonalClassRequestStatus.Submitted ||
            request.LatestSubmittedRevisionNumber is not int number || request.SubmittedAtUtc is not DateTime submittedAt)
            throw new InvalidOperationException("فقط محتوای ارسال معتبر قابل ثبت است.");
        return new()
        {
            RequestId = request.Id, RevisionNumber = number, SubmittedByUserId = request.RequesterUserId,
            SubmittedAtUtc = submittedAt, Title = request.Title, Purpose = request.Purpose,
            Description = request.Description, Rules = request.Rules, SuggestedCapacity = request.SuggestedCapacity,
            SuggestedManagerUserId = request.SuggestedManagerUserId, SuggestedTeacherUserId = request.SuggestedTeacherUserId
        };
    }

    public bool Matches(PersonalClassRequest request) =>
        RequestId == request.Id && RevisionNumber == request.LatestSubmittedRevisionNumber &&
        SubmittedByUserId == request.RequesterUserId && SubmittedAtUtc == request.SubmittedAtUtc &&
        Title == request.Title && Purpose == request.Purpose && Description == request.Description && Rules == request.Rules &&
        SuggestedCapacity == request.SuggestedCapacity && SuggestedManagerUserId == request.SuggestedManagerUserId &&
        SuggestedTeacherUserId == request.SuggestedTeacherUserId;
}

// پیوند فقط‌افزودنی رویداد و نسخه، بدون رونوشت متن خصوصی در لاگ عمومی
public sealed class PersonalClassRequestRevisionEvent
{
    private PersonalClassRequestRevisionEvent() { }

    public Guid AuditId { get; private set; }
    public Guid RequestId { get; private set; }
    public int RevisionNumber { get; private set; }
    public byte[] InputVersion { get; private set; } = [];

    public static PersonalClassRequestRevisionEvent Bind(Guid auditId, PersonalClassRequest request)
    {
        if (auditId == Guid.Empty || request.LatestSubmittedRevisionNumber is not int number || request.RowVersion.Length != 8)
            throw new InvalidOperationException("پیوند تصمیم به نسخهٔ ارسالی معتبر لازم است.");
        return new() { AuditId = auditId, RequestId = request.Id, RevisionNumber = number, InputVersion = [.. request.RowVersion] };
    }
}
