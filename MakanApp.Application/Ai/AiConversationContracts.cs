using System.Security.Cryptography;
using System.Text.Json;
using MakanApp.Application.Organization;
using MakanApp.Domain.Intelligence;

namespace MakanApp.Application.Ai;

public sealed record AiConversationState(Guid ConversationId, IReadOnlyList<AiConversationSourcePin> SourcePins)
{
    public IReadOnlyCollection<Guid> EducationalClassIds { get; init; } = [];
}
public sealed record AiConversationHistoryResult(string ConversationId, IReadOnlyList<AiHistoryTurn> Turns);

public sealed record AiHistoryPosition(DateTime UpdatedAtUtc, Guid ConversationId);
public sealed record AiHistoryConversation(Guid ConversationId, DateTime UpdatedAtUtc, string? Title = null);
public sealed record AiHistoryList(string Workspace, Guid? OrganizationId, string? Role, Guid? ClassId,
    IReadOnlyList<AiHistoryConversation> Items, AiHistoryPosition? Next);
public sealed record AiTranscriptPair(long Sequence, string UserText, string AssistantText)
{
    public Guid ResponseId { get; init; }
    public AiFeedbackResult? Feedback { get; init; }
}
public sealed record AiTranscriptPage(Guid ConversationId, IReadOnlyList<AiTranscriptPair> Items, long? NextBeforeSequence);

public sealed record SearchAiHistoryCommand(string Query, int Limit = 10, DateTimeOffset? BeforeUtc = null, Guid? BeforeId = null);
public sealed record RenameAiConversationCommand(string Title);
public sealed record SetAiFeedbackCommand(FeedbackRating Rating, string? Comment = null);
public sealed record AiFeedbackResult(FeedbackRating Rating, string? Comment, DateTime UpdatedAtUtc);
public abstract record AiHistoryChange;
public sealed record RenameHistory(string Title) : AiHistoryChange;
public sealed record DeleteHistory : AiHistoryChange;
public sealed record ChangeHistoryFeedback(Guid ResponseId, SetAiFeedbackCommand? Feedback) : AiHistoryChange;

public interface IAiConversationStore
{
    Task<AiOperationReceipt> ReadOperationAsync(Guid user, Guid operation, byte[] binding,
        Func<AiConversationState, CancellationToken, Task> authorize, CancellationToken ct);
    Task ApplyAsync(Guid user, Guid id, byte[] binding, AiHistoryChange change,
        Func<AiConversationState, CancellationToken, Task> authorize, CancellationToken ct);
    Task EnsureVisibleAsync(Guid user, Guid id, byte[] binding, CancellationToken ct);
    Task<IReadOnlyList<AiHistoryConversation>> ListAuthorizedAsync(AccessContext context, byte[] binding, AiHistoryPosition? before,
        int limit, string? search, Func<Guid[], CancellationToken, Task<HashSet<Guid>>> allowedClasses, CancellationToken ct);
    Task<IReadOnlyList<AiTranscriptPair>> ReadTranscriptAsync(Guid user, Guid id, byte[] binding, long? before,
        int limit, Func<AiConversationState, CancellationToken, Task> authorize, CancellationToken ct);
    Task<AiConversationState> OpenAsync(Guid user, Guid? conversation, Guid operation, byte[] binding, byte[] intentHash,
        Func<AiConversationState, CancellationToken, Task> reauthorize, CancellationToken ct);
    Task<(AiConversationState State, IReadOnlyList<AiHistoryTurn> History)> ReadHistoryAsync(Guid user, Guid conversation,
        Guid? excludeOperation, byte[] binding, Func<AiConversationState, CancellationToken, Task> reauthorize, CancellationToken ct);
    Task CompleteAsync(Guid user, Guid conversation, Guid operation, byte[] binding, string userText, string assistantText,
        IReadOnlyList<AiConversationSourcePin> sourcePins, Func<AiConversationState, CancellationToken, Task> reauthorize, CancellationToken ct,
        IReadOnlyCollection<Guid>? educationalClassIds = null);
}

public static class AiConversationIdentity
{
    // نشست در binding نیست تا همان مالک در نشست تازه نیز تاریخچهٔ همان بافت را ببیند.
    public static byte[] Fingerprint(AccessContext context, Guid? learner) => SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
        context.UserId, context.WorkspaceType, context.OrganizationId, context.MembershipId,
        context.ActiveRole, context.SubjectOrganizationPersonId, context.AssistantClassId, Learner = learner }));
}

public static class AiConversationErrorCodes
{
    public const string NotFound = "AI_CONVERSATION_NOT_FOUND";
    public const string OperationConflict = MakanApp.Application.Commerce.CommerceErrorCodes.UsageConflict;
    public const string SourceBindingConflict = "AI_CONVERSATION_SOURCE_BINDING_CONFLICT";
    public const string StreamingNotSupported = "AI_SOURCE_STREAMING_NOT_SUPPORTED";
    public const string InsufficientEvidence = "AI_INSUFFICIENT_EVIDENCE";
}
