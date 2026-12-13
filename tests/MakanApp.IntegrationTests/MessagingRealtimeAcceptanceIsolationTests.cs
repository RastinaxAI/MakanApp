using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    // بودجهٔ تحویل هر سناریو باید از صف تست‌های قبلی مستقل باشد؛ Worker و مجوزهای واقعی حفظ می‌شوند.
    private static async Task RunIsolatedRealtimeAcceptanceAsync(Func<MessagingEndpointsTests, Task> scenario)
    {
        var isolated = MakanAppWebApplicationFactory.CreateKnowledgeProbe();
        try
        {
            await ((IAsyncLifetime)isolated).InitializeAsync();
            await scenario(new MessagingEndpointsTests(isolated));
        }
        finally
        {
            await ((IAsyncLifetime)isolated).DisposeAsync();
        }
    }

    [Fact]
    public async Task RealtimeAcceptanceRemainsIndependentOfAnotherHostsBlockedOutbox()
    {
        var blocked = MakanAppWebApplicationFactory.CreateKnowledgeProbe();
        var publicationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePublication = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await ((IAsyncLifetime)blocked).InitializeAsync();
            var control = blocked.Services.GetRequiredService<RealtimeFailureSwitch>();
            control.BeforePublication = async (_, ct) =>
            {
                publicationStarted.TrySetResult();
                await releasePublication.Task.WaitAsync(ct);
            };
            var blockedScenario = new MessagingEndpointsTests(blocked);
            using var setup = await blockedScenario.CreateAdvancedConversationSetupAsync();
            var message = await SendMessageAndReadAsync(setup.FirstClient,
                setup.ConversationId, Guid.NewGuid(), "صف مستقل آزمایشی");
            await publicationStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));

            // سناریوی رسانه همچنان HTTP، تصمیم Safety، SignalR، hash بایت و retry واقعی را می‌سنجد.
            await RunIsolatedRealtimeAcceptanceAsync(scenario => scenario.VerifyReviewedMediaDeliveryAsync());
            await RunIsolatedRealtimeAcceptanceAsync(scenario => scenario.VerifyOfficialManagerFirstActivityAsync());

            await using var scope = blocked.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            var pending = await (from row in db.MessagingRealtimeOutboxMessages.AsNoTracking()
                join change in db.MessagingChangeEvents.AsNoTracking() on row.ChangeEventId equals change.Id
                where change.ResourceId == message.MessageId
                select row.DispatchedAtUtc).SingleAsync();
            Assert.Null(pending);
            Assert.False(releasePublication.Task.IsCompleted);
        }
        finally
        {
            releasePublication.TrySetResult();
            await ((IAsyncLifetime)blocked).DisposeAsync();
        }
    }
}