namespace MakanApp.Domain.Knowledge;

public enum SourceAllocationTarget { Class = 1, Course = 2 }

public sealed class EducationalSourceAllocation
{
    private EducationalSourceAllocation() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid SourceId { get; private set; }
    public int SourceVersion { get; private set; }
    public Guid? ClassId { get; private set; }
    public Guid? CourseId { get; private set; }
    public Guid AssignedByUserId { get; private set; }
    public DateTime AssignedAtUtc { get; private set; }
    public Guid? RevokedByUserId { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static EducationalSourceAllocation Create(Guid organizationId, Guid sourceId,
        SourceAllocationTarget target, Guid targetId, int version, Guid actor, DateTime now)
    {
        if (organizationId == Guid.Empty || sourceId == Guid.Empty || targetId == Guid.Empty || !Enum.IsDefined(target))
            throw new ArgumentException("سازمان، منبع یا مقصد تخصیص معتبر نیست.");
        var result = new EducationalSourceAllocation
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, SourceId = sourceId,
            ClassId = target == SourceAllocationTarget.Class ? targetId : null,
            CourseId = target == SourceAllocationTarget.Course ? targetId : null
        };
        result.Assign(version, actor, now);
        return result;
    }

    public void Assign(int version, Guid actor, DateTime now)
    {
        if (version < 1 || actor == Guid.Empty || now.Kind != DateTimeKind.Utc ||
            now < (RevokedAtUtc ?? AssignedAtUtc))
            throw new ArgumentException("نسخه، عامل یا زمان تخصیص معتبر نیست.");
        SourceVersion = version;
        AssignedByUserId = actor;
        AssignedAtUtc = now;
        RevokedByUserId = null;
        RevokedAtUtc = null;
    }

    public void Revoke(Guid actor, DateTime now)
    {
        if (RevokedAtUtc.HasValue) return;
        if (actor == Guid.Empty || now.Kind != DateTimeKind.Utc || now < AssignedAtUtc)
            throw new ArgumentException("عامل یا زمان لغو معتبر نیست.");
        RevokedByUserId = actor;
        RevokedAtUtc = now;
    }
}
