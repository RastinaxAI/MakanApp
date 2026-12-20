using MakanApp.Domain.Intelligence;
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

    public async Task<AiOperationReceipt> OperationAsync(Guid user, Guid session, Guid operation, CancellationToken ct)
    {
        if (operation == Guid.Empty) throw Invalid();
        var context = await AssistantContextResolver.ResolveForReadAsync(accessContextResolver, user, session, ct);
        var learner = await Learner(context, user, session, ct);
        try
        {
            return await conversations.ReadOperationAsync(user, operation, AiConversationIdentity.Fingerprint(context, learner),
                (state, token) => AuthorizeHistory(context, learner, state, token), ct);
        }
        catch (AiServiceException e) when (e.Code is AiConversationErrorCodes.NotFound or AiServiceErrorCodes.ContextNotAllowed or
            AiSourceErrorCodes.NotAllowed or AiSourceErrorCodes.NotFound or AiSourceErrorCodes.ContextMismatch)
        {
            throw AiOperationRecovery.Missing();
        }
        catch (MakanApp.Application.Knowledge.EducationalSourceException)
        {
            throw AiOperationRecovery.Missing();
        }
    }

    public Task<AiHistoryList> SearchAsync(Guid user, Guid session, SearchAiHistoryCommand command, CancellationToken ct)
    {
        if (!AiConversation.ValidLabel(command.Query, 160)) throw Invalid();
        return ListAsync(user, session, command.Limit, command.BeforeUtc, command.BeforeId, ct, command.Query.Trim());
    }

    public async Task ChangeAsync(Guid user, Guid session, Guid id, AiHistoryChange change, CancellationToken ct)
    {
        if (id == Guid.Empty || change is RenameHistory rename && !AiConversation.ValidLabel(rename.Title, 160) ||
            change is ChangeHistoryFeedback feedback && (feedback.ResponseId == Guid.Empty ||
            feedback.Feedback is { } value && (!Enum.IsDefined(value.Rating) ||
                value.Comment != null && !AiConversation.ValidLabel(value.Comment, 1000)))) throw Invalid();
        var context = await accessContextResolver.ResolveAsync(user, session, ct);
        var learner = await Learner(context, user, session, ct);
        await conversations.ApplyAsync(user, id, AiConversationIdentity.Fingerprint(context, learner), change,
            (state, token) => AuthorizeHistory(context, learner, state, token), ct);
    }

    public async Task<AiHistoryList> ListAsync(Guid userId, Guid sessionId, int limit, DateTimeOffset? beforeUtc, Guid? beforeId,
        CancellationToken ct, string? search = null)
    {
        if (limit is < 1 or > 25 || beforeUtc.HasValue != beforeId.HasValue || beforeId == Guid.Empty) throw Invalid();
        var context = await accessContextResolver.ResolveAsync(userId, sessionId, ct);
        var learner = await Learner(context, userId, sessionId, ct);
        var before = beforeUtc.HasValue ? new AiHistoryPosition(beforeUtc.Value.UtcDateTime, beforeId!.Value) : null;
        var found = await conversations.ListAuthorizedAsync(context, AiConversationIdentity.Fingerprint(context, learner),
            before, limit + 1, search, AllowedClasses, ct);
        await EnsureCurrent(context, learner, userId, sessionId, ct);
        var items = found.Take(limit).ToArray();
        return new(context.WorkspaceType.ToString(), context.OrganizationId, context.ActiveRole?.ToString(), context.AssistantClassId,
            items, found.Count > limit ? new(items[^1].UpdatedAtUtc, items[^1].ConversationId) : null);

        async Task<HashSet<Guid>> AllowedClasses(Guid[] ids, CancellationToken token)
        {
            var allowed = new HashSet<Guid>();
            foreach (var group in ids.Distinct().Chunk(AiConversation.MaximumEducationalClasses))
            {
                var current = await scopeStore.GetAuthorizedChatClassesAsync(context, learner, group, group.Length, token);
                allowed.UnionWith(current.Select(c => c.ClassId));
            }
            return allowed;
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
