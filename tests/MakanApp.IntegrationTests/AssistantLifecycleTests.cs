using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Identity;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    private static async Task AssertEmptySuccess(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        }
    }

    [Fact]
    public async Task AssistantSearchRouteDistinguishesPathMethodCursorSessionAndExpiry()
    {
        const string search = HistoryRoot + "/search";
        var body = new SearchAiHistoryCommand("علوم");
        using var anonymous = factory.CreateClient();
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        await AssertEmptySuccess(await client.GetAsync("/api/v1/ai/assistant-context"));
        await PersonalKnowledgeContext(client);
        using var challenge = await anonymous.PostAsJsonAsync(search, body, JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, challenge.StatusCode);
        using var invalidVerb = await client.GetAsync(search);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, invalidVerb.StatusCode);
        foreach (var route in new[] { "/api/v2/ai/conversations/search", "/ai/conversations/search" })
        {
            using var unknown = await client.PostAsJsonAsync(route, body, JsonOptions);
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        }
        foreach (var suffix in new[] { "absent", "search%2Fmore" })
        {
            using var mismatch = await client.PostAsJsonAsync(HistoryRoot + "/" + suffix, body, JsonOptions);
            Assert.Equal(HttpStatusCode.MethodNotAllowed, mismatch.StatusCode);
        }
        foreach (var route in new[] { search, search + "/", search + "?limit=0" })
        {
            using var ok = await client.PostAsJsonAsync(route, body, JsonOptions);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            Assert.Empty((await ok.Content.ReadFromJsonAsync<AiHistoryList>(JsonOptions))!.Items);
        }
        using var badCursor = await client.PostAsJsonAsync(search, body with { BeforeId = Guid.NewGuid() }, JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badCursor.StatusCode);
        Assert.Equal(AiServiceErrorCodes.InvalidRequest, await AdaptiveProblem(badCursor));
        using var malformed = await client.GetAsync(HistoryRoot + "/not-a-guid/transcript");
        Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
        using var missing = await client.GetAsync($"{HistoryRoot}/{Guid.NewGuid()}/transcript");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(AiConversationErrorCodes.NotFound, await AdaptiveProblem(missing));
        using var invalid = await client.GetAsync(HistoryRoot + "?limit=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var expires = await db.UserSessions.Where(x => x.UserId == user.UserId).Select(x => x.ExpiresAtUtc).SingleAsync();
        try
        {
            factory.Clock.SetUtcNow(DateTime.SpecifyKind(expires, DateTimeKind.Utc));
            using var expired = await client.PostAsJsonAsync(search, body, JsonOptions);
            Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        }
        finally { factory.Clock.UseSystemTime(); }
        await factory.RevokeSessionByTokenAsync(user.AccessToken);
        using var revoked = await client.PostAsJsonAsync(search, body, JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task AssistantRefreshAndFeedbackSurviveSecondSessionAndRejectInvalidTargets()
    {
        using var setup = factory.CreateClient();
        var owner = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var device = factory.CreateClient();
        var same = await CreateMessagingUserAsync(device, owner.PhoneNumber);
        Assert.Equal(owner.UserId, same.UserId);
        await PersonalKnowledgeContext(device);
        using var outsider = factory.CreateClient();
        var staff = await CreateMessagingUserAsync(outsider);
        await PersonalKnowledgeContext(outsider);
        await factory.ResetPlatformIamAsync();
        await factory.BootstrapPlatformOwnerAsync(staff.UserId);
        using var host = AdaptiveHost();
        using var first = KnowledgeClient(host, setup);
        using var second = KnowledgeClient(host, device);
        using var admin = KnowledgeClient(host, outsider);
        var id = Guid.Parse((await AdaptiveChat(first, new("آزمایش science", null))).ConversationId!);
        var calls = factory.AiService.ProviderCallCount;
        var list = await second.GetFromJsonAsync<AiHistoryList>(HistoryRoot, JsonOptions);
        Assert.Equal(id, Assert.Single(list!.Items).ConversationId);
        var route = $"{HistoryRoot}/{id}";
        await AssertEmptySuccess(await first.PutAsJsonAsync(route + "/title", new RenameAiConversationCommand("شیمی Chemistry")));
        Assert.Equal(id, Assert.Single((await Step10Search(second, "شیمی Chemistry")).Items).ConversationId);
        Assert.Equal(id, Assert.Single((await Step10Search(second, "آزمایش science")).Items).ConversationId);
        var answer = await Step10Answer(second, id);
        var ratingPath = $"{route}/responses/{answer.ResponseId}/feedback";
        var positive = new SetAiFeedbackCommand(FeedbackRating.Positive);
        var negative = new SetAiFeedbackCommand(FeedbackRating.Negative, "نظر دوم");
        await AssertEmptySuccess(await first.PutAsJsonAsync(ratingPath, positive, JsonOptions));
        await AssertEmptySuccess(await first.PutAsJsonAsync(ratingPath, positive, JsonOptions));
        Assert.Equal(positive.Rating, (await Step10Answer(second, id)).Feedback!.Rating);
        await AssertEmptySuccess(await second.PutAsJsonAsync(ratingPath, negative, JsonOptions));
        Assert.Equal(negative.Comment, (await Step10Answer(first, id)).Feedback!.Comment);

        using var invalid = await first.PutAsJsonAsync(ratingPath, new { rating = "Invalid" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var longComment = await first.PutAsJsonAsync(ratingPath, positive with { Comment = new string('a', 1001) }, JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, longComment.StatusCode);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var prompt = await db.AiConversationTurns.Where(x => x.ConversationId == id && x.Role == AiConversationTurnRole.User)
            .Select(x => x.Id).SingleAsync();
        foreach (var path in new[] { $"{route}/responses/{prompt}/feedback", $"{route}/responses/{Guid.NewGuid()}/feedback",
            $"{HistoryRoot}/{Guid.NewGuid()}/responses/{answer.ResponseId}/feedback" })
        {
            using var missing = await first.PutAsJsonAsync(path, positive, JsonOptions);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }
        using var denied = await admin.PutAsJsonAsync(ratingPath, positive, JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var hidden = await admin.GetAsync(route + "/transcript");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Empty((await Step10Search(admin, "شیمی")).Items);
        Assert.Equal(negative.Rating, (await Step10Answer(first, id)).Feedback!.Rating);
        await AssertEmptySuccess(await second.DeleteAsync(ratingPath));
        Assert.Null((await Step10Answer(first, id)).Feedback);
        var saved = await db.Set<AiResponseFeedback>().AsNoTracking().SingleAsync(x => x.ResponseId == answer.ResponseId);
        Assert.NotNull(saved.RemovedAtUtc);
        await AssertEmptySuccess(await first.DeleteAsync(route));
        Assert.Empty((await Step10Search(second, "آزمایش")).Items);
        Assert.Empty((await second.GetFromJsonAsync<AiHistoryList>(HistoryRoot, JsonOptions))!.Items);
        using var deleted = await second.PutAsJsonAsync(ratingPath, positive, JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
        Assert.Equal(calls, factory.AiService.ProviderCallCount);
    }

    [Fact]
    public async Task AssistantTwoOrganizationsWithSameRoleNeverShareHistoryOrFeedback()
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        var a = await factory.CreateOrganizationAsync("مبدأ گفتگو");
        var b = await factory.CreateOrganizationAsync("مقصد گفتگو");
        var one = await factory.CreateMembershipAsync(user.UserId, a, OrganizationRole.Manager);
        var two = await factory.CreateMembershipAsync(user.UserId, b, OrganizationRole.Manager);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        const string selection = "/api/v1/ai/assistant-context";
        using var first = await client.PutAsJsonAsync(selection,
            new SelectAssistantContextCommand(AssistantDataContextKind.Organization, Guid.NewGuid(), one.MembershipId, OrganizationRole.Manager), JsonOptions);
        first.EnsureSuccessStatusCode();
        var current = (await first.Content.ReadFromJsonAsync<AssistantContextResult>(JsonOptions))!;
        Assert.Equal(a, current.OrganizationId);
        var id = Guid.Parse((await AdaptiveChat(client, new("محرمانه مدرسه اول", null))).ConversationId!);
        var answer = await Step10Answer(client, id);
        using var second = await client.PutAsJsonAsync(selection,
            new SelectAssistantContextCommand(AssistantDataContextKind.Organization, Guid.NewGuid(), two.MembershipId,
                OrganizationRole.Manager, ExpectedVersion: current.Version), JsonOptions);
        second.EnsureSuccessStatusCode();
        Assert.Equal(b, (await second.Content.ReadFromJsonAsync<AssistantContextResult>(JsonOptions))!.OrganizationId);
        Assert.Empty((await Step10Search(client, "مدرسه")).Items);
        using var hidden = await client.GetAsync($"{HistoryRoot}/{id}/transcript");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var denied = await client.PutAsJsonAsync($"{HistoryRoot}/{id}/responses/{answer.ResponseId}/feedback",
            new SetAiFeedbackCommand(FeedbackRating.Negative), JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        (await db.Memberships.SingleAsync(x => x.Id == two.MembershipId)).Suspend();
        await db.SaveChangesAsync();
        using var revoked = await client.PostAsJsonAsync(HistoryRoot + "/search", new SearchAiHistoryCommand("مدرسه"), JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Equal(AiServiceErrorCodes.ContextNotAllowed, await AdaptiveProblem(revoked));
    }

    [Fact]
    public async Task AssistantPendingTurnIsInvisibleAndDeleteStopsCompletionAfterDelta()
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        var operation = Guid.NewGuid();
        var id = Guid.NewGuid();
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.AiService.Reset();
        factory.AiService.StreamGate = async ct => { reached.TrySetResult(); await resume.Task.WaitAsync(ct); };
        try
        {
            var stream = client.PostAsJsonAsync(ChatApi + "/stream",
                new SendAiChatCommand("پاسخ نیمه کامل", id) { OperationId = operation }, JsonOptions);
            try
            {
                await reached.Task.WaitAsync(TimeSpan.FromSeconds(30));
                Assert.Empty((await client.GetFromJsonAsync<AiHistoryList>(HistoryRoot, JsonOptions))!.Items);
                Assert.Empty((await client.GetFromJsonAsync<AiTranscriptPage>($"{HistoryRoot}/{id}/transcript", JsonOptions))!.Items);
                await AssertEmptySuccess(await client.DeleteAsync($"{HistoryRoot}/{id}"));
            }
            finally { resume.TrySetResult(); }
            using var result = await stream;
            var wire = await result.Content.ReadAsStringAsync();
            Assert.Contains("event: delta", wire);
            Assert.Contains("event: error", wire);
            Assert.DoesNotContain("event: done", wire);
            Assert.Equal(1, factory.AiService.ProviderCallCount);
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            Assert.NotNull((await db.AiConversations.AsNoTracking().SingleAsync(x => x.Id == id)).DeletedAtUtc);
            Assert.False(await db.AiConversationTurns.AnyAsync(x => x.OwnerUserId == user.UserId && x.IsCompleted));
        }
        finally { factory.AiService.Reset(); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AssistantLostResponseAndUnknownOutcomeSurviveHostRecreationWithoutRegeneration(bool completed)
    {
        using var setup = factory.CreateClient();
        var owner = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        factory.AiService.Reset();
        var command = new SendAiChatCommand("بازخوانی مستقل", null) { OperationId = Guid.NewGuid() };
        using (var host = AdaptiveHost())
        using (var client = KnowledgeClient(host, setup))
        {
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.PostAsJsonAsync(ChatApi, command, JsonOptions, cancel.Token));
            Assert.Equal(0, factory.AiService.ProviderCallCount);
            if (!completed) factory.AiService.FailNext(new AiServiceException(AiServiceErrorCodes.ServiceTimeout, "پایان مهلت", 504));
            using var request = new HttpRequestMessage(HttpMethod.Post, ChatApi) { Content = JsonContent.Create(command, options: JsonOptions) };
            // بدنه خوانده نمی‌شود تا کلاینت هویت گفتگو را از فهرست مجاز دوباره پیدا کند.
            using var lost = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal(completed ? HttpStatusCode.OK : HttpStatusCode.GatewayTimeout, lost.StatusCode);
        }
        using var next = AdaptiveHost();
        using var reopened = KnowledgeClient(next, setup);
        using var repeated = await reopened.PostAsJsonAsync(ChatApi, command, JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal(completed ? AiInvocationErrorCodes.Completed : AiInvocationErrorCodes.Unknown, await AdaptiveProblem(repeated));
        Assert.Equal(1, factory.AiService.ProviderCallCount);
        var list = await reopened.GetFromJsonAsync<AiHistoryList>(HistoryRoot, JsonOptions);
        if (completed) Assert.Equal(command.Message, (await Step10Answer(reopened, Assert.Single(list!.Items).ConversationId)).UserText);
        else Assert.Empty(list!.Items);
        await using var scope = next.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var reservation = await db.UsageReservations.SingleAsync(x => x.ConsumerUserId == owner.UserId && x.OperationId == command.OperationId);
        Assert.Equal(completed ? UsageReservationStatus.Consumed : UsageReservationStatus.Unknown, reservation.Status);
        Assert.Equal(completed ? 2 : 0, await db.AiConversationTurns.CountAsync(x => x.OperationId == command.OperationId && x.IsCompleted));
    }
}
