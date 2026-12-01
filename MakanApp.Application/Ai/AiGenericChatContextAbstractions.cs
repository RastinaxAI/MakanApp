using MakanApp.Application.Organization;

namespace MakanApp.Application.Ai;

public interface IAiGenericChatContextBuilder
{
    Task<AiAuthorizedContext> BuildAsync(AccessContext context, Guid? learnerId, CancellationToken cancellationToken);
    Task ReauthorizeHistoryAsync(AccessContext context, Guid? learnerId, IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken);
    Task ReauthorizeAsync(AccessContext context, Guid? learnerId, AiChatAuthorizedContext snapshot, CancellationToken cancellationToken);
}

public sealed record AiChatPublishedAssignment(Guid AssignmentId, Guid ClassId, string Title, DateTime DueAtUtc,
    string Status, decimal MaxScore);
public sealed record AiChatPublishedExam(Guid ExamId, Guid ClassId, string Title, DateTime AvailableFromUtc,
    DateTime AvailableUntilUtc, string Status, decimal MaxScore);
