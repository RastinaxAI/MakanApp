using System.Data;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Organization;
using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Storage;
using MakanApp.Infrastructure.Knowledge;
using Microsoft.EntityFrameworkCore;

namespace MakanApp.Infrastructure.Ai;

public sealed partial class EfAiConversationStore
{
    public async Task<IReadOnlyList<AiHistoryConversation>> ListAuthorizedAsync(AccessContext context, byte[] binding,
        AiHistoryPosition? before, int limit, string? search, Func<Guid[], CancellationToken, Task<HashSet<Guid>>> allowedClasses,
        CancellationToken ct)
    {
        var items = new List<AiHistoryConversation>(limit);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var owned = db.AiConversations.AsNoTracking().Where(c => c.OwnerUserId == context.UserId && c.ContextFingerprint == binding &&
            c.DeletedAtUtc == null && db.AiConversationTurns.Any(t => t.ConversationId == c.Id &&
                t.Role == AiConversationTurnRole.Assistant && t.IsCompleted));
        if (search is not null)
            owned = owned.Where(c => c.Title != null && c.Title.Contains(search) ||
                db.AiConversationTurns.Any(t => t.ConversationId == c.Id && t.OwnerUserId == context.UserId &&
                    t.IsCompleted && t.Text != null && t.Text.Contains(search)));
        while (items.Count < limit)
        {
            var query = owned;
            if (before is { } cursor)
                query = query.Where(c => c.UpdatedAtUtc < cursor.UpdatedAtUtc ||
                    c.UpdatedAtUtc == cursor.UpdatedAtUtc && c.Id.CompareTo(cursor.ConversationId) < 0);
            var batch = await query.OrderByDescending(c => c.UpdatedAtUtc).ThenByDescending(c => c.Id).Take(32).ToListAsync(ct);
            if (batch.Count == 0) break;
            var pins = batch.SelectMany(c => c.SourcePins).Distinct().ToArray();
            var sources = await ReadableSources(context, pins, ct);
            var classes = await allowedClasses(batch.SelectMany(c => c.EducationalClassIds)
                .Concat(sources.Values.OfType<Guid>()).Distinct().ToArray(), ct);
            foreach (var conversation in batch)
            {
                if (conversation.EducationalClassIds.All(classes.Contains) &&
                    conversation.SourcePins.All(pin => sources.TryGetValue(pin, out var cls) && (!cls.HasValue || classes.Contains(cls.Value))))
                    items.Add(new(conversation.Id, DateTime.SpecifyKind(conversation.UpdatedAtUtc, DateTimeKind.Utc), conversation.Title));
                if (items.Count == limit) break;
            }
            if (batch.Count < 32) break;
            before = new(batch[^1].UpdatedAtUtc, batch[^1].Id);
        }
        await tx.CommitAsync(ct);
        return items;
    }

    private sealed record PinRow(Guid SourceId, int Version);

    // فقط کلیدهای نسخهٔ مجاز برای صفحه خوانده می‌شوند. متن منبع و متن پیام از SQL خارج نمی‌شوند.
    private async Task<Dictionary<AiConversationSourcePin, Guid?>> ReadableSources(AccessContext actor,
        AiConversationSourcePin[] pins, CancellationToken ct)
    {
        if (pins.Length == 0) return [];
        var requested = db.Database.SqlQuery<PinRow>($"""
            SELECT SourceId, Version FROM OPENJSON({JsonSerializer.Serialize(pins)})
            WITH (SourceId uniqueidentifier '$.SourceId', Version int '$.Version')
            """);
        var rows = from pin in requested
                   join source in db.EducationalSources on pin.SourceId equals source.Id
                   join v in db.EducationalSourceVersions on new { pin.SourceId, Number = pin.Version } equals new { v.SourceId, v.Number }
                   join f in db.FileAssets on v.FileAssetId equals f.Id
                   where source.PrivateKind == null && source.Status == EducationalSourceStatus.Active &&
                       v.PublicationStatus == SourcePublicationStatus.Published && f.Status == FileAssetStatus.Ready &&
                       (v.SafetyStatus == SourceSafetyStatus.FileValidated || v.SafetyStatus == SourceSafetyStatus.PendingValidation) &&
                       (source.Scope == EducationalSourceScope.Personal && source.OwnerUserId == actor.UserId ||
                        source.OrganizationId != null && source.OrganizationId == actor.OrganizationId &&
                        (source.Scope == EducationalSourceScope.Organization && actor.ActiveRole == OrganizationRole.Manager ||
                         source.Scope == EducationalSourceScope.Class && source.ClassId != null &&
                         (actor.AssistantClassId == null || actor.AssistantClassId == source.ClassId) &&
                         (actor.ActiveRole == OrganizationRole.Teacher || actor.ActiveRole == OrganizationRole.Manager ||
                          actor.ActiveRole == OrganizationRole.Student && source.PublishedVersion != null)))
                   select new { pin.SourceId, pin.Version, source.ClassId };
        var readable = await rows.ToDictionaryAsync(x => new AiConversationSourcePin(x.SourceId, x.Version), x => x.ClassId, ct);
        if (readable.Count == pins.Length || actor.WorkspaceType != WorkspaceType.Organization ||
            actor.OrganizationId is not Guid organizationId || actor.AssistantClassId is not Guid selectedClass ||
            actor.ActiveRole is not (OrganizationRole.Student or OrganizationRole.Teacher or OrganizationRole.Manager))
            return readable;

        // تخصیص فقط برای نسخهٔ منتشرشده و کلاس مقصد انتخابی معتبر است.
        // ListAuthorizedAsync عضویت یا مأموریت جاری همان کلاس را نیز پیش از نمایش بررسی می‌کند.
        var grants = from pin in requested
                     join grant in EducationalSourceAllocationQuery.ActiveClassGrants(db, organizationId)
                         on new { pin.SourceId, pin.Version } equals new { grant.SourceId, Version = grant.SourceVersion }
                     where grant.ClassId == selectedClass
                     select pin;
        foreach (var pin in await grants.ToListAsync(ct))
            readable.TryAdd(new AiConversationSourcePin(pin.SourceId, pin.Version), selectedClass);
        return readable;
    }

    public async Task<IReadOnlyList<AiTranscriptPair>> ReadTranscriptAsync(Guid user, Guid id, byte[] binding, long? before,
        int limit, Func<AiConversationState, CancellationToken, Task> authorize, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var conversation = await Owned(user, id, binding, ct);
        await authorize(State(conversation), ct);
        var pairs = await (from prompt in db.AiConversationTurns.AsNoTracking()
            join answer in db.AiConversationTurns on new { prompt.OwnerUserId, prompt.ConversationId, prompt.OperationId }
                equals new { answer.OwnerUserId, answer.ConversationId, answer.OperationId }
            join rating in db.Set<AiResponseFeedback>().Where(x => x.RemovedAtUtc == null)
                on answer.Id equals rating.ResponseId into ratings
            from rating in ratings.DefaultIfEmpty()
            where prompt.OwnerUserId == user && prompt.ConversationId == id && prompt.Role == AiConversationTurnRole.User &&
                answer.Role == AiConversationTurnRole.Assistant && prompt.IsCompleted && answer.IsCompleted &&
                (!before.HasValue || prompt.Sequence < before)
            orderby prompt.Sequence descending
            select new AiTranscriptPair(prompt.Sequence, prompt.Text!, answer.Text!)
            {
                ResponseId = answer.Id,
                Feedback = rating == null ? null : new AiFeedbackResult(rating.Rating, rating.Comment,
                    DateTime.SpecifyKind(rating.UpdatedAtUtc, DateTimeKind.Utc))
            }).Take(limit).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return pairs;
    }
}
