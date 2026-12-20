using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using MakanApp.Application.Ai;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Intelligence;
using MakanApp.Infrastructure.Ai;
using MakanApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    private static string ReceiptPath(Guid id) => $"/api/v1/ai/operations/{id:D}";

    private static async Task<AiOperationReceipt> Receipt(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync(ReceiptPath(id));
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        var receipt = await response.Content.ReadFromJsonAsync<AiOperationReceipt>(JsonOptions);
        Assert.NotNull(receipt);
        Assert.Equal(id, receipt.OperationId);
        Assert.False(receipt.CanRetry);
        Assert.False(receipt.CanCancel);
        return receipt;
    }

    [Fact]
    public async Task OperationRecoveryAfterRestartIsOwnerOnlyAndIndependentOfSession()
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var device = factory.CreateClient();
        var otherSession = await CreateMessagingUserAsync(device, user.PhoneNumber);
        Assert.Equal(user.UserId, otherSession.UserId);
        // نشست دوم عمداً بدون انتخاب ذخیره‌شده وارد می‌شود.
        using var foreign = factory.CreateClient();
        await CreateMessagingUserAsync(foreign);
        await PersonalKnowledgeContext(foreign);
        var id = Guid.NewGuid();
        var command = new SendAiChatCommand("private-sentinel", null) { OperationId = id };
        factory.AiService.Reset();
        using (var first = AdaptiveHost())
        using (var client = KnowledgeClient(first, setup))
        {
            using var lost = await client.PostAsJsonAsync(ChatApi, command, JsonOptions);
            lost.EnsureSuccessStatusCode();
        }
        using var second = AdaptiveHost();
        using var owner = KnowledgeClient(second, device);
        using var outsider = KnowledgeClient(second, foreign);
        using var anonymous = second.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(ReceiptPath(id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(ReceiptPath(Guid.Empty))).StatusCode);
        foreach (var target in new[] { id, Guid.NewGuid() })
        {
            using var denied = await outsider.GetAsync(ReceiptPath(target));
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
            Assert.Equal(AiInvocationErrorCodes.NotFound, await AdaptiveProblem(denied));
        }
        await AssertEmptySuccess(await owner.GetAsync("/api/v1/ai/assistant-context"));
        var result = await Receipt(owner, id);
        await AssertEmptySuccess(await owner.GetAsync("/api/v1/ai/assistant-context"));
        Assert.Equal(AiOperationStatus.Completed, result.Status);
        Assert.True(result.ResultAvailable);
        Assert.Equal(result.CompletedAtUtc!.Value.AddDays(7), result.ReceiptExpiresAtUtc);
        Assert.Equal((await Step10Answer(owner, result.ConversationId!.Value)).ResponseId, result.ResponseId);
        var raw = await owner.GetStringAsync(ReceiptPath(id));
        Assert.DoesNotContain("private-sentinel", raw);
        Assert.DoesNotContain("پاسخ آزمایشی", raw);
        using var collision = await owner.PostAsJsonAsync(ChatApi, command with { Message = "متفاوت" }, JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, collision.StatusCode);
        Assert.Equal(AiConversationErrorCodes.OperationConflict, await AdaptiveProblem(collision));
        using var replay = await owner.PostAsJsonAsync(ChatApi, command, JsonOptions);
        Assert.Equal(AiInvocationErrorCodes.Completed, await AdaptiveProblem(replay));
        Assert.Equal(1, factory.AiService.ProviderCallCount);
        await using var scope = second.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var expires = await db.UserSessions.Where(x => x.UserId == user.UserId).MaxAsync(x => x.ExpiresAtUtc);
        try
        {
            factory.Clock.SetUtcNow(DateTime.SpecifyKind(expires, DateTimeKind.Utc));
            Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync(ReceiptPath(id))).StatusCode);
        }
        finally { factory.Clock.UseSystemTime(); }
        await AssertEmptySuccess(await owner.DeleteAsync($"{HistoryRoot}/{result.ConversationId}"));
        using var deleted = await owner.GetAsync(ReceiptPath(id));
        Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
    }

    [Fact]
    public async Task OperationRecoveryExpiryIsConcurrentNonDestructiveAndStillBlocksReplay()
    {
        using var setup = factory.CreateClient();
        await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        var clock = new MakanAppWebApplicationFactory.ControllableTimeProvider();
        using var basis = AdaptiveHost();
        using var host = basis.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IAiConversationStore>(sp =>
            new EfAiConversationStore(sp.GetRequiredService<MakanDbContext>(), clock, sp.GetRequiredService<AiOperationActivity>()))));
        using var client = KnowledgeClient(host, setup);
        factory.AiService.Reset();
        var id = Guid.NewGuid();
        var cmd = new SendAiChatCommand("ماندگاری", null) { OperationId = id };
        await AdaptiveChat(client, cmd);
        var info = await Receipt(client, id);
        var path = $"{HistoryRoot}/{info.ConversationId}/responses/{info.ResponseId}/feedback";
        await AssertEmptySuccess(await client.PutAsJsonAsync(path, new SetAiFeedbackCommand(FeedbackRating.Positive), JsonOptions));
        clock.SetUtcNow(info.ReceiptExpiresAtUtc!.Value.AddTicks(-1));
        Assert.Equal(info, await Receipt(client, id));
        clock.SetUtcNow(info.ReceiptExpiresAtUtc.Value);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            using var response = await client.GetAsync(ReceiptPath(id));
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(AiInvocationErrorCodes.NotFound, await AdaptiveProblem(response));
        }));
        using var retry = await client.PostAsJsonAsync(ChatApi, cmd, JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        Assert.Equal(1, factory.AiService.ProviderCallCount);
        var answer = await Step10Answer(client, info.ConversationId!.Value);
        Assert.Equal(FeedbackRating.Positive, answer.Feedback?.Rating);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Equal(2, await db.AiConversationTurns.CountAsync(x => x.OperationId == id));
        Assert.Equal(UsageReservationStatus.Consumed, (await db.UsageReservations.SingleAsync(x => x.OperationId == id)).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OperationRecoveryConcurrentStreamWithSecondHostDoesNotRedispatch(bool disconnect)
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var first = AdaptiveHost();
        using var second = AdaptiveHost();
        using var observer = KnowledgeClient(second, setup);
        using var client = KnowledgeClient(first, setup);
        await using var scope = first.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var session = await db.UserSessions.Where(x => x.UserId == user.UserId).Select(x => x.Id).SingleAsync();
        var service = scope.ServiceProvider.GetRequiredService<IAiChatService>();
        var id = Guid.NewGuid();
        var cmd = new SendAiChatCommand("پرسش", null) { OperationId = id };
        factory.AiService.Reset();
        using var lifetime = new CancellationTokenSource();
        await using var stream = service.StreamChatAsync(user.UserId, session, "test-recovery", cmd, lifetime.Token).GetAsyncEnumerator();
        Assert.True(await stream.MoveNextAsync());
        Assert.True(await stream.MoveNextAsync());
        Assert.IsType<AiChatStreamDelta>(stream.Current);
        Assert.Equal(AiOperationStatus.Processing, (await Receipt(client, id)).Status);
        Assert.Equal(AiOperationStatus.Unknown, (await Receipt(observer, id)).Status);
        using var collision = await observer.PostAsJsonAsync(ChatApi + "/stream", cmd, JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, collision.StatusCode);
        Assert.Equal(AiInvocationErrorCodes.InProgress, await AdaptiveProblem(collision));
        if (disconnect)
        {
            lifetime.Cancel();
            await stream.DisposeAsync();
        }
        else
        {
            Assert.True(await stream.MoveNextAsync());
            Assert.True(await stream.MoveNextAsync());
            Assert.IsType<AiChatStreamDone>(stream.Current);
            lifetime.Cancel();
        }
        var result = await Receipt(observer, id);
        Assert.Equal(disconnect ? AiOperationStatus.Unknown : AiOperationStatus.Completed, result.Status);
        Assert.Equal(!disconnect, result.ResultAvailable);
        using var retry = await observer.PostAsJsonAsync(ChatApi + "/stream", cmd, JsonOptions);
        Assert.Equal(disconnect ? AiInvocationErrorCodes.Unknown : AiInvocationErrorCodes.Completed, await AdaptiveProblem(retry));
        Assert.Equal(1, factory.AiService.ProviderCallCount);
        Assert.Equal(disconnect ? 0 : 2, await db.AiConversationTurns.CountAsync(x => x.OperationId == id && x.IsCompleted));
    }

    [Fact]
    public async Task OperationRecoveryCancellationBeforeDispatchIsRecordedWithoutProvider()
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<MakanDbContext>();
        var session = await db.UserSessions.Where(x => x.UserId == user.UserId).Select(x => x.Id).SingleAsync();
        var context = await services.GetRequiredService<AssistantContextResolver>().ResolveAsync(user.UserId, session, default);
        var store = services.GetRequiredService<IAiConversationStore>();
        var executor = services.GetRequiredService<IAiInvocationExecutor>();
        var id = Guid.NewGuid();
        var command = new SendAiChatCommand("لغو", null) { OperationId = id };
        var intent = PersonalAiChatIntent.Create(user.UserId, session, context, "cancel", command);
        var hash = AiInvocationExecutor.Fingerprint(intent, context);
        var binding = AiConversationIdentity.Fingerprint(context, null);
        await store.OpenAsync(user.UserId, null, id, binding, hash, (_, _) => Task.CompletedTask, default);
        using var lifetime = new CancellationTokenSource();
        var calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            executor.ExecuteAsync(user.UserId, session, intent, (_, _) => Task.FromResult((++calls).ToString()),
                token => { lifetime.Cancel(); token.ThrowIfCancellationRequested(); return Task.CompletedTask; },
                new(id), lifetime.Token));
        Assert.Equal(0, calls);
        Assert.Equal(AiOperationStatus.Cancelled, (await Receipt(client, id)).Status);
        using var retry = await client.PostAsJsonAsync(ChatApi, command, JsonOptions);
        Assert.Equal(AiInvocationErrorCodes.Failed, await AdaptiveProblem(retry));
    }

    private sealed class AbortAnswerSave : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("test-rollback");
    }

    [Fact]
    public async Task OperationRecoveryRollsBackPartialPairAndReconcilesCommitBeforeFinalize()
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<MakanDbContext>();
        var session = await db.UserSessions.Where(x => x.UserId == user.UserId).Select(x => x.Id).SingleAsync();
        var context = await services.GetRequiredService<AssistantContextResolver>().ResolveAsync(user.UserId, session, default);
        var binding = AiConversationIdentity.Fingerprint(context, null);
        var id = Guid.NewGuid();
        var hash = RandomNumberGenerator.GetBytes(32);
        var store = services.GetRequiredService<IAiConversationStore>();
        var state = await store.OpenAsync(user.UserId, null, id, binding, hash, (_, _) => Task.CompletedTask, default);
        var reservation = UsageReservation.CreateUnmetered(user.UserId, CommerceContextType.Personal, user.UserId, id, hash, DateTime.UtcNow);
        db.UsageReservations.Add(reservation);
        await db.SaveChangesAsync();
        var intercepted = new DbContextOptionsBuilder<MakanDbContext>(services.GetRequiredService<DbContextOptions<MakanDbContext>>())
            .AddInterceptors(new AbortAnswerSave()).Options;
        await using var isolated = new MakanDbContext(intercepted);
        Task Complete(IAiConversationStore writer) => writer.CompleteAsync(user.UserId, state.ConversationId, id,
            binding, "پرسش", "پاسخ", [], (_, _) => Task.CompletedTask, default);
        var abort = await Assert.ThrowsAsync<InvalidOperationException>(() => Complete(new EfAiConversationStore(isolated, factory.Clock)));
        Assert.Equal("test-rollback", abort.Message);
        Assert.False(await db.AiConversationTurns.AnyAsync(t => t.OperationId == id && t.IsCompleted));
        Assert.Equal(AiOperationStatus.Unknown, (await Receipt(client, id)).Status);
        await Complete(store);
        Assert.Equal(AiOperationStatus.Completed, (await Receipt(client, id)).Status);
        Assert.Equal(UsageReservationStatus.Reserved, (await db.UsageReservations.AsNoTracking().SingleAsync(x => x.OperationId == id)).Status);
    }
}
