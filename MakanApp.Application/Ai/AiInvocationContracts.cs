using MakanApp.Domain.Commerce;

namespace MakanApp.Application.Ai;

public sealed record AiInvocationOptions(Guid? OperationId = null, AiPayerSelection? Payer = null)
{
    // فقط use case داخلی آن را می‌سازد؛ ورودی HTTP یا اختیار جدید نیست.
    [System.Text.Json.Serialization.JsonIgnore]
    public byte[]? IntentFingerprint { get; init; }
    internal Func<bool>? HasPartialOutput { get; init; }
    public static AiInvocationOptions Resolve(AiInvocationOptions? options, Guid? bodyId = null)
    {
        if (bodyId == Guid.Empty || options?.OperationId == Guid.Empty ||
            bodyId.HasValue && options?.OperationId is Guid headerId && headerId != bodyId ||
            options?.Payer is { } payer && !Enum.IsDefined(payer))
            throw new AiServiceException(AiServiceErrorCodes.InvalidRequest, "شناسهٔ عملیات یا انتخاب پرداخت‌کننده معتبر نیست.");
        if (options?.IntentFingerprint is { Length: not 32 })
            throw new AiServiceException(AiServiceErrorCodes.InvalidRequest, "اثر انگشت عملیات معتبر نیست.");
        return new(bodyId ?? options?.OperationId ?? Guid.NewGuid(), options?.Payer)
            { IntentFingerprint = options?.IntentFingerprint, HasPartialOutput = options?.HasPartialOutput };
    }
}
public interface IAiRuntimeAvailability { void EnsureEnabled(); }
public interface IAiInvocationExecutor
{
    Task<TResponse> ExecuteAsync<TRequest, TResponse>(Guid userId, Guid sessionId, TRequest request,
        Func<TRequest, CancellationToken, Task<TResponse>> invoke, Func<CancellationToken, Task> reauthorize,
        AiInvocationOptions? options, CancellationToken ct)
        where TRequest : IAiInvocationRequest where TResponse : class;
    IAsyncEnumerable<AiChatStreamEvent> ExecuteStreamAsync<TRequest>(Guid userId, Guid sessionId, TRequest request,
        Func<TRequest, CancellationToken, IAsyncEnumerable<AiChatStreamEvent>> invoke,
        Func<CancellationToken, Task> reauthorize, AiInvocationOptions? options, CancellationToken ct)
        where TRequest : IAiInvocationRequest;
}
public static class AiInvocationErrorCodes
{
    public const string NotFound = "AI_OPERATION_NOT_FOUND";
    public const string Completed = "AI_OPERATION_ALREADY_COMPLETED";
    public const string InProgress = "AI_OPERATION_IN_PROGRESS";
    public const string Unknown = "AI_OPERATION_OUTCOME_UNKNOWN";
    public const string Failed = "AI_OPERATION_PREVIOUSLY_FAILED";
}
public static class AiInvocationContext
{
    public static void EnsurePersonal(MakanApp.Application.Organization.AccessContext context, Guid user, Guid session)
    {
        if (context.WorkspaceType != MakanApp.Domain.Organization.WorkspaceType.Personal || context.UserId != user ||
            context.ActorId != user || context.SessionId != session || context.OrganizationId.HasValue || context.MembershipId.HasValue ||
            context.ActiveRole.HasValue || context.SubjectOrganizationPersonId.HasValue || context.AssistantClassId.HasValue)
            throw new AiServiceException(AiServiceErrorCodes.ContextNotAllowed, "زمینهٔ شخصی باید فقط متعلق به همین حساب و نشست باشد.");
    }

    public static MakanApp.Application.Commerce.AiQuotaPreflightCommand CommerceContext(
        MakanApp.Application.Organization.AccessContext context, AiPayerSelection? payer)
    {
        if (payer.HasValue && !Enum.IsDefined(payer.Value))
            throw new AiServiceException(AiServiceErrorCodes.InvalidRequest, "انتخاب پرداخت‌کننده معتبر نیست.");
        if (context.WorkspaceType == MakanApp.Domain.Organization.WorkspaceType.Personal)
        {
            EnsurePersonal(context, context.UserId, context.SessionId);
            if (payer == AiPayerSelection.Organization) throw MakanApp.Application.Commerce.CommercialSubscriptionService.Denied();
            return new(CommerceContextType.Personal, context.UserId, payer ?? AiPayerSelection.Individual);
        }
        if (context.WorkspaceType != MakanApp.Domain.Organization.WorkspaceType.Organization || !context.OrganizationId.HasValue || !context.MembershipId.HasValue)
            throw new AiServiceException(AiServiceErrorCodes.ContextNotAllowed, "زمینهٔ سازمانی معتبر لازم است.");
        return new(CommerceContextType.Organization, context.OrganizationId, payer);
    }

    public static void EnsureSame(object expectedScope, object currentScope)
    {
        if (expectedScope.GetType() != currentScope.GetType() ||
            !System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(expectedScope).SequenceEqual(
                System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(currentScope)))
            throw new AiServiceException(AiServiceErrorCodes.ContextNotAllowed, "زمینهٔ مجاز عملیات تغییر کرده است.");
    }
}
