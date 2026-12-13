using MakanApp.Application.Knowledge;
using MakanApp.Application.Organization;

namespace MakanApp.Application.Ai;

public sealed partial class AiChatService
{
    private async Task AuthorizeHistory(AccessContext context, Guid? learner, AiConversationState state, CancellationToken ct)
    {
        await EnsureCurrent(context, learner, context.UserId, context.SessionId, ct);
        await educationalContext.ReauthorizeHistoryAsync(context, learner, state.EducationalClassIds, ct);
        await sources.ReauthorizeHistoryAsync(context.UserId, context.SessionId, state.SourcePins, null, ct);
        await EnsureCurrent(context, learner, context.UserId, context.SessionId, ct);
    }

    public async Task<AiHistoryList> ListAsync(Guid userId, Guid sessionId, int limit, DateTimeOffset? beforeUtc, Guid? beforeId, CancellationToken ct)
    {
        if (limit is < 1 or > 25 || beforeUtc.HasValue != beforeId.HasValue || beforeId == Guid.Empty) throw Invalid();
        var context = await accessContextResolver.ResolveAsync(userId, sessionId, ct);
        var learner = await Learner(context, userId, sessionId, ct);
        var before = beforeUtc.HasValue ? new AiHistoryPosition(beforeUtc.Value.UtcDateTime, beforeId!.Value) : null;
        var found = await conversations.ListAuthorizedAsync(userId, AiConversationIdentity.Fingerprint(context, learner),
            before, limit + 1, Visible, ct);
        await EnsureCurrent(context, learner, userId, sessionId, ct);
        var items = found.Take(limit).ToArray();
        return new(context.WorkspaceType.ToString(), context.OrganizationId, context.ActiveRole?.ToString(), context.AssistantClassId,
            items, found.Count > limit ? new(items[^1].UpdatedAtUtc, items[^1].ConversationId) : null);

        async Task<bool> Visible(AiConversationState state, CancellationToken token)
        {
            try
            {
                await educationalContext.ReauthorizeHistoryAsync(context, learner, state.EducationalClassIds, token);
                await sources.ReauthorizeHistoryAsync(userId, sessionId, state.SourcePins, null, token);
                return true;
            }
            catch (EducationalSourceException error) when (error.Code is SourceErrorCodes.NotFound or SourceErrorCodes.NotReady)
            {
                return false;
            }
            catch (AiServiceException error) when (error.Code == AiServiceErrorCodes.ContextNotAllowed)
            {
                return false;
            }
        }
    }

    public async Task<AiTranscriptPage> TranscriptAsync(Guid userId, Guid sessionId, Guid id, int limit, long? before, CancellationToken ct)
    {
        if (limit is < 1 or > 25 || before is <= 0) throw Invalid();
        var context = await accessContextResolver.ResolveAsync(userId, sessionId, ct);
        var learner = await Learner(context, userId, sessionId, ct);
        var found = await conversations.ReadTranscriptAsync(userId, id, AiConversationIdentity.Fingerprint(context, learner),
            before, limit + 1, (state, token) => AuthorizeHistory(context, learner, state, token), ct);
        var items = found.Take(limit).ToArray();
        return new(id, items, found.Count > limit ? items[^1].Sequence : null);
    }
}
