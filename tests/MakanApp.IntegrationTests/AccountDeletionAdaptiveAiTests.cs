using MakanApp.Application.Identity;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Intelligence;
using MakanApp.Infrastructure.Identity;
using MakanApp.Infrastructure.Knowledge;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class AccountDeletionAcceptanceTests
{
    [Fact]
    public async Task Step10AccountDeletionRollsBackFeedbackAndTurnsThenRetriesWithoutOrphans()
    {
        var owner = await ActorAsync();
        var now = DateTime.UtcNow;
        var id = Guid.NewGuid();
        await Db(async db =>
        {
            var state = AiConversation.Create(id, owner.Id, new byte[32], now);
            db.AiConversations.Add(state);
            foreach (var removed in new[] { false, true })
            {
                var prompt = AiConversationTurn.ReserveUser(owner.Id, id, Guid.NewGuid(), state.ReservePair(now), new byte[32], now);
                var answer = prompt.Complete("question", "answer", now);
                var item = AiResponseFeedback.Create(answer, owner.Id, FeedbackRating.Negative, "fixture", now);
                if (removed) item.Remove(now);
                db.AiConversationTurns.AddRange(prompt, answer);
                db.Add(item);
            }
            state.Delete(now);
            await db.SaveChangesAsync();
        });
        var request = await RequestAsync(owner);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var lifecycle = scope.ServiceProvider.GetRequiredService<IAiAccountDeletionLifecycle>();
            var error = await Assert.ThrowsAsync<AccountDeletionExecutionException>(() => lifecycle.PurgePrivateContextAsync(
                new(request.Id, owner.Id, owner.Session, Guid.NewGuid(), AccountDeletionRequest.CurrentPolicyVersion), default));
            Assert.Equal(AccountDeletionErrorCodes.InvariantFailed, error.Code);
        }
        await OneAsync();
        await OneAsync();
        var claim = await ClaimAsync();
        Assert.NotNull(claim);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var services = scope.ServiceProvider;
            var purger = ActivatorUtilities.CreateInstance<AccountDeletionKnowledgePurger>(services, _knowledge);
            var failure = new FailAfterAiPurge(services.GetRequiredService<IAiAccountDeletionLifecycle>(),
                services.GetRequiredService<MakanDbContext>());
            var workflow = ActivatorUtilities.CreateInstance<AccountDeletionWorkflow>(services, purger, failure);
            await ActivatorUtilities.CreateInstance<AccountDeletionProcessor>(services, workflow, purger)
                .ProcessClaimAsync(claim, default);
            Assert.True(failure.ObservedPurge);
        }
        await Db(async db =>
        {
            Assert.True(await db.AiConversations.AnyAsync(c => c.Id == id && c.DeletedAtUtc != null));
            Assert.Equal(4, await db.AiConversationTurns.CountAsync(t => t.ConversationId == id));
            Assert.Equal(2, await db.Set<AiResponseFeedback>().CountAsync());
            Assert.Equal(1, await db.Set<AiResponseFeedback>().CountAsync(f => f.RemovedAtUtc != null));
            Assert.False(await db.AccountDeletionSteps.AnyAsync(s => s.RequestId == request.Id &&
                s.Step == AccountDeletionStepKind.PurgePrivateAddressBook && s.Status == AccountDeletionStepStatus.Completed));
        });
        _factory.Clock.SetUtcNow(Now.AddMinutes(6));
        await DrainAsync();
        Assert.Equal(AccountDeletionStatus.Completed, await Status(request.Id));
        await Db(async db =>
        {
            Assert.False(await db.Set<AiResponseFeedback>().AnyAsync());
            Assert.False(await db.AiConversationTurns.AnyAsync(t => t.ConversationId == id));
            Assert.False(await db.AiConversations.AnyAsync(c => c.Id == id));
        });
    }

    private sealed class FailAfterAiPurge(IAiAccountDeletionLifecycle inner, MakanDbContext db) : IAiAccountDeletionLifecycle
    {
        public bool ObservedPurge { get; private set; }

        public async Task PurgePrivateContextAsync(AccountDeletionExecutionContext context, CancellationToken ct)
        {
            await inner.PurgePrivateContextAsync(context, ct);
            ObservedPurge = db.Database.CurrentTransaction != null && !await db.Set<AiResponseFeedback>().AnyAsync(ct) &&
                !await db.AiConversationTurns.AnyAsync(t => t.OwnerUserId == context.UserId, ct);
            throw new AccountDeletionExecutionException(AccountDeletionErrorCodes.StepFailed, retryable: true);
        }

        public Task VerifyAsync(AccountDeletionExecutionContext context, CancellationToken ct) => inner.VerifyAsync(context, ct);
    }

    [Fact]
    public async Task AdaptiveAiHistoryIsPurgedByExistingAccountDeletionAndCannotPassToReusedPhone()
    {
        var owner = await ActorAsync(); var other = await ActorAsync();
        var conversation = Guid.NewGuid(); var retained = Guid.NewGuid(); var now = DateTime.UtcNow;
        await Db(async db =>
        {
            foreach (var item in new[] { (User: owner.Id, Conversation: conversation), (User: other.Id, Conversation: retained) })
            {
                var state = AiConversation.Create(item.Conversation, item.User, new byte[32], now);
                var prompt = AiConversationTurn.ReserveUser(item.User, item.Conversation, Guid.NewGuid(), state.ReservePair(now), new byte[32], now);
                var answer = prompt.Complete("PRIVATE_OWNER_PROMPT", "PRIVATE_ASSISTANT_RESPONSE", now);
                db.AiConversations.Add(state); db.AiConversationTurns.AddRange(prompt, answer);
                db.Add(AiResponseFeedback.Create(answer, item.User, FeedbackRating.Positive, null, now));
            }
            await db.SaveChangesAsync();
        });
        var request = await RequestAsync(owner); await DrainAsync(); Assert.Equal(AccountDeletionStatus.Completed, await Status(request.Id));
        await Db(async db =>
        {
            Assert.False(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.AiConversations.Where(x => x.OwnerUserId == owner.Id)));
            Assert.False(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.AiConversationTurns.Where(x => x.OwnerUserId == owner.Id)));
            Assert.True(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.AiConversations.Where(x => x.Id == retained)));
        });
        await Db(async db =>
        {
            var remaining = await db.Set<AiResponseFeedback>().SingleAsync();
            Assert.True(await db.AiConversationTurns.AnyAsync(t => t.Id == remaining.ResponseId &&
                t.OwnerUserId == other.Id && t.ConversationId == retained));
        });
        var replacement = await ActorAsync(owner.Phone); Assert.NotEqual(owner.Id, replacement.Id);
        await Db(async db => Assert.False(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.AiConversations.Where(x => x.OwnerUserId == replacement.Id))));
    }
}
