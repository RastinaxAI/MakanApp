using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Domain.Intelligence;
using MakanApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;
using Xunit.Abstractions;

namespace MakanApp.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class AssistantHistoryPerformanceTests(MakanAppWebApplicationFactory factory, ITestOutputHelper output)
{
    [Fact]
    public Task AssistantHistoryPerformanceKeepsStableCursorsAndBatchedQueries() =>
        new MessagingEndpointsTests(factory).MeasureAssistantHistoryAsync(output);
}

public sealed partial class MessagingEndpointsTests
{
    internal async Task MeasureAssistantHistoryAsync(ITestOutputHelper output)
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        var counter = new HistoryReadCounter();
        using var original = AdaptiveHost();
        using var host = original.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IHostedService>();
            services.AddDbContext<MakanDbContext>((_, options) => options.AddInterceptors(counter));
        }));
        using var client = KnowledgeClient(host, setup);
        const string term = "علوم Science";
        var id = Guid.Parse((await AdaptiveChat(client, new(term, null))).ConversationId!);
        Guid[] ordered;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            var state = await db.AiConversations.SingleAsync(x => x.Id == id);
            var now = DateTime.UtcNow;
            // زمان‌های برابر برای آزمودن ترتیب شناسه در SQL Server عمداً حفظ می‌شوند.
            for (var i = 0; i < 320; i++)
            {
                var item = i < 240 ? state : AiConversation.Create(Guid.NewGuid(), user.UserId, state.ContextFingerprint, now);
                if (i >= 240) db.AiConversations.Add(item);
                var prompt = AiConversationTurn.ReserveUser(user.UserId, item.Id, Guid.NewGuid(), item.ReservePair(now), new byte[32], now);
                var answer = prompt.Complete(term + i, "پاسخ " + i, now);
                db.AiConversationTurns.AddRange(prompt, answer);
            }
            await db.SaveChangesAsync();
            ordered = await db.AiConversations.Where(x => x.OwnerUserId == user.UserId)
                .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync();
            Assert.Equal(81, ordered.Length);
        }

        async Task<(T Page, int Reads)> Measure<T>(string action, Func<Task<T?>> read) where T : class
        {
            var before = counter.Readers;
            var queries = counter.History;
            var watch = Stopwatch.StartNew();
            var page = await read();
            watch.Stop();
            Assert.NotNull(page);
            var historyReads = counter.History - queries;
            Assert.True(historyReads > 0);
            output.WriteLine($"PERF {action} readers={counter.Readers - before} history={historyReads} ms={watch.ElapsedMilliseconds}");
            return (page, historyReads);
        }

        foreach (var search in new[] { false, true })
        {
            async Task<AiHistoryList?> List(int limit, AiHistoryPosition? position = null)
            {
                if (search)
                {
                    using var response = await client.PostAsJsonAsync(HistoryRoot + "/search",
                        new SearchAiHistoryCommand(term, limit, position?.UpdatedAtUtc, position?.ConversationId), JsonOptions);
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadFromJsonAsync<AiHistoryList>(JsonOptions);
                }
                var path = HistoryRoot + $"?limit={limit}";
                if (position != null)
                {
                    var utc = position.UpdatedAtUtc.ToString("O", CultureInfo.InvariantCulture);
                    path += $"&beforeUtc={Uri.EscapeDataString(utc)}&beforeId={position.ConversationId}";
                }
                return await client.GetFromJsonAsync<AiHistoryList>(path, JsonOptions);
            }
            var name = search ? "search" : "list";
            var single = await Measure(name + "-one", () => List(1));
            Assert.Equal(ordered[0], Assert.Single(single.Page.Items).ConversationId);
            var seen = new List<Guid>();
            AiHistoryPosition? next = null;
            do
            {
                var page = await Measure(name + "-" + seen.Count, () => List(25, next));
                if (next == null) Assert.Equal(single.Reads, page.Reads);
                Assert.InRange(page.Page.Items.Count, 1, 25);
                seen.AddRange(page.Page.Items.Select(x => x.ConversationId));
                next = page.Page.Next;
            } while (next != null && seen.Count < ordered.Length);
            Assert.Null(next);
            Assert.Equal(ordered, seen);
        }

        var root = $"{HistoryRoot}/{id}";
        var small = await Measure("transcript-one", () => client.GetFromJsonAsync<AiTranscriptPage>(root + "/transcript?limit=1", JsonOptions));
        Assert.Equal(481L, Assert.Single(small.Page.Items).Sequence);
        var sequences = new List<long>();
        long? before = null;
        do
        {
            var url = root + "/transcript?limit=25" + (before.HasValue ? "&beforeSequence=" + before.Value : "");
            var result = await Measure("transcript-" + sequences.Count, () => client.GetFromJsonAsync<AiTranscriptPage>(url, JsonOptions));
            Assert.Equal(small.Reads, result.Reads);
            Assert.InRange(result.Page.Items.Count, 1, 25);
            sequences.AddRange(result.Page.Items.Select(x => x.Sequence));
            before = result.Page.NextBeforeSequence;
        } while (before.HasValue && sequences.Count < 241);
        Assert.Null(before);
        Assert.Equal(Enumerable.Range(0, 241).Select(x => 481L - 2L * x), sequences);
        var history = await Measure("history", () => client.GetFromJsonAsync<AiConversationHistoryResult>(root + "/history", JsonOptions));
        Assert.Equal(20, history.Page.Turns.Count);
        Assert.Equal("پاسخ 239", history.Page.Turns[^1].Text);
    }

    private sealed class HistoryReadCounter : DbCommandInterceptor
    {
        public int Readers;
        public int History;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Readers);
            if (command.CommandText.Contains("[AiConversation", StringComparison.Ordinal))
                Interlocked.Increment(ref History);
            return ValueTask.FromResult(result);
        }
    }
}
