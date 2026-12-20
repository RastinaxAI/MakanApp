using MakanApp.Application.Organization;

namespace MakanApp.Application.Ai;

public interface IAiChatService
{
    Task<AiOperationReceipt> OperationAsync(Guid user, Guid session, Guid operation, CancellationToken ct);
    Task<AiChatResult> ChatAsync(
        Guid userId,
        Guid sessionId,
        string correlationId,
        SendAiChatCommand command,
        CancellationToken cancellationToken,
        AiInvocationOptions? invocation = null);
    IAsyncEnumerable<AiChatStreamEvent> StreamChatAsync(Guid userId, Guid sessionId, string correlationId,
        SendAiChatCommand command, CancellationToken cancellationToken, AiInvocationOptions? invocation = null);
    Task<AiHistoryList> ListAsync(Guid userId, Guid sessionId, int limit, DateTimeOffset? beforeUtc, Guid? beforeId, CancellationToken ct, string? search = null);
    Task<AiHistoryList> SearchAsync(Guid user, Guid session, SearchAiHistoryCommand command, CancellationToken ct);
    Task ChangeAsync(Guid user, Guid session, Guid id, AiHistoryChange change, CancellationToken ct);
    Task<AiTranscriptPage> TranscriptAsync(Guid userId, Guid sessionId, Guid id, int limit, long? before, CancellationToken ct);
    Task<AiConversationHistoryResult> HistoryAsync(Guid userId, Guid sessionId, Guid conversationId, CancellationToken ct);
}

public interface IAiScopeStore
{
    Task<IReadOnlyCollection<AiLearnerClassScope>> GetAuthorizedChatClassesAsync(AccessContext context, Guid? learnerId,
        IReadOnlyCollection<Guid>? classIds, int maximumCount, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AiChatPublishedAssignment>> GetPublishedChatAssignmentsAsync(Guid organizationId,
        Guid classId, DateTime nowUtc, int maximumCount, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AiChatPublishedExam>> GetPublishedChatExamsAsync(Guid organizationId,
        Guid classId, DateTime nowUtc, int maximumCount, CancellationToken cancellationToken);

    Task<Guid?> GetActiveLearnerOrganizationPersonIdAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<AiSelectedHomework?> GetPublishedHomeworkAsync(
        Guid organizationId,
        Guid learnerOrganizationPersonId,
        Guid assignmentId,
        CancellationToken cancellationToken);

    Task<AiSelectedExam?> GetPublishedExamAsync(
        Guid organizationId,
        Guid learnerOrganizationPersonId,
        Guid examId,
        CancellationToken cancellationToken);

    Task<AiLearnerClassScope?> GetActiveLearnerClassAsync(
        Guid organizationId,
        Guid learnerOrganizationPersonId,
        Guid classId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AiLearnerClassScope>> GetActiveLearnerClassesAsync(
        Guid organizationId,
        Guid learnerOrganizationPersonId,
        int maximumCount,
        CancellationToken cancellationToken);
}
