using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Messaging;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task GlobalMessagingSyntheticPerformanceMeasuresSqlAndLatencyAndBoundsBatchQueriesWithoutNPlusOne()
    {
        using var owner = factory.CreateClient(); using var peer = factory.CreateClient(); owner.BaseAddress = new Uri("https://localhost");
        var a = await CreateMessagingUserAsync(owner); var b = await CreateMessagingUserAsync(peer);
        await SelectGlobalRoleFixtureAsync(owner, a.UserId, "Teacher"); await SelectGlobalRoleFixtureAsync(peer, b.UserId, "Parent");
        var device = Guid.NewGuid(); await GiveDiscoveryConsentAsync(owner, device);
        var registered = new List<MessagingUser> { b };
        for (var index = 0; index < 9; index++)
        {
            using var registration = factory.CreateClient();
            registered.Add(await CreateMessagingUserAsync(registration));
        }
        var metrics = factory.Services.GetRequiredService<MessagingPerformanceMetrics>();
        var observations = new List<object>();
        async Task<HttpResponseMessage> Measure(string name, HttpRequestMessage request, int count = 1)
        {
            using var sample = metrics.Begin(name, count);
            request.Headers.Add(MessagingPerformanceMetrics.HeaderName, sample.Id.ToString());
            var response = await owner.SendAsync(request);
            observations.Add(sample.Finish((int)response.StatusCode));
            response.EnsureSuccessStatusCode(); return response;
        }
        using (var phone = await Measure("exact-phone", new(HttpMethod.Post, "/api/v1/people/resolve") { Content = JsonContent.Create(new ResolvePersonCommand(null, b.PhoneNumber), options: JsonOptions) }))
            Assert.Equal(b.UserId, (await phone.Content.ReadFromJsonAsync<PeopleResolveResult>(JsonOptions))!.Profile!.UserId);
        var small = new ResolvePeopleBatchCommand(device, [new("one", [b.PhoneNumber])]);
        int oneQueryCount;
        using (var sample = metrics.Begin("discovery-one", 1))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/people/resolve-batch") { Content = JsonContent.Create(small, options: JsonOptions) };
            request.Headers.Add(MessagingPerformanceMetrics.HeaderName, sample.Id.ToString());
            using var response = await owner.SendAsync(request); response.EnsureSuccessStatusCode();
            Assert.Equal(b.UserId, Assert.Single(Assert.Single((await response.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!.Results).Matches).UserId);
            observations.Add(sample.Finish((int)response.StatusCode)); oneQueryCount = sample.QueryCount;
        }
        var large = new ResolvePeopleBatchCommand(device, Enumerable.Range(0, 100).Select(index => new ContactDiscoveryItem($"fixture-{index}",
            Enumerable.Range(0, 5).Select(phone => phone == 0 && index < registered.Count ? registered[index].PhoneNumber : (string?)$"+9891{(85000000 + index * 5 + phone):D8}").ToArray())).ToArray());
        using (var sample = metrics.Begin("discovery-100-contacts-500-phones", 500))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/people/resolve-batch") { Content = JsonContent.Create(large, options: JsonOptions) };
            request.Headers.Add(MessagingPerformanceMetrics.HeaderName, sample.Id.ToString());
            using var response = await owner.SendAsync(request); response.EnsureSuccessStatusCode();
            var result = (await response.Content.ReadFromJsonAsync<PeopleBatchResolveResult>(JsonOptions))!;
            Assert.Equal(100, result.Results.Count); Assert.Equal(registered.Count, result.Results.SelectMany(item => item.Matches).Count());
            observations.Add(sample.Finish((int)response.StatusCode));
            Assert.InRange(oneQueryCount, 1, 25); Assert.InRange(sample.QueryCount, 1, oneQueryCount + 1);
        }
        var sync = new ContactSyncCommand(device, Guid.NewGuid(), 1, Enumerable.Range(0, 100).Select(index =>
            new ContactMutation(Guid.NewGuid(), ContactMutationKind.Upsert, null, null, [$"+9891{(86000000 + index):D8}"])).ToArray());
        using (var synchronized = await Measure("private-book-sync-100", new(HttpMethod.Post, "/api/v1/address-book/sync") { Content = JsonContent.Create(sync, options: JsonOptions) }, 100))
            Assert.Equal(100, (await synchronized.Content.ReadFromJsonAsync<ContactSyncResult>(JsonOptions))!.Items.Count);
        DirectConversationResult direct;
        using (var creation = await Measure("global-direct-create", new(HttpMethod.Post, "/api/v1/conversations/direct") { Content = JsonContent.Create(new StartDirectConversationCommand(b.UserId, ConversationScope.Organization), options: JsonOptions) }))
            direct = (await creation.Content.ReadFromJsonAsync<DirectConversationResult>(JsonOptions))!;
        await using var hub = CreateHubConnection(b.AccessToken);
        var arrived = new TaskCompletionSource<MessagingRealtimeNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<MessagingRealtimeNotification>(MessagingRealtimeEventNames.ConversationChanged, change =>
        { if (change.ConversationId == direct.ConversationId && change.Type == MessagingChangeType.MessageCreated) arrived.TrySetResult(change); });
        await hub.StartAsync();
        var started = Stopwatch.GetTimestamp(); MessageReceiptResult receipt;
        using (var send = await Measure("message-send", new(HttpMethod.Post, $"/api/v1/conversations/{direct.ConversationId}/messages") { Content = JsonContent.Create(new SendTextMessageCommand(Guid.NewGuid(), "کارایی با دادهٔ مصنوعی"), options: JsonOptions) }))
            receipt = (await send.Content.ReadFromJsonAsync<MessageReceiptResult>(JsonOptions))!;
        Assert.Equal(receipt.MessageId, (await factory.WaitForRealtimeAsync(arrived.Task, receipt.MessageId, TimeSpan.FromSeconds(15))).ResourceId);
        observations.Add(new { operation = "signalr-send-to-received", elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds, actualUiRender = false });
        using (var inbox = await Measure("account-inbox-page", new(HttpMethod.Get, "/api/v1/conversations/account?limit=1")))
            Assert.Equal(direct.ConversationId, Assert.Single((await inbox.Content.ReadFromJsonAsync<AccountInboxPageResult>(JsonOptions))!.Items).ConversationId);
        using (var history = await Measure("message-history-page", new(HttpMethod.Get, $"/api/v1/conversations/{direct.ConversationId}/messages?limit=1")))
            Assert.Equal(receipt.MessageId, Assert.Single((await history.Content.ReadFromJsonAsync<ConversationMessagePageResult>(JsonOptions))!.Messages).MessageId);
        observations.Add(await WithGlobalMessagingDbAsync(async db =>
        {
            var index = await db.Database.SqlQueryRaw<GlobalPhoneIndexMetadata>("""
                SELECT [name] AS [IndexName], [is_unique] AS [IsUnique]
                FROM sys.indexes WHERE object_id=OBJECT_ID(N'identity.UserCredentials')
                    AND [name]=N'UX_UserCredentials_Kind_Identifier'
                """).SingleAsync();
            Assert.True(index.IsUnique);
            return new { operation = "phone-index-metadata", index.IndexName, index.IsUnique, actualExecutionPlanMeasured = false };
        }));
        SaveGlobalPerformanceEvidence(observations);
    }

    public sealed class GlobalPhoneIndexMetadata
    {
        public string IndexName { get; set; } = string.Empty;
        public bool IsUnique { get; set; }
    }
    private static void SaveGlobalPerformanceEvidence(IReadOnlyCollection<object> samples)
    {
        var directory = Environment.GetEnvironmentVariable("MAKANAPP_TEST_EVIDENCE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(directory)) return;
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "MakanApp.sln"))) current = current.Parent;
        var target = Path.GetFullPath(directory);
        if (current is null || !target.StartsWith(Path.Combine(current.FullName, ".artifacts") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("شاهد فقط در artifact خصوصی مخزن مجاز است.");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "global-messaging-performance-" + Guid.NewGuid().ToString("N") + ".json"), JsonSerializer.Serialize(new
        { environment = "ISOLATED_SYNTHETIC_LOCALDB_TESTSERVER", samples, secretsCaptured = false, productionBenchmark = false,
            memoryMeasurement = "Process allocation delta includes concurrent test workers; not exclusive request allocation.",
            phoneMatchQueryModel = "One bounded credential IN query plus fixed profile/consent batches, existing credential unique index.",
            indexPlanMeasured = false }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
