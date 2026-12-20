using MakanApp.Domain.Commerce;
using MakanApp.Domain.Notification;
using MakanApp.Domain.Reports;

namespace MakanApp.Application.Platform;

public sealed record PlatformPlanQuery(string? Search, int Page = 1, int PageSize = 30);

public sealed record PlatformPlanItem(
    Guid PlanId,
    string Code,
    string DisplayName,
    int VersionCount,
    int? LatestPublishedVersion,
    DateTime CreatedAtUtc)
{
    public SubscriptionOwnerType Audience { get; init; }
    public bool CatalogVisible { get; init; }
    public bool NewPurchaseAvailable { get; init; }
    public bool RenewalAvailable { get; init; }
    public string Version { get; init; } = string.Empty;
}

public sealed record PlatformPlanPage(
    IReadOnlyCollection<PlatformPlanItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record PlatformPlanEntitlementItem(EntitlementKey Key, bool Enabled);
public sealed record PlatformPlanQuotaItem(QuotaKey Key, [property: System.Text.Json.Serialization.JsonRequired] long? Limit);

public sealed record PlatformPlanVersionItem(
    Guid PlanVersionId,
    int VersionNumber,
    PlanVersionStatus Status,
    decimal? PriceAmount,
    CurrencyCode? Currency,
    IReadOnlyCollection<PlatformPlanEntitlementItem> Entitlements,
    IReadOnlyCollection<PlatformPlanQuotaItem> Quotas,
    int SubscriptionCount,
    DateTime CreatedAtUtc,
    DateTime? PublishedAtUtc,
    string Version)
{
    public BillingCalendar? Calendar { get; init; }
    public string? SaleTermsReference { get; init; }
    public int? WarningPercent { get; init; }
    public int? CriticalWarningPercent { get; init; }
    public decimal? PriceToman => PriceAmount / 10m;
    public string DisplayCurrency => "TOMAN";
}

public sealed record PlatformPlanDetail(
    Guid PlanId,
    string Code,
    string DisplayName,
    DateTime CreatedAtUtc,
    IReadOnlyCollection<PlatformPlanVersionItem> Versions,
    bool VersionsTruncated)
{
    public SubscriptionOwnerType Audience { get; init; }
    public bool CatalogVisible { get; init; }
    public bool NewPurchaseAvailable { get; init; }
    public bool RenewalAvailable { get; init; }
    public string Version { get; init; } = string.Empty;
}

public sealed record CreatePlatformPlanCommand(string Code, string DisplayName, string Reason,
    SubscriptionOwnerType Audience = SubscriptionOwnerType.Organization);

public sealed record CreatePlatformPlanVersionCommand(
    decimal? PriceAmount,
    CurrencyCode Currency,
    IReadOnlyCollection<PlatformPlanEntitlementItem> Entitlements,
    IReadOnlyCollection<PlatformPlanQuotaItem> Quotas,
    string Reason,
    BillingCalendar? Calendar = null,
    string? SaleTermsReference = null,
    int? WarningPercent = null,
    int? CriticalWarningPercent = null,
    bool ExplicitlyFree = false);

public sealed record PublishPlatformPlanVersionCommand(string ExpectedVersion, string Reason);

public sealed record PlatformSubscriptionQuery(
    Guid? OrganizationId,
    SubscriptionStatus? Status,
    int Page = 1,
    int PageSize = 30);

public sealed record PlatformSubscriptionUsageItem(
    QuotaKey Key,
    long? Limit,
    long CurrentUsage,
    bool IsOverQuota);

public sealed record PlatformSubscriptionItem(
    Guid SubscriptionId,
    PlatformOrganizationContext Organization,
    Guid PlanId,
    string PlanCode,
    Guid PlanVersionId,
    int PlanVersionNumber,
    SubscriptionStatus Status,
    DateTime StartsAtUtc,
    DateTime? EndsAtUtc,
    IReadOnlyCollection<PlatformSubscriptionUsageItem> Usage,
    DateTime CreatedAtUtc);

public sealed record PlatformSubscriptionPage(
    IReadOnlyCollection<PlatformSubscriptionItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record OverridePlatformSubscriptionCommand(
    Guid PlanVersionId,
    DateTime? EndsAtUtc,
    string Reason);

public sealed record PlatformSubscriptionOverrideResult(
    PlatformSubscriptionItem Subscription,
    Guid? ReplacedSubscriptionId);

public sealed record PlatformOrderQuery(
    Guid? OrganizationId,
    OrderStatus? Status,
    int Page = 1,
    int PageSize = 30);

public sealed record PlatformPaymentAttemptItem(
    Guid PaymentAttemptId,
    string Provider,
    PaymentAttemptStatus Status,
    decimal Amount,
    CurrencyCode Currency,
    string? MaskedProviderReference,
    DateTime CreatedAtUtc,
    DateTime? VerifiedAtUtc,
    DateTime? CompletedAtUtc,
    string? FailureCode)
{
    public string? MaskedSettlementReference { get; init; }
    public DateTime? CallbackReceivedAtUtc { get; init; }
}

public sealed record PlatformPaymentItem(
    Guid PaymentId,
    Guid PaymentAttemptId,
    string Provider,
    string MaskedProviderReference,
    decimal Amount,
    CurrencyCode Currency,
    DateTime PaidAtUtc)
{
    public string? MaskedSettlementReference { get; init; }
    public DateTime? ProviderPaidAtUtc { get; init; }
}

public sealed record PlatformOrderItem(
    Guid OrderId,
    Guid PurchaserUserId,
    PlatformOrganizationContext? Organization,
    Guid PlanVersionId,
    OrderStatus Status,
    decimal Amount,
    CurrencyCode Currency,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc,
    DateTime? CancelledAtUtc,
    IReadOnlyCollection<PlatformPaymentAttemptItem> PaymentAttempts,
    PlatformPaymentItem? Payment)
{
    public MakanApp.Application.Commerce.OrderFulfillmentState FulfillmentState { get; init; }
}

public sealed record PlatformOrderPage(
    IReadOnlyCollection<PlatformOrderItem> Items,
    int Page,
    int PageSize,
    int TotalCount,
    string ReconciliationAvailability);

public sealed record PlatformNotificationFailureItem(
    Guid DeliveryAttemptId,
    NotificationDeliveryChannel Channel,
    NotificationDeliveryStatus Status,
    int AttemptCount,
    NotificationDeliveryFailureReason? FailureReason,
    DateTime CreatedAtUtc,
    DateTime? LastAttemptAtUtc,
    DateTime? NextAttemptAtUtc);

public sealed record PlatformNotificationOperations(
    int PendingCount,
    int ProcessingCount,
    int DeferredCount,
    int FailedCount,
    double? OldestQueuedAgeSeconds,
    string PushProviderAvailability,
    string SmsProviderAvailability,
    IReadOnlyCollection<PlatformNotificationFailureItem> RecentFailures);

public sealed record PlatformJobStatusCount(string JobType, string Status, int Count);

public sealed record PlatformJobQueueDetail(
    string JobType,
    int PendingCount,
    int ProcessingCount,
    int FailedCount,
    DateTime? OldestPendingAtUtc,
    double? OldestPendingAgeSeconds);

public sealed record PlatformJobOperations(
    IReadOnlyCollection<PlatformJobStatusCount> Counts,
    DateTime? OldestPendingAtUtc)
{
    public IReadOnlyCollection<PlatformJobQueueDetail> Queues { get; init; } = [];
}

public sealed record PlatformDependencyHealth(string Name, string Status, string Detail);

public sealed record PlatformSystemHealth(
    DateTime ObservedAtUtc,
    IReadOnlyCollection<PlatformDependencyHealth> Dependencies,
    PlatformNotificationOperations Notifications,
    PlatformJobOperations Jobs,
    string AiIntegrationStatus)
{
    public PlatformServiceHealth? AiHealth { get; init; }
    public PlatformServiceHealth? KnowledgeHealth { get; init; }
}

public enum PlatformServiceStatus { Disabled, Unknown, Available, Degraded, Unavailable, Stale }

public sealed record PlatformServiceHealth(bool Enabled, PlatformServiceStatus Status, DateTimeOffset? LastCheckedAtUtc,
    DateTimeOffset? LastSuccessfulAtUtc, DateTimeOffset? LastFailedAtUtc, int ConsecutiveFailures, int RefreshAfterSeconds);
