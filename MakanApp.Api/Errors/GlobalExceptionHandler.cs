using MakanApp.Application.Academic;
using MakanApp.Application.Ai;
using MakanApp.Application.Assessment;
using MakanApp.Application.Commerce;
using MakanApp.Application.Guardian;
using MakanApp.Application.Identity;
using MakanApp.Application.Knowledge;
using MakanApp.Application.Messaging;
using MakanApp.Application.Notification;
using MakanApp.Application.Organization;
using MakanApp.Application.Platform;
using MakanApp.Application.Reports.Detailed;
using MakanApp.Application.Reports.Exports;
using MakanApp.Application.Storage;
using MakanApp.Application.Realtime;
using MakanApp.Application.Support;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Reflection;

namespace MakanApp.Api.Errors;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    // فقط ثابت‌های catalogهای مورد اعتماد خوانده می‌شوند؛ metadata یا Code ورودی مجوز لاگ خام نیست.
    private static readonly FrozenSet<string> SafeErrorCodes = new[]
    {
        typeof(AssessmentErrorCodes), typeof(AiServiceErrorCodes), typeof(AiConversationErrorCodes), typeof(KnowledgeErrorCodes), typeof(CommerceErrorCodes),
        typeof(AcademicErrorCodes), typeof(AcademicLifecycleErrorCodes), typeof(IdentityErrorCodes), typeof(AccountDeletionErrorCodes), typeof(MessagingErrorCodes),
        typeof(NotificationErrorCodes), typeof(NotificationPreferenceErrorCodes), typeof(OrganizationErrorCodes), typeof(SchoolImportErrorCodes),
        typeof(PlatformErrorCodes), typeof(GuardianErrorCodes), typeof(StorageErrorCodes),
        typeof(DetailedReportErrorCodes), typeof(ReportExportErrorCodes), typeof(RealtimeErrorCodes), typeof(AddressBookErrorCodes), typeof(SupportErrorCodes), typeof(AssistantContextErrorCodes), typeof(SchoolApplicationErrorCodes), typeof(PhoneChangeErrorCodes)
    }.SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
        .Where(field => field.IsLiteral && field.FieldType == typeof(string))
        .Select(field => field.GetRawConstantValue())
        .OfType<string>()
        .ToFrozenSet(StringComparer.Ordinal);

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails? problemDetails = exception switch
        {
            // سقف بدنهٔ Kestrel خطای معتبر Client است؛ متن داخلی یا جزئیات transport به Client/Log منتقل نمی‌شود.
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } =>
                CreateKnownProblem(ApiErrorCodes.RequestTooLarge, "اندازهٔ درخواست بیش از حد مجاز است."),
            SupportException support => CreateKnownProblem(support.Code, support.Message),
            SchoolApplicationException schoolApplication => CreateKnownProblem(schoolApplication.Code, schoolApplication.Message),
            AiKnowledgeException knowledgeException => CreateKnownProblem(knowledgeException.Code, knowledgeException.Message),
            MakanApp.Application.Knowledge.EducationalSourceException sourceException => CreateKnownProblem(sourceException.Code, sourceException.Message),
            RealtimeException realtimeException => CreateKnownProblem(realtimeException.Code, realtimeException.Message),
            AssessmentException assessmentException => CreateKnownProblem(
                assessmentException.Code,
                assessmentException.Message),
            AiServiceException aiException => CreateKnownProblem(
                aiException.Code,
                aiException.Message),
            CommerceException commerceException => CreateKnownProblem(
                commerceException.Code,
                commerceException.Message),
            AcademicException academicException => CreateKnownProblem(
                academicException.Code,
                academicException.Message),
            IdentityException identityException => CreateKnownProblem(
                identityException.Code,
                identityException.Message),
            MessagingException messagingException => CreateKnownProblem(
                messagingException.Code,
                messagingException.Message),
            NotificationException notificationException => CreateKnownProblem(
                notificationException.Code,
                notificationException.Message),
            NotificationPreferenceException preferenceException => CreateKnownProblem(
                preferenceException.Code,
                preferenceException.Message),
            OrganizationException organizationException => CreateKnownProblem(
                organizationException.Code,
                organizationException.Message),
            PlatformException platformException => CreateKnownProblem(
                platformException.Code,
                platformException.Message),
            GuardianException guardianException => CreateKnownProblem(
                guardianException.Code,
                guardianException.Message),
            StorageException storageException => CreateKnownProblem(
                storageException.Code,
                storageException.Message),
            DetailedReportException detailedReportException => CreateKnownProblem(
                detailedReportException.Code,
                detailedReportException.Message),
            ReportExportException reportExportException => CreateKnownProblem(
                reportExportException.Code,
                reportExportException.Message),
            _ => null
        };

        if (problemDetails is null)
        {
            problemDetails = CreateUnexpectedProblem(httpContext.TraceIdentifier);
        }
        else
        {
            LogKnownFailure(httpContext, problemDetails);
        }

        httpContext.Response.StatusCode = problemDetails.Status
            ?? StatusCodes.Status500InternalServerError;
        ApiProblemDetailsContract.PreserveRetryAfter(httpContext, exception);

        if (exception is AiKnowledgeException knowledgeError && knowledgeError.ProcessingFailureCode == "AI_OCR_FAILED")
            problemDetails.Extensions["processingFailureCode"] = "AI_OCR_FAILED";

        if (exception is AssessmentException { Code: AssessmentErrorCodes.SubmissionDeadlinePassed, DeadlineFailure: { } deadline })
        {
            problemDetails.Extensions["assignmentId"] = deadline.AssignmentId;
            problemDetails.Extensions["assignmentVersionId"] = deadline.AssignmentVersionId;
            problemDetails.Extensions["classId"] = deadline.ClassId;
            problemDetails.Extensions["classKind"] = deadline.ClassKind.ToString();
            problemDetails.Extensions["attemptId"] = deadline.AttemptId;
            problemDetails.Extensions["requestTimeUtc"] = deadline.RequestTimeUtc;
            problemDetails.Extensions["dueAtUtc"] = deadline.DueAtUtc;
            problemDetails.Extensions["allowLateSubmission"] = deadline.AllowLateSubmission;
            problemDetails.Extensions["attemptStatus"] = deadline.AttemptStatus?.ToString();
            problemDetails.Extensions["assignmentStatus"] = deadline.AssignmentStatus.ToString();
            problemDetails.Extensions["assignmentVersionIsPublished"] = deadline.AssignmentVersionIsPublished;
            problemDetails.Extensions["requiredAction"] = "REFETCH_ASSIGNMENT_AND_ATTEMPT";
            problemDetails.Extensions["operationState"] = "NotApplied";
            problemDetails.Extensions["retryable"] = false;
        }

        if (exception is MessagingException safetyException && safetyException.Code is
            MessagingErrorCodes.MessageSafetyReviewRequired or MessagingErrorCodes.MessageSafetyBlocked)
        {
            problemDetails.Extensions["safetyState"] = safetyException.Code == MessagingErrorCodes.MessageSafetyReviewRequired
                ? "PendingReview" : "Rejected";
            problemDetails.Extensions["operationState"] = "NotApplied";
            problemDetails.Extensions["newMessageCreated"] = false;
            problemDetails.Extensions["newAttachmentsBound"] = false;
            problemDetails.Extensions["recipientDeliveryGranted"] = false;
            problemDetails.Extensions["recipientDownloadGranted"] = false;
            problemDetails.Extensions["requiredAction"] = "KEEP_DRAFT_NO_AUTO_RETRY";
            if (safetyException.MediaReviewAvailable)
            {
                problemDetails.Extensions["mediaReviewAvailable"] = true;
                problemDetails.Extensions["requiredAction"] = safetyException.Code == MessagingErrorCodes.MessageSafetyReviewRequired
                    ? "WAIT_FOR_MEDIA_REVIEW" : "MEDIA_REJECTED_KEEP_DRAFT";
            }
            problemDetails.Extensions["retryable"] = false;
            if (safetyException.SafetyReference is Guid reference && reference != Guid.Empty)
                problemDetails.Extensions["safetyReference"] = reference;
        }

        if (exception is RealtimeException { Code: RealtimeErrorCodes.ResyncRequired })
        {
            problemDetails.Extensions["requiredAction"] = "REFETCH_AUTHORIZED_SNAPSHOTS";
            problemDetails.Extensions["retryable"] = false;
        }
        if (exception is RealtimeException { Code: RealtimeErrorCodes.Unavailable })
        {
            problemDetails.Extensions["requiredAction"] = "RETRY_SAME_CURSOR";
            problemDetails.Extensions["retryable"] = true;
        }

        if (await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        })) return true;

        // Accept نامنطبق نباید باعث خروج exception اصلی از handler شود.
        problemDetails.Extensions.TryAdd("traceId", Activity.Current?.Id ?? httpContext.TraceIdentifier);
        problemDetails.Extensions.TryAdd("correlationId", httpContext.TraceIdentifier);
        await httpContext.Response.WriteAsJsonAsync(problemDetails, options: (System.Text.Json.JsonSerializerOptions?)null,
            contentType: "application/problem+json", cancellationToken: cancellationToken);
        return true;
    }

    internal static int? GetKnownStatusCode(string code) =>
        code switch
        {
            KnowledgeErrorCodes.InvalidRequest or KnowledgeErrorCodes.ContextTooLarge => StatusCodes.Status422UnprocessableEntity,
            KnowledgeErrorCodes.NotIngested or KnowledgeErrorCodes.Processing or KnowledgeErrorCodes.ProcessingFailed or
                KnowledgeErrorCodes.VersionConflict => StatusCodes.Status409Conflict,
            KnowledgeErrorCodes.ResponseInvalid or KnowledgeErrorCodes.RagResponseInvalid => StatusCodes.Status502BadGateway,
            KnowledgeErrorCodes.Timeout or KnowledgeErrorCodes.PollingTimeout => StatusCodes.Status504GatewayTimeout,
            KnowledgeErrorCodes.RateLimited => StatusCodes.Status429TooManyRequests,
            KnowledgeErrorCodes.VectorUnavailable or KnowledgeErrorCodes.EmbeddingUnavailable or KnowledgeErrorCodes.GenerationUnavailable or
                KnowledgeErrorCodes.Unavailable => StatusCodes.Status503ServiceUnavailable,
            SchoolMembershipErrorCodes.NotFound or SchoolMembershipErrorCodes.RoleNotFound => StatusCodes.Status404NotFound,
            SchoolMembershipErrorCodes.Conflict or SchoolMembershipErrorCodes.OperationConflict or SchoolMembershipErrorCodes.LastManagerRequired => StatusCodes.Status409Conflict,
            MakanApp.Application.Knowledge.SourceErrorCodes.NotFound => StatusCodes.Status404NotFound,
            MakanApp.Application.Knowledge.SourceErrorCodes.NotAllowed => StatusCodes.Status403Forbidden,
            MakanApp.Application.Knowledge.SourceErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            MakanApp.Application.Knowledge.SourceErrorCodes.NotReady => StatusCodes.Status409Conflict,
            MakanApp.Application.Knowledge.SourceErrorCodes.Conflict => StatusCodes.Status409Conflict,
            MakanApp.Application.Knowledge.SourceErrorCodes.QuotaExceeded => StatusCodes.Status409Conflict,
            MakanApp.Application.Knowledge.SourceErrorCodes.IdempotencyConflict => StatusCodes.Status409Conflict,
            RealtimeErrorCodes.ResyncRequired => StatusCodes.Status409Conflict,
            RealtimeErrorCodes.InvalidQuery => StatusCodes.Status400BadRequest,
            RealtimeErrorCodes.Unavailable => StatusCodes.Status503ServiceUnavailable,
            IdentityErrorCodes.AuthRequired => StatusCodes.Status401Unauthorized,
            AiServiceErrorCodes.InvalidRequest => StatusCodes.Status400BadRequest,
            AiConversationErrorCodes.NotFound or AiInvocationErrorCodes.NotFound => StatusCodes.Status404NotFound,
            AiConversationErrorCodes.SourceBindingConflict or
                AiConversationErrorCodes.StreamingNotSupported or AiConversationErrorCodes.InsufficientEvidence => StatusCodes.Status409Conflict,
            AiSourceErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            AiSourceErrorCodes.NotFound => StatusCodes.Status404NotFound,
            AiSourceErrorCodes.NotAllowed => StatusCodes.Status403Forbidden,
            AiSourceErrorCodes.NotReady => StatusCodes.Status409Conflict,
            AiSourceErrorCodes.ContextMismatch => StatusCodes.Status409Conflict,
            AiSourceErrorCodes.OperationConflict => StatusCodes.Status409Conflict,
            AiSourceErrorCodes.RetrievalUnavailable => StatusCodes.Status409Conflict,
            AiInvocationErrorCodes.Completed => StatusCodes.Status409Conflict,
            AiInvocationErrorCodes.InProgress => StatusCodes.Status409Conflict,
            AiInvocationErrorCodes.Unknown => StatusCodes.Status409Conflict,
            AiInvocationErrorCodes.Failed => StatusCodes.Status409Conflict,
            AiServiceErrorCodes.ContextNotAllowed => StatusCodes.Status403Forbidden,
            AiServiceErrorCodes.RateLimited => StatusCodes.Status429TooManyRequests,
            AiServiceErrorCodes.ResponseInvalid => StatusCodes.Status502BadGateway,
            AiServiceErrorCodes.ServiceTimeout => StatusCodes.Status504GatewayTimeout,
            AiServiceErrorCodes.FeatureDisabled => StatusCodes.Status503ServiceUnavailable,
            AiServiceErrorCodes.ServiceUnauthorized => StatusCodes.Status503ServiceUnavailable,
            AiServiceErrorCodes.ServiceForbidden => StatusCodes.Status503ServiceUnavailable,
            AiServiceErrorCodes.ServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
            IdentityErrorCodes.RefreshTokenInvalid => StatusCodes.Status401Unauthorized,
            IdentityErrorCodes.RefreshTokenReused => StatusCodes.Status401Unauthorized,
            IdentityErrorCodes.TermsInvalid => StatusCodes.Status400BadRequest,
            IdentityErrorCodes.TermsConflict => StatusCodes.Status409Conflict,
            IdentityErrorCodes.SessionNotFound => StatusCodes.Status404NotFound,
            IdentityErrorCodes.AccountSuspended => StatusCodes.Status403Forbidden,
            IdentityErrorCodes.UsernameAlreadyExists => StatusCodes.Status409Conflict,
            AccountDeletionErrorCodes.NotFound => StatusCodes.Status404NotFound,
            AccountDeletionErrorCodes.Conflict or AccountDeletionErrorCodes.ExecutionDisabled => StatusCodes.Status409Conflict,
            IdentityErrorCodes.OtpAlreadyUsed => StatusCodes.Status409Conflict,
            IdentityErrorCodes.OtpExpired => StatusCodes.Status410Gone,
            IdentityErrorCodes.OtpTooManyAttempts => StatusCodes.Status429TooManyRequests,
            IdentityErrorCodes.OtpRateLimited => StatusCodes.Status429TooManyRequests,
            IdentityErrorCodes.SmsProviderAuthenticationFailed => StatusCodes.Status503ServiceUnavailable,
            IdentityErrorCodes.SmsProviderConfigurationError => StatusCodes.Status503ServiceUnavailable,
            IdentityErrorCodes.SmsProviderRejected => StatusCodes.Status422UnprocessableEntity,
            IdentityErrorCodes.SmsProviderUnavailable => StatusCodes.Status503ServiceUnavailable,
            IdentityErrorCodes.SmsRecipientInvalid => StatusCodes.Status400BadRequest,
            IdentityErrorCodes.SmsRecipientBlocked => StatusCodes.Status422UnprocessableEntity,
            IdentityErrorCodes.SmsRateLimited => StatusCodes.Status429TooManyRequests,
            CommerceErrorCodes.SummaryNotAllowed => StatusCodes.Status403Forbidden,
            CommerceErrorCodes.FeatureNotEntitled => StatusCodes.Status403Forbidden,
            CommerceErrorCodes.ContextNotAllowed => StatusCodes.Status403Forbidden,
            CommerceErrorCodes.ResourceNotFound => StatusCodes.Status404NotFound,
            CommerceErrorCodes.CommercialLocked => StatusCodes.Status409Conflict,
            CommerceErrorCodes.TermsIncomplete => StatusCodes.Status422UnprocessableEntity,
            CommerceErrorCodes.MeterUnavailable => StatusCodes.Status503ServiceUnavailable,
            CommerceErrorCodes.SubscriptionRequired => StatusCodes.Status409Conflict,
            CommerceErrorCodes.SubscriptionInactive => StatusCodes.Status409Conflict,
            CommerceErrorCodes.EntitlementRequired => StatusCodes.Status403Forbidden,
            CommerceErrorCodes.QuotaRequired => StatusCodes.Status409Conflict,
            CommerceErrorCodes.QuotaExceeded => StatusCodes.Status409Conflict,
            CommerceErrorCodes.UsageInvalid => StatusCodes.Status400BadRequest,
            CommerceErrorCodes.UsageConflict => StatusCodes.Status409Conflict,
            CommerceErrorCodes.OrderInvalid => StatusCodes.Status400BadRequest,
            CommerceErrorCodes.OrderNotFound => StatusCodes.Status404NotFound,
            CommerceErrorCodes.OrderNotPayable => StatusCodes.Status409Conflict,
            CommerceErrorCodes.OrderIdempotencyConflict => StatusCodes.Status409Conflict,
            CommerceErrorCodes.OrderManagementNotAllowed => StatusCodes.Status403Forbidden,
            CommerceErrorCodes.PlanNotPurchasable => StatusCodes.Status409Conflict,
            CommerceErrorCodes.PaymentInvalid => StatusCodes.Status400BadRequest,
            CommerceErrorCodes.PaymentAttemptNotFound => StatusCodes.Status404NotFound,
            CommerceErrorCodes.PaymentIdempotencyConflict => StatusCodes.Status409Conflict,
            CommerceErrorCodes.PaymentProviderUnavailable => StatusCodes.Status503ServiceUnavailable,
            CommerceErrorCodes.PaymentPendingVerification => StatusCodes.Status409Conflict,
            CommerceErrorCodes.PaymentReferenceInvalid => StatusCodes.Status400BadRequest,
            CommerceErrorCodes.PaymentReferenceConflict => StatusCodes.Status409Conflict,
            CommerceErrorCodes.PaymentAmountMismatch => StatusCodes.Status409Conflict,
            CommerceErrorCodes.PaymentCurrencyMismatch => StatusCodes.Status409Conflict,
            CommerceErrorCodes.PaymentRateLimited => StatusCodes.Status429TooManyRequests,
            NotificationErrorCodes.NotFound => StatusCodes.Status404NotFound,
            NotificationErrorCodes.InvalidQuery => StatusCodes.Status400BadRequest,
            NotificationErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
            NotificationPreferenceErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            NotificationPreferenceErrorCodes.ScopeNotFound => StatusCodes.Status404NotFound,
            NotificationPreferenceErrorCodes.Mandatory => StatusCodes.Status422UnprocessableEntity,
            NotificationPreferenceErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
            NotificationPreferenceErrorCodes.DeviceNotFound => StatusCodes.Status404NotFound,
            NotificationPreferenceErrorCodes.DeviceConflict => StatusCodes.Status409Conflict,
            NotificationPreferenceErrorCodes.PushUnavailable => StatusCodes.Status503ServiceUnavailable,
            AcademicErrorCodes.ClassCreationConflict or AcademicErrorCodes.ClassSettingsConflict => StatusCodes.Status409Conflict,
            MessagingErrorCodes.AcademicActivityQueryInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.AcademicActivityPublicationMissing => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ConversationNotFound => StatusCodes.Status404NotFound,
            "AGE_VERIFICATION_INVALID" => StatusCodes.Status400BadRequest,
            "AGE_SUBJECT_NOT_FOUND" => StatusCodes.Status404NotFound,
            "AGE_VERIFICATION_CONFLICT" => StatusCodes.Status409Conflict,
            "CONVERSATION_INVITATION_REQUIRED" => StatusCodes.Status409Conflict,
            MessagingErrorCodes.DirectRecipientNotAvailable => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ConversationNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.MessageNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.MessagePublishNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ConversationManagementNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ParticipantNotActive => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.OrganizationScopeMismatch => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.DirectConversationConflict => StatusCodes.Status409Conflict,
            MessagingErrorCodes.ConversationCreationConflict => StatusCodes.Status409Conflict,
            MessagingErrorCodes.ConversationArchived => StatusCodes.Status409Conflict,
            MessagingErrorCodes.ParticipantAlreadyActive => StatusCodes.Status409Conflict,
            MessagingErrorCodes.LastOwnerRequired => StatusCodes.Status409Conflict,
            MessagingErrorCodes.OwnershipTransferConflict => StatusCodes.Status409Conflict,
            MessagingErrorCodes.MessageIdempotencyConflict => StatusCodes.Status409Conflict,
            MessagingErrorCodes.MessageNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.MessageNotEditable => StatusCodes.Status409Conflict,
            MessagingErrorCodes.MessageDeleted => StatusCodes.Status409Conflict,
            MessagingErrorCodes.MessageEditConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.MessageAttachmentNotReady => StatusCodes.Status409Conflict,
            MessagingErrorCodes.MessageAttachmentNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.MessageReplyNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.MessageForwardNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.MessageForwardScopeNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ReactionNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.MentionNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.PinNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ChangeCursorInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.ReadCursorInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.DeliveryCursorInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.RealtimeSubscriptionNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ActivityRateLimited => StatusCodes.Status429TooManyRequests,
            MessagingErrorCodes.PresentationInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.PresentationNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.PresentationConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.AdvancedManagementInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.InviteLinkUnavailable => StatusCodes.Status404NotFound,
            MessagingErrorCodes.MemberRestricted => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.TopicInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.TopicNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.TopicClosed => StatusCodes.Status409Conflict,
            MessagingErrorCodes.ScheduledInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.ScheduledNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ScheduledConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.ScheduledReserved => StatusCodes.Status409Conflict,
            MessagingErrorCodes.ScheduledClaimLost => StatusCodes.Status409Conflict,
            MessagingErrorCodes.PollInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.ChecklistInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.ChecklistNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ChecklistConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.ChecklistStateConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.ChecklistStructureImmutable => StatusCodes.Status409Conflict,
            MessagingErrorCodes.PollNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.PollClosed => StatusCodes.Status409Conflict,
            MessagingErrorCodes.PollConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.PollVoteConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.PollVoteImmutable => StatusCodes.Status409Conflict,
            MessagingErrorCodes.SearchQueryRequired => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.SearchQueryInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.SearchCursorInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.SearchNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.UserBlockNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ReportNotAllowed => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ReportMessageNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ReportIdempotencyConflict => StatusCodes.Status409Conflict,
            AssistantContextErrorCodes.Conflict => StatusCodes.Status409Conflict,
            SchoolApplicationErrorCodes.Invalid or SchoolApplicationErrorCodes.SubmissionIncomplete or SchoolApplicationErrorCodes.InitialManagerInvalid => StatusCodes.Status400BadRequest,
            SchoolApplicationErrorCodes.NotFound or SchoolApplicationErrorCodes.FileUnavailable => StatusCodes.Status404NotFound,
            SchoolApplicationErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            SchoolApplicationErrorCodes.Conflict or SchoolApplicationErrorCodes.PaymentReconciliationRequired or SchoolApplicationErrorCodes.ProductDecisionRequired or SchoolApplicationErrorCodes.CommercialTermsUnavailable or SchoolApplicationErrorCodes.NotApproved => StatusCodes.Status409Conflict,
            SupportErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            SupportErrorCodes.NotFound => StatusCodes.Status404NotFound,
            SupportErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            SupportErrorCodes.Conflict => StatusCodes.Status409Conflict,
            SupportErrorCodes.FileUnavailable => StatusCodes.Status404NotFound,
            AddressBookErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            AddressBookErrorCodes.ConsentRequired => StatusCodes.Status403Forbidden,
            AddressBookErrorCodes.Conflict => StatusCodes.Status409Conflict,
            AddressBookErrorCodes.StaleSource => StatusCodes.Status409Conflict,
            AddressBookErrorCodes.CursorInvalid => StatusCodes.Status400BadRequest,
            PhoneChangeErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            PhoneChangeErrorCodes.NotFound => StatusCodes.Status404NotFound,
            PhoneChangeErrorCodes.Conflict or PhoneChangeErrorCodes.DeliveryPending => StatusCodes.Status409Conflict,
            MessagingErrorCodes.ContactInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.ContactSelfNotAllowed => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.ContactTargetNotAvailable => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ContactNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ContactConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.DirectoryPageInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.PeopleSearchInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.PeopleResolveInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.PersonNotDiscoverable => StatusCodes.Status404NotFound,
            MessagingErrorCodes.PrivacyInvalid => StatusCodes.Status400BadRequest,
            MessagingErrorCodes.PrivacyConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.DiscoveryRateLimited => StatusCodes.Status429TooManyRequests,
            MessagingErrorCodes.MessageEditWindowExpired => StatusCodes.Status409Conflict,
            MessagingErrorCodes.MessageDeleteWindowExpired => StatusCodes.Status409Conflict,
            MessagingErrorCodes.ConversationHistoryNotVisible => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ConversationPermissionRequired => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ConversationNotJoinable => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ConversationStateConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.ModerationCaseNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.ModerationPermissionRequired => StatusCodes.Status403Forbidden,
            MessagingErrorCodes.ModerationStateConflict => StatusCodes.Status412PreconditionFailed,
            MessagingErrorCodes.MessageSafetyBlocked => StatusCodes.Status422UnprocessableEntity,
            MessagingErrorCodes.MessageSafetyReviewRequired => StatusCodes.Status422UnprocessableEntity,
            MessagingErrorCodes.MessageSafetyUnavailable => StatusCodes.Status503ServiceUnavailable,
            MessagingErrorCodes.ParticipantNotFound => StatusCodes.Status404NotFound,
            MessagingErrorCodes.OwnershipTransferNotFound => StatusCodes.Status404NotFound,
            SchoolImportErrorCodes.InvalidFile => StatusCodes.Status400BadRequest,
            SchoolImportErrorCodes.FileLimit => StatusCodes.Status413PayloadTooLarge,
            SchoolImportErrorCodes.OperationConflict => StatusCodes.Status409Conflict,
            OrganizationErrorCodes.OrganizationNotFound => StatusCodes.Status404NotFound,
            SchoolOnboardingErrorCodes.PersonNotFound => StatusCodes.Status404NotFound,
            SchoolOnboardingErrorCodes.GuardianNotFound => StatusCodes.Status404NotFound,
            SchoolOnboardingErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            SchoolOnboardingErrorCodes.ConsentRequired => StatusCodes.Status400BadRequest,
            SchoolOnboardingErrorCodes.NamesProtected => StatusCodes.Status403Forbidden,
            SchoolOnboardingErrorCodes.Conflict => StatusCodes.Status409Conflict,
            SchoolOnboardingErrorCodes.AccountLinkConflict => StatusCodes.Status409Conflict,
            SchoolOnboardingErrorCodes.AccountProfileRequired => StatusCodes.Status409Conflict,
            SchoolOnboardingErrorCodes.PersonInUse => StatusCodes.Status409Conflict,
            SchoolOnboardingErrorCodes.GuardianStateConflict => StatusCodes.Status409Conflict,
            OrganizationErrorCodes.InvitationNotFound => StatusCodes.Status404NotFound,
            OrganizationErrorCodes.WorkspaceNotFound => StatusCodes.Status404NotFound,
            OrganizationErrorCodes.InvitationExpired => StatusCodes.Status410Gone,
            OrganizationErrorCodes.InvitationRevoked => StatusCodes.Status410Gone,
            OrganizationErrorCodes.InvitationAlreadyAccepted => StatusCodes.Status409Conflict,
            OrganizationErrorCodes.MembershipNotActive => StatusCodes.Status403Forbidden,
            OrganizationErrorCodes.RoleNotActive => StatusCodes.Status403Forbidden,
            OrganizationErrorCodes.WorkspaceNotAllowed => StatusCodes.Status403Forbidden,
            OrganizationErrorCodes.ConcurrencyConflict => StatusCodes.Status412PreconditionFailed,
            PlatformErrorCodes.AccessDenied => StatusCodes.Status403Forbidden,
            PlatformErrorCodes.UserNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.RoleNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.AssignmentNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.AssignmentConflict => StatusCodes.Status409Conflict,
            PlatformErrorCodes.LastOwnerRequired => StatusCodes.Status409Conflict,
            PlatformErrorCodes.BootstrapClosed => StatusCodes.Status409Conflict,
            PlatformErrorCodes.ReasonRequired => StatusCodes.Status400BadRequest,
            PlatformErrorCodes.QueryInvalid => StatusCodes.Status400BadRequest,
            PlatformErrorCodes.OrganizationNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.ProvisioningNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.MembershipNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.SessionNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.EducationResourceNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.ModerationCaseNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.ModerationStateConflict => StatusCodes.Status409Conflict,
            PlatformErrorCodes.PlanNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.OrderNotFound => StatusCodes.Status404NotFound,
            PlatformErrorCodes.PlanConflict => StatusCodes.Status409Conflict,
            PlatformErrorCodes.SubscriptionConflict => StatusCodes.Status409Conflict,
            PlatformErrorCodes.OrganizationConflict => StatusCodes.Status409Conflict,
            PlatformErrorCodes.ProvisioningConflict => StatusCodes.Status409Conflict,
            PlatformErrorCodes.PlanVersionNotPublished => StatusCodes.Status409Conflict,
            PlatformErrorCodes.MembershipConflict => StatusCodes.Status409Conflict,
            PlatformErrorCodes.LastManagerRequired => StatusCodes.Status409Conflict,
            PlatformErrorCodes.AccountSuspended => StatusCodes.Status409Conflict,
            GuardianErrorCodes.GuardianRelationNotFound => StatusCodes.Status404NotFound,
            GuardianErrorCodes.ChildContextNotFound => StatusCodes.Status404NotFound,
            GuardianErrorCodes.ParentRoleRequired => StatusCodes.Status403Forbidden,
            GuardianErrorCodes.ChildContextNotAllowed => StatusCodes.Status403Forbidden,
            AcademicErrorCodes.PersonalClassNotFound => StatusCodes.Status404NotFound,
            AcademicErrorCodes.PersonalClassRequestConflict => StatusCodes.Status409Conflict,
            AcademicErrorCodes.PersonalClassReviewRequired => StatusCodes.Status409Conflict,
            AcademicErrorCodes.PersonalClassNotReady => StatusCodes.Status409Conflict,
            AcademicErrorCodes.PersonalClassCapacityReached => StatusCodes.Status409Conflict,
            AcademicErrorCodes.PersonalClassMembershipInactive => StatusCodes.Status409Conflict,
            AcademicErrorCodes.PersonalClassLastManagerRequired => StatusCodes.Status409Conflict,
            AcademicErrorCodes.PersonalClassProvisioningFailed => StatusCodes.Status409Conflict,
            AcademicErrorCodes.PersonalClassVersionConflict => StatusCodes.Status409Conflict,
            AcademicErrorCodes.AcademicPeriodNotFound => StatusCodes.Status404NotFound,
            AcademicErrorCodes.CourseNotFound => StatusCodes.Status404NotFound,
            AcademicErrorCodes.ClassNotFound => StatusCodes.Status404NotFound,
            AcademicErrorCodes.LearnerNotFound => StatusCodes.Status404NotFound,
            AcademicLifecycleErrorCodes.PeriodClosed => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.PeriodHasUnresolvedClasses => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.PeriodDateConflict => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.CourseArchived => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.CourseHasUnresolvedClasses => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.ClassLifecycleConflict => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.ClassHasExamAttempts => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.ClassHasOpenExams => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.ClassHasOpenAssignments => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.ClassHasScheduledSessions => StatusCodes.Status409Conflict,
            AcademicLifecycleErrorCodes.ClassHasUnreleasedGrades => StatusCodes.Status409Conflict,
            AcademicErrorCodes.ClassNotActive => StatusCodes.Status409Conflict,
            AcademicErrorCodes.ClassCapacityExceeded => StatusCodes.Status409Conflict,
            AcademicErrorCodes.EnrollmentAlreadyActive => StatusCodes.Status409Conflict,
            AcademicErrorCodes.EnrollmentNotActive => StatusCodes.Status409Conflict,
            AcademicErrorCodes.TeacherAssignmentAlreadyActive => StatusCodes.Status409Conflict,
            AcademicErrorCodes.TeacherAssignmentNotActive => StatusCodes.Status409Conflict,
            AcademicErrorCodes.TeacherNotAllowed => StatusCodes.Status403Forbidden,
            AcademicErrorCodes.ManagerRoleRequired => StatusCodes.Status403Forbidden,
            AcademicErrorCodes.AcademicReadNotAllowed => StatusCodes.Status403Forbidden,
            SchoolErrorCodes.Invalid => StatusCodes.Status400BadRequest,
            SchoolErrorCodes.LessonNotFound => StatusCodes.Status404NotFound,
            SchoolErrorCodes.LessonConflict => StatusCodes.Status409Conflict,
            SchoolErrorCodes.LessonVersionConflict => StatusCodes.Status412PreconditionFailed,
            SchoolErrorCodes.GuardianTargetUnavailable => StatusCodes.Status404NotFound,
            SchoolErrorCodes.GuardianConsentRequired => StatusCodes.Status400BadRequest,
            SchoolErrorCodes.GuardianInvitationConflict => StatusCodes.Status409Conflict,
            AcademicErrorCodes.ScheduleRuleNotFound => StatusCodes.Status404NotFound,
            AcademicErrorCodes.SessionNotFound => StatusCodes.Status404NotFound,
            AcademicErrorCodes.SessionNotActive => StatusCodes.Status409Conflict,
            AcademicErrorCodes.SessionCancelled => StatusCodes.Status409Conflict,
            AcademicErrorCodes.SessionTimeConflict => StatusCodes.Status409Conflict,
            AcademicErrorCodes.ClassSessionConflict => StatusCodes.Status409Conflict,
            AcademicErrorCodes.TeacherSessionConflict => StatusCodes.Status409Conflict,
            AcademicErrorCodes.AttendanceNotAllowed => StatusCodes.Status403Forbidden,
            AcademicErrorCodes.AttendanceAlreadyRecorded => StatusCodes.Status409Conflict,
            AcademicErrorCodes.AttendanceAlreadyChanged => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.AssignmentNotFound => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.AssignmentNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.AssignmentNotDraft => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.AssignmentAlreadyPublished => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.TeacherNotAssigned => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.ExamNotFound => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.ExamNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.ExamStudentPreviewNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.ExamNotDraft => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAlreadyPublished => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamVersionLocked => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamQuestionOrderInvalid => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamNotPublished => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamNotAvailableYet => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamWindowClosed => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAttemptsExhausted => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAttemptNotFound => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.ExamAttemptNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.ExamQuestionSetInvalid => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamStartIdempotencyConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAttemptNotWritable => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamDeadlinePassed => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamWriteLeaseRequired => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamWriteLeaseHeldByOtherSession => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamWriteLeaseStale => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAnswerNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.ExamAttachmentNotAllowed or AssessmentErrorCodes.ExamAttachmentLimitExceeded => StatusCodes.Status400BadRequest,
            AssessmentErrorCodes.ExamAnswerTypeInvalid => StatusCodes.Status400BadRequest,
            AssessmentErrorCodes.ExamAnswerOptionInvalid => StatusCodes.Status400BadRequest,
            AssessmentErrorCodes.ExamAnswerVersionConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAnswerIdempotencyConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAttemptNotFinalizable => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAlreadyFinalized => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamAnswerSetVersionConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamFinalizeIdempotencyConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamFinalizeConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamGradeNotFound => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.ExamGradeNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.ExamGradeAttemptNotFinalized => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamGradeIncomplete => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamGradeScoreInvalid => StatusCodes.Status400BadRequest,
            AssessmentErrorCodes.ExamGradeQuestionNotReviewed => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamGradeAlreadyReleased => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamGradeNotReleased => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamGradeReleaseNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.ExamGradeCorrectionReasonRequired => StatusCodes.Status400BadRequest,
            AssessmentErrorCodes.ExamGradeReleaseConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.ExamGradeReleaseIdempotencyConflict => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.SubmissionNotFound => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.AssignmentRecipientNotFound => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.SubmissionNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.SubmissionFileNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.SubmissionNotDraft => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.SubmissionDeadlinePassed => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.SubmissionAttemptsExhausted => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.SubmissionFileNotReady => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.SubmissionVersionMismatch => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.AssignmentNotSubmittable => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.EvaluationNotFound => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.GradeNotReleased => StatusCodes.Status404NotFound,
            AssessmentErrorCodes.EvaluationNotAllowed => StatusCodes.Status403Forbidden,
            AssessmentErrorCodes.EvaluationSubmissionNotFinal => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.EvaluationNotReadyForRelease => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.EvaluationAlreadyReleased => StatusCodes.Status409Conflict,
            AssessmentErrorCodes.GradeReleaseConflict => StatusCodes.Status409Conflict,
            StorageErrorCodes.FileNotFound => StatusCodes.Status404NotFound,
            StorageErrorCodes.FileNotReady => StatusCodes.Status409Conflict,
            StorageErrorCodes.FileNotAllowed => StatusCodes.Status403Forbidden,
            StorageErrorCodes.FileTooLarge or ApiErrorCodes.RequestTooLarge => StatusCodes.Status413PayloadTooLarge,
            StorageErrorCodes.FileTypeNotAllowed => StatusCodes.Status415UnsupportedMediaType,
            StorageErrorCodes.FileContentInvalid => StatusCodes.Status415UnsupportedMediaType,
            StorageErrorCodes.FileStorageFailed => StatusCodes.Status503ServiceUnavailable,
            StorageErrorCodes.FileUploadFailed => StatusCodes.Status500InternalServerError,
            StorageErrorCodes.FileAlreadyDeleted => StatusCodes.Status409Conflict,
            StorageErrorCodes.FileInUse => StatusCodes.Status409Conflict,
            DetailedReportErrorCodes.ResourceNotFound => StatusCodes.Status404NotFound,
            ReportExportErrorCodes.NotFound => StatusCodes.Status404NotFound,
            ReportExportErrorCodes.NotReady => StatusCodes.Status409Conflict,
            ReportExportErrorCodes.RowLimitExceeded => StatusCodes.Status422UnprocessableEntity,
            ReportExportErrorCodes.UnsupportedFormat => StatusCodes.Status400BadRequest,
            _ => null
        };

    private static ProblemDetails CreateKnownProblem(string code, string message)
    {
        return new ProblemDetails
        {
            Status = GetKnownStatusCode(code) ?? StatusCodes.Status400BadRequest,
            Title = "Request failed",
            Detail = message,
            Type = $"urn:makan:problem:{code.ToLowerInvariant().Replace('_', '-')}",
            Extensions =
            {
                ["code"] = code
            }
        };
    }

    private void LogKnownFailure(HttpContext context, ProblemDetails problem)
    {
        var status = problem.Status ?? StatusCodes.Status500InternalServerError;
        var contractCode = problem.Extensions["code"] as string;
        var safeCode = contractCode is not null &&
            (SafeErrorCodes.Contains(contractCode) || GetKnownStatusCode(contractCode).HasValue)
            ? contractCode
            : "UNRECOGNIZED_ERROR";
        logger.Log(status >= 500 ? LogLevel.Error : LogLevel.Warning,
            new EventId(1003, "KnownRequestFailure"),
            "خطای امن {ErrorCode} با {StatusCode} رخ داد. CorrelationId: {CorrelationId}; TraceId: {TraceId}",
            safeCode, status, context.TraceIdentifier, Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
    }

    private ProblemDetails CreateUnexpectedProblem(string correlationId)
    {
        logger.LogError(new EventId(1001, "UnexpectedError"),
            "خطای امن {ErrorCode} با {StatusCode} رخ داد. CorrelationId: {CorrelationId}; TraceId: {TraceId}",
            "UNEXPECTED_ERROR", StatusCodes.Status500InternalServerError, correlationId,
            Activity.Current?.TraceId.ToString() ?? correlationId);

        return new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Internal server error",
            Detail = "An unexpected error occurred while processing the request.",
            Type = "urn:makan:problem:unexpected-error",
            Extensions =
            {
                ["code"] = "UNEXPECTED_ERROR"
            }
        };
    }
}
