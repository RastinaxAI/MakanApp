using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Knowledge;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    private const string LibraryApi = "/api/admin/v1/library/sources";
    private const string ChatApi = "/api/v1/ai/chat";

    [Fact]
    public async Task AssistantLibraryCreationAndReplayUseSameDtoAndNoLocation()
    {
        await factory.ResetPlatformIamAsync();
        using var owner = factory.CreateClient();
        var user = await CreateMessagingUserAsync(owner);
        await factory.BootstrapPlatformOwnerAsync(user.UserId);
        var file = await SourceUpload(owner, true);
        var command = SourceCommand(EducationalSourceScope.Class, file.Id, Guid.NewGuid());
        using var first = await owner.PostAsJsonAsync(LibraryApi, command, JsonOptions);
        using var replay = await owner.PostAsJsonAsync(LibraryApi, command, JsonOptions);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Null(first.Headers.Location);
        Assert.Null(replay.Headers.Location);
        var original = await first.Content.ReadFromJsonAsync<EducationalSourceResult>(JsonOptions);
        var repeated = await replay.Content.ReadFromJsonAsync<EducationalSourceResult>(JsonOptions);
        Assert.False(original!.Replayed);
        Assert.True(repeated!.Replayed);
        Assert.Equal(original.SourceId, repeated.SourceId);
        Assert.Equal(EducationalSourceScope.Library, original.Scope);
        Assert.Null(original.ClassId);
        using var altered = await owner.PostAsJsonAsync(LibraryApi, command with { Title = "تغییر پس از ثبت" }, JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, altered.StatusCode);
        Assert.Equal(SourceErrorCodes.IdempotencyConflict, await AdaptiveProblem(altered));

        using var reader = factory.CreateClient();
        using var anonymous = await reader.PostAsJsonAsync(LibraryApi, command, JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await CreateMessagingUserAsync(reader);
        using var forbidden = await reader.PostAsJsonAsync(LibraryApi, command, JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        Assert.Equal(SourceErrorCodes.NotFound, await AdaptiveProblem(forbidden));
        var otherFile = await SourceUpload(reader, true);
        using var crossOwner = await owner.PostAsJsonAsync(LibraryApi,
            SourceCommand(EducationalSourceScope.Library, otherFile.Id), JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, crossOwner.StatusCode);
        Assert.Equal(SourceErrorCodes.NotAllowed, await AdaptiveProblem(crossOwner));
        using var emptyKey = await owner.PostAsJsonAsync(LibraryApi, command with { ClientOperationId = Guid.Empty }, JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, emptyKey.StatusCode);
    }

    [Fact]
    public async Task AssistantOpenApiDocumentsLibraryCreationAndReplay()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Swagger:Enabled"] = "true" })));
        using var client = host.CreateClient();
        using var doc = await client.GetFromJsonAsync<JsonDocument>("/openapi/v1.json");
        var responses = doc!.RootElement.GetProperty("paths").GetProperty(LibraryApi).GetProperty("post").GetProperty("responses");
        foreach (var status in new[] { "201", "200" })
        {
            var response = responses.GetProperty(status);
            Assert.Equal("#/components/schemas/EducationalSourceResult",
                response.GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
            Assert.False(response.TryGetProperty("headers", out var headers) && headers.TryGetProperty("Location", out _));
        }
    }

    [Theory]
    [InlineData(ChatApi)]
    [InlineData(ChatApi + "/stream")]
    public async Task AssistantOpenApiSeparatesInitialFailureFromTerminalEvents(string route)
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Swagger:Enabled"] = "true" })));
        using var client = host.CreateClient();
        using var doc = await client.GetFromJsonAsync<JsonDocument>("/openapi/v1.json");
        var paths = doc!.RootElement.GetProperty("paths");
        var responses = paths.GetProperty(route).GetProperty("post").GetProperty("responses");
        foreach (var (status, code) in new (string, string)[]
        {
            ("400", AiServiceErrorCodes.InvalidRequest), ("403", AiServiceErrorCodes.ContextNotAllowed),
            ("404", AiConversationErrorCodes.NotFound), ("409", AiInvocationErrorCodes.Unknown),
            ("429", AiServiceErrorCodes.RateLimited), ("502", AiServiceErrorCodes.ResponseInvalid),
            ("503", AiServiceErrorCodes.ServiceUnavailable), ("504", AiServiceErrorCodes.ServiceTimeout)
        })
        {
            var error = responses.GetProperty(status);
            Assert.Contains(error.GetProperty("x-error-codes").EnumerateArray(), c => c.GetString() == code);
            Assert.True(error.GetProperty("content").TryGetProperty("application/problem+json", out _));
        }
        Assert.True(paths.GetProperty(HistoryRoot + "/{conversationId}/history").GetProperty("get")
            .GetProperty("responses").TryGetProperty("404", out _));
        if (route == ChatApi) return;
        var ok = responses.GetProperty("200");
        Assert.True(ok.GetProperty("content").TryGetProperty("text/event-stream", out _));
        Assert.False(ok.GetProperty("content").TryGetProperty("application/problem+json", out _));
        Assert.Contains("AI_STREAM_FAILED", ok.GetProperty("description").GetString());
        Assert.True(ok.GetProperty("headers").TryGetProperty("X-Accel-Buffering", out _));
        Assert.True(ok.GetProperty("headers").TryGetProperty("Cache-Control", out _));
    }

    [Theory]
    [InlineData(429, AiServiceErrorCodes.RateLimited)]
    [InlineData(502, AiServiceErrorCodes.ResponseInvalid)]
    [InlineData(503, AiServiceErrorCodes.ServiceUnavailable)]
    [InlineData(504, AiServiceErrorCodes.ServiceTimeout)]
    public async Task AssistantInitialFailureReturnsProblemBeforeAnyFrame(int status, string code)
    {
        using var setup = factory.CreateClient();
        await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        factory.AiService.Reset();
        foreach (var path in new[] { ChatApi, ChatApi + "/stream" })
        {
            // پیام سطح برنامه برای کاربر است. دادهٔ خصوصی را در خطای درونی سرویس شبیه‌سازی می‌کنیم.
            factory.AiService.FailNext(new AiServiceException(code, "سرویس آزمایشی پاسخ نداد.", status,
                innerException: new HttpRequestException("SYNTHETIC_FAILURE"), upstreamErrorCode: "SYNTHETIC_FAILURE"));
            using var response = await client.PostAsJsonAsync(path, new SendAiChatCommand("آزمون آغاز", null), JsonOptions);
            Assert.Equal(status, (int)response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(code, await AdaptiveProblem(response));
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("event:", body);
            Assert.DoesNotContain("SYNTHETIC_FAILURE", body);
        }
        Assert.Equal(2, factory.AiService.ProviderCallCount);
    }

    [Fact]
    public async Task AssistantTimeoutAfterFirstDeltaIsATerminalEventWithoutSuccess()
    {
        using var setup = factory.CreateClient();
        await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, setup);
        factory.AiService.Reset();
        factory.AiService.StreamFailure = new AiServiceException(AiServiceErrorCodes.ServiceTimeout, "SYNTHETIC_TIMEOUT", 504);
        try
        {
            var operation = Guid.NewGuid();
            using var response = await client.PostAsJsonAsync(ChatApi + "/stream",
                new SendAiChatCommand("پاسخ ناتمام", null) { OperationId = operation }, JsonOptions);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Equal("no", Assert.Single(response.Headers.GetValues("X-Accel-Buffering")));
            Assert.Equal(operation.ToString("D"), Assert.Single(response.Headers.GetValues("X-AI-Operation-Id")));
            var wire = await response.Content.ReadAsStringAsync();
            Assert.Equal(new[] { "event: start", "event: delta", "event: error" },
                wire.Split('\n').Where(s => s.StartsWith("event:", StringComparison.Ordinal)));
            Assert.Contains(AiServiceErrorCodes.ServiceTimeout, wire);
            var frames = wire.Split('\n').Where(line => line.StartsWith("data: ", StringComparison.Ordinal)).ToArray();
            using var start = JsonDocument.Parse(frames[0][6..]);
            using var terminal = JsonDocument.Parse(frames[^1][6..]);
            var error = terminal.RootElement.GetProperty("error");
            Assert.Equal(AiServiceErrorCodes.ServiceTimeout, error.GetProperty("code").GetString());
            Assert.Equal(start.RootElement.GetProperty("requestId").GetString(), error.GetProperty("requestId").GetString());
            Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
            Assert.DoesNotContain("SYNTHETIC_TIMEOUT", wire);
            Assert.Equal(1, factory.AiService.ProviderCallCount);
        }
        finally { factory.AiService.Reset(); }
    }
}
