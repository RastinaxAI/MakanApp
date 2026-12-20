using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Platform;
using MakanApp.Infrastructure.Ai;
using MakanApp.Infrastructure.Knowledge;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task OperationHealthRequiresPlatformPermissionAndReturnsOnlyIndependentEvidence()
    {
        const string path = "/api/admin/v1/operations/health";
        await factory.ResetPlatformIamAsync();
        using var owner = factory.CreateClient();
        var user = await CreateMessagingUserAsync(owner);
        await factory.BootstrapPlatformOwnerAsync(user.UserId);
        using var school = await CreateOfficialScenarioAsync(false);
        var health = new UpstreamHealth(factory.Clock);
        using var basis = AdaptiveHost();
        using var host = basis.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton(health);
            services.AddSingleton(new AiServiceOptions { Enabled = true, BaseUrl = "https://private-ai.example.test" });
            services.AddSingleton(Options.Create(new AiKnowledgeOptions { Enabled = true, BaseUrl = "https://private-k.example.test" }));
        }));
        using var client = KnowledgeClient(host, owner);
        using var manager = KnowledgeClient(host, school.Manager);
        using var anonymous = host.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync(path)).StatusCode);
        var calls = factory.AiService.ProviderCallCount;
        var empty = await client.GetFromJsonAsync<PlatformSystemHealth>(path, JsonOptions);
        Assert.Equal(PlatformServiceStatus.Unknown, empty!.AiHealth!.Status);
        Assert.Equal(PlatformServiceStatus.Unknown, empty.KnowledgeHealth!.Status);
        health.Ai.Record(false);
        health.Ai.Record(false);
        health.Knowledge.Record(true);
        var text = await client.GetStringAsync(path);
        Assert.DoesNotContain("private-ai", text);
        Assert.DoesNotContain("private-k", text);
        var view = JsonSerializer.Deserialize<PlatformSystemHealth>(text, JsonOptions)!;
        Assert.Equal(PlatformServiceStatus.Unavailable, view.AiHealth!.Status);
        Assert.Equal(PlatformServiceStatus.Available, view.KnowledgeHealth!.Status);
        Assert.Equal(calls, factory.AiService.ProviderCallCount);
        using var json = JsonDocument.Parse(text);
        foreach (var key in new[] { "aiHealth", "knowledgeHealth" })
            Assert.All(json.RootElement.GetProperty(key).EnumerateObject(), entry =>
                Assert.Contains(entry.Name, new[] { "enabled", "status", "lastCheckedAtUtc", "lastSuccessfulAtUtc",
                    "lastFailedAtUtc", "consecutiveFailures", "refreshAfterSeconds" }));
        await factory.ResetPlatformIamAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task OperationRecoveryOpenApiHasNoInvocationHeadersAndNoCancellationRoute()
    {
        using var client = factory.CreateClient();
        using var spec = await client.GetFromJsonAsync<JsonDocument>("/openapi/v1.json");
        var paths = spec!.RootElement.GetProperty("paths");
        var path = paths.GetProperty("/api/v1/ai/operations/{operationId}");
        var read = path.GetProperty("get");
        Assert.Equal("bearer-session", read.GetProperty("x-authentication").GetString());
        Assert.False(path.TryGetProperty("delete", out _));
        Assert.False(read.TryGetProperty("requestBody", out _));
        Assert.DoesNotContain("X-AI-Operation-Id", read.ToString());
        Assert.Contains(AiInvocationErrorCodes.NotFound, read.GetProperty("responses").GetProperty("404").ToString());
        Assert.Contains("platform.operations.read", paths.GetProperty("/api/admin/v1/operations/health").GetProperty("get").ToString());
    }
}
