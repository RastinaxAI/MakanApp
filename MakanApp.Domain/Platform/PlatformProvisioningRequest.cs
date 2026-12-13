namespace MakanApp.Domain.Platform;

public enum PlatformProvisioningStatus
{
    Requested = 1,
    OrganizationCreated = 2,
    SubscriptionAssigned = 3,
    ManagerInvitationCreated = 4,
    Completed = 5,
    NeedsAttention = 6
}

public sealed class PlatformProvisioningRequest
{
    public const int MaximumClientOperationIdLength = 100;
    public const int MaximumOrganizationNameLength = 200;
    public const int MaximumReasonLength = 500;
    public const int MaximumFailureCodeLength = 100;

    private PlatformProvisioningRequest()
    {
    }

    public Guid Id { get; private set; }
    public Guid? SchoolApplicationId { get; private set; }
    public Guid? SourceOrderId { get; private set; }
    public Guid? SourcePaymentId { get; private set; }
    public string ClientOperationId { get; private set; } = string.Empty;
    public Guid RequestedByUserId { get; private set; }
    public string OrganizationName { get; private set; } = string.Empty;
    public Guid? PlanVersionId { get; private set; }
    public Guid? InitialManagerUserId { get; private set; }
    public DateTime? SubscriptionEndsAtUtc { get; private set; }
    public DateTime? InvitationExpiresAtUtc { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public PlatformProvisioningStatus Status { get; private set; }
    public Guid? OrganizationId { get; private set; }
    public Guid? SubscriptionId { get; private set; }
    public Guid? ManagerInvitationId { get; private set; }
    public string? FailureCode { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static PlatformProvisioningRequest Create(
        string clientOperationId,
        Guid requestedByUserId,
        string organizationName,
        Guid? planVersionId,
        Guid? initialManagerUserId,
        DateTime? subscriptionEndsAtUtc,
        DateTime? invitationExpiresAtUtc,
        string reason,
        DateTime createdAtUtc)
    {
        var operationId = clientOperationId?.Trim();
        var name = organizationName?.Trim();
        var normalizedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(operationId) || operationId.Length > MaximumClientOperationIdLength ||
            requestedByUserId == Guid.Empty || string.IsNullOrWhiteSpace(name) ||
            name.Length > MaximumOrganizationNameLength ||
            string.IsNullOrWhiteSpace(normalizedReason) || normalizedReason.Length > MaximumReasonLength ||
            planVersionId == Guid.Empty || initialManagerUserId == Guid.Empty)
        {
            throw new ArgumentException("درخواست provision معتبر نیست.");
        }

        EnsureUtc(createdAtUtc, nameof(createdAtUtc));
        EnsureOptionalFutureUtc(subscriptionEndsAtUtc, createdAtUtc, nameof(subscriptionEndsAtUtc));
        EnsureOptionalFutureUtc(invitationExpiresAtUtc, createdAtUtc, nameof(invitationExpiresAtUtc));
        if (initialManagerUserId.HasValue && !invitationExpiresAtUtc.HasValue)
        {
            throw new ArgumentException("زمان انقضای دعوت مدیر اولیه الزامی است.", nameof(invitationExpiresAtUtc));
        }

        return new PlatformProvisioningRequest
        {
            Id = Guid.NewGuid(),
            ClientOperationId = operationId,
            RequestedByUserId = requestedByUserId,
            OrganizationName = name,
            PlanVersionId = planVersionId,
            InitialManagerUserId = initialManagerUserId,
            SubscriptionEndsAtUtc = subscriptionEndsAtUtc,
            InvitationExpiresAtUtc = invitationExpiresAtUtc,
            Reason = normalizedReason,
            Status = PlatformProvisioningStatus.Requested,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = createdAtUtc
        };
    }

    public bool Matches(
        string organizationName,
        Guid? planVersionId,
        Guid? initialManagerUserId,
        DateTime? subscriptionEndsAtUtc,
        DateTime? invitationExpiresAtUtc) =>
        string.Equals(OrganizationName, organizationName.Trim(), StringComparison.Ordinal) &&
        PlanVersionId == planVersionId && InitialManagerUserId == initialManagerUserId &&
        SubscriptionEndsAtUtc == subscriptionEndsAtUtc && InvitationExpiresAtUtc == invitationExpiresAtUtc;

    public static PlatformProvisioningRequest AwaitSchoolManagerPolicy(Guid schoolApplicationId, Guid orderId, Guid applicantUserId,
        string schoolName, Guid planVersionId, DateTime now)
    {
        if (schoolApplicationId == Guid.Empty || orderId == Guid.Empty) throw new ArgumentException("مرجع پرداخت و درخواست لازم است.");
        var request = Create("school-payment:" + orderId.ToString("N"), applicantUserId, schoolName, planVersionId, null, null, null,
            "پرداخت تأیید شد؛ انتخاب مدیر اولیه نیازمند سیاست مصوب است", now);
        request.SchoolApplicationId = schoolApplicationId; request.SourceOrderId = orderId;
        request.MarkNeedsAttention("INITIAL_SCHOOL_MANAGER_POLICY_REQUIRED", now);
        return request;
    }

    public static PlatformProvisioningRequest ForFreeSchool(Guid applicationId, Guid actorId, Guid managerId,
        string schoolName, DateTime now)
    {
        EnsureIdentifier(applicationId, nameof(applicationId));
        EnsureIdentifier(managerId, nameof(managerId));
        var request = Create("school-free:" + applicationId.ToString("N"), actorId, schoolName, null, null, null, null,
            "آماده‌سازی رایگان آموزشگاه بر اساس پرونده و مدیر تأییدشده", now);
        request.SchoolApplicationId = applicationId;
        request.InitialManagerUserId = managerId;
        return request;
    }

    public bool IsFreeSchoolRequest() =>
        SchoolApplicationId is Guid applicationId && ClientOperationId == "school-free:" + applicationId.ToString("N") &&
        SourceOrderId is null && SourcePaymentId is null && PlanVersionId is null && SubscriptionId is null;

    public static PlatformProvisioningRequest ForPaidSchool(Guid applicationId, Guid orderId, Guid paymentId,
        Guid reviewerId, Guid managerId, string schoolName, Guid planVersionId, DateTime now)
    {
        EnsureIdentifier(applicationId, nameof(applicationId)); EnsureIdentifier(orderId, nameof(orderId));
        var request = Create("school-payment:" + orderId.ToString("N"), reviewerId, schoolName, planVersionId, null, null, null,
            "آماده‌سازی درخواست تأسیس پس از تأیید مدیر و پرداخت بانکی", now);
        request.SchoolApplicationId = applicationId; request.SourceOrderId = orderId;
        request.ConfirmSchoolManager(managerId, reviewerId, paymentId, now);
        return request;
    }

    public void ConfirmSchoolManager(Guid managerId, Guid reviewerId, Guid paymentId, DateTime now)
    {
        EnsureUtc(now, nameof(now)); EnsureIdentifier(managerId, nameof(managerId)); EnsureIdentifier(reviewerId, nameof(reviewerId));
        EnsureIdentifier(paymentId, nameof(paymentId));
        if (!SchoolApplicationId.HasValue || !SourceOrderId.HasValue ||
            InitialManagerUserId.HasValue && InitialManagerUserId != managerId || SourcePaymentId.HasValue && SourcePaymentId != paymentId ||
            !InitialManagerUserId.HasValue && (OrganizationId.HasValue || SubscriptionId.HasValue || ManagerInvitationId.HasValue))
            throw new InvalidOperationException("انتخاب منجمد مدیر یا مرجع پرداخت قابل جایگزینی نیست.");
        InitialManagerUserId = managerId; RequestedByUserId = reviewerId; SourcePaymentId = paymentId;
        Resume(now);
    }

    public void SetSchoolInvitationExpiry(DateTime expiresAtUtc, DateTime now)
    {
        if (!SchoolApplicationId.HasValue || !InitialManagerUserId.HasValue || ManagerInvitationId.HasValue)
            throw new InvalidOperationException("زمان دعوت فقط پیش از ایجاد دعوت آموزشگاه تعیین می‌شود.");
        EnsureUtc(now, nameof(now)); EnsureOptionalFutureUtc(expiresAtUtc, now, nameof(expiresAtUtc));
        InvitationExpiresAtUtc ??= expiresAtUtc;
    }

    public void MarkOrganizationCreated(Guid organizationId, DateTime updatedAtUtc)
    {
        EnsureIdentifier(organizationId, nameof(organizationId));
        OrganizationId ??= organizationId;
        Advance(PlatformProvisioningStatus.OrganizationCreated, updatedAtUtc);
    }

    public void MarkSubscriptionAssigned(Guid subscriptionId, DateTime updatedAtUtc)
    {
        EnsureIdentifier(subscriptionId, nameof(subscriptionId));
        SubscriptionId ??= subscriptionId;
        Advance(PlatformProvisioningStatus.SubscriptionAssigned, updatedAtUtc);
    }

    public void MarkManagerInvitationCreated(Guid invitationId, DateTime updatedAtUtc)
    {
        EnsureIdentifier(invitationId, nameof(invitationId));
        ManagerInvitationId ??= invitationId;
        Advance(PlatformProvisioningStatus.ManagerInvitationCreated, updatedAtUtc);
    }

    public void Complete(DateTime updatedAtUtc)
    {
        if (!OrganizationId.HasValue || PlanVersionId.HasValue && !SubscriptionId.HasValue ||
            InitialManagerUserId.HasValue && !ManagerInvitationId.HasValue)
        {
            throw new InvalidOperationException("همه مراحل الزامی provisioning تکمیل نشده‌اند.");
        }

        Advance(PlatformProvisioningStatus.Completed, updatedAtUtc);
    }

    public void MarkNeedsAttention(string failureCode, DateTime updatedAtUtc)
    {
        var normalized = failureCode?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > MaximumFailureCodeLength)
        {
            throw new ArgumentException("کد خطای provisioning معتبر نیست.", nameof(failureCode));
        }

        EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
        FailureCode = normalized;
        Status = PlatformProvisioningStatus.NeedsAttention;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void Resume(DateTime updatedAtUtc)
    {
        EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
        if (SchoolApplicationId.HasValue && !InitialManagerUserId.HasValue)
            throw new InvalidOperationException("سیاست مدیر اولیهٔ درخواست تأسیس هنوز تعیین نشده است.");
        if (Status != PlatformProvisioningStatus.NeedsAttention)
        {
            return;
        }

        FailureCode = null;
        Status = ManagerInvitationId.HasValue
            ? PlatformProvisioningStatus.ManagerInvitationCreated
            : SubscriptionId.HasValue
                ? PlatformProvisioningStatus.SubscriptionAssigned
                : OrganizationId.HasValue
                    ? PlatformProvisioningStatus.OrganizationCreated
                    : PlatformProvisioningStatus.Requested;
        UpdatedAtUtc = updatedAtUtc;
    }

    private void Advance(PlatformProvisioningStatus status, DateTime updatedAtUtc)
    {
        EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
        FailureCode = null;
        Status = status;
        UpdatedAtUtc = updatedAtUtc;
    }

    private static void EnsureIdentifier(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("شناسه provisioning معتبر نیست.", parameterName);
        }
    }

    private static void EnsureOptionalFutureUtc(DateTime? value, DateTime minimum, string parameterName)
    {
        if (!value.HasValue)
        {
            return;
        }

        EnsureUtc(value.Value, parameterName);
        if (value <= minimum)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    private static void EnsureUtc(DateTime value, string parameterName)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("زمان provisioning باید UTC باشد.", parameterName);
        }
    }
}
