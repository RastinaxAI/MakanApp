using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task AdaptiveOpenApiPublishesStreamingProfileBoundsAndOwnerHistoryWithoutInvocationHeaders()
    {
        using var baseHost = AdaptiveHost();
        using var host = baseHost.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Swagger:Enabled"] = "true" })));
        using var client = host.CreateClient(); using var response = await client.GetAsync("/openapi/v1.json"); response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement; var paths = root.GetProperty("paths");
        foreach (var route in new[] { "/api/v1/ai/conversations", "/api/v1/ai/conversations/{conversationId}/transcript" })
        {
            var operation = paths.GetProperty(route).GetProperty("get");
            var historyParameters = operation.GetProperty("parameters");
            Check(operation.GetProperty("responses"), "400", "AI_INVALID_REQUEST");
            if (route.EndsWith("/transcript", StringComparison.Ordinal))
                Check(operation.GetProperty("responses"), "404", "AI_CONVERSATION_NOT_FOUND");
            Assert.DoesNotContain(historyParameters.EnumerateArray(), p => p.GetProperty("in").GetString() == "header" &&
                p.GetProperty("name").GetString() is "X-AI-Payer" or "X-AI-Operation-Id");
        }
        var challenge = paths.GetProperty("/api/v1/auth/otp/challenges").GetProperty("post").GetProperty("responses");
        var verify = paths.GetProperty("/api/v1/auth/otp/verify").GetProperty("post").GetProperty("responses");
        var refresh = paths.GetProperty("/api/v1/auth/refresh").GetProperty("post").GetProperty("responses");
        Check(challenge, "429", "OTP_RATE_LIMITED");
        Check(challenge, "503", "SMS_PROVIDER_UNAVAILABLE");
        Check(verify, "409", "OTP_ALREADY_USED");
        Check(verify, "410", "OTP_EXPIRED");
        Check(refresh, "401", "REFRESH_TOKEN_REUSED");
        Assert.False(refresh.TryGetProperty("410", out _));
        foreach (var responses in new[] { challenge, verify, refresh })
            Assert.False(responses.GetProperty("429").TryGetProperty("headers", out var headers) && headers.TryGetProperty("Retry-After", out _));

        static void Check(JsonElement responses, string status, string code)
        {
            var response = responses.GetProperty(status);
            Assert.Contains(response.GetProperty("x-error-codes").EnumerateArray(), item => item.GetString() == code);
            Assert.True(response.GetProperty("content").TryGetProperty("application/problem+json", out _));
        }

        var stream = paths.GetProperty("/api/v1/ai/chat/stream").GetProperty("post");
        Assert.True(stream.GetProperty("responses").GetProperty("200").GetProperty("content").TryGetProperty("text/event-stream", out _));
        Assert.Contains("AI_SOURCE_STREAMING_NOT_SUPPORTED", stream.GetProperty("description").GetString());
        var history = paths.GetProperty("/api/v1/ai/conversations/{conversationId}/history").GetProperty("get");
        if (history.TryGetProperty("parameters", out var parameters))
            Assert.DoesNotContain(parameters.EnumerateArray(), x => x.GetProperty("name").GetString() is "X-AI-Operation-Id" or "X-AI-Payer");
        var schemas = root.GetProperty("components").GetProperty("schemas");
        var profile = schemas.GetProperty("AiAssistantProfile").GetProperty("properties");
        Assert.Equal(1, profile.GetProperty("gradeLevel").GetProperty("minimum").GetInt32());
        Assert.Equal(12, profile.GetProperty("gradeLevel").GetProperty("maximum").GetInt32());
        Assert.Equal(8, profile.GetProperty("goals").GetProperty("maxItems").GetInt32());
        Assert.Equal(80, profile.GetProperty("goals").GetProperty("items").GetProperty("maxLength").GetInt32());
        var input = schemas.GetProperty("SendAiChatCommand").GetProperty("properties");
        Assert.True(input.TryGetProperty("sourceIntent", out _)); Assert.True(input.TryGetProperty("selectedSources", out _));
        Assert.False(input.TryGetProperty("history", out _));
    }
}
