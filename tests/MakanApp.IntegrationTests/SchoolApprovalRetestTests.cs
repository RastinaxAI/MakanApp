using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Organization;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class CommercialSubscriptionEndpointsTests
{
    [Theory]
    [InlineData(SchoolApplicationStatus.Approved)]
    [InlineData(SchoolApplicationStatus.Rejected)]
    public async Task SchoolFinalDecisionRequiresReviewAndCurrentVersionAndRemainsFinal(SchoolApplicationStatus decision)
    {
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        using var reviewer = SessionClient(host, admin);
        await CompleteSchoolManagerAsync(owner);
        var submitted = await SchoolAction(owner, await SchoolDraftAsync(owner), "submit");
        Assert.Equal(SchoolApplicationStatus.Submitted, submitted.Status);
        var path = $"/api/admin/v1/school-applications/{submitted.Id}/decisions";
        var premature = new SchoolApplicationActionCommand(Guid.NewGuid(), submitted.Version,
            "تأیید آزمایشی", SchoolApplicationStatus.Approved, owner.UserId);
        using var early = await reviewer.PostAsJsonAsync(path, premature, Json);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal(SchoolApplicationErrorCodes.Conflict, await ProblemAsync(early));

        var review = await SchoolAction(admin, submitted, "review", "شروع بررسی");
        Assert.Equal(SchoolApplicationStatus.UnderReview, review.Status);
        using var stale = await reviewer.PostAsJsonAsync(path, premature with { ClientOperationId = Guid.NewGuid() }, Json);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var valid = new SchoolApplicationActionCommand(Guid.NewGuid(), review.Version, "نتیجهٔ بازبینی",
            decision, decision == SchoolApplicationStatus.Approved ? owner.UserId : null);
        var saved = await PostAsync<SchoolApplicationResult>(reviewer, path, valid);
        var repeated = await PostAsync<SchoolApplicationResult>(reviewer, path, valid);
        Assert.Equal(decision, saved.Status);
        Assert.Equal(saved.Version, repeated.Version);
        using var changed = await reviewer.PostAsJsonAsync(path, premature with
        {
            ClientOperationId = Guid.NewGuid(), ExpectedVersion = saved.Version
        }, Json);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);

        await WithDb(async db =>
        {
            var stored = await db.SchoolApplications.SingleAsync(x => x.Id == submitted.Id);
            Assert.Equal(saved.Version, stored.Version);
            Assert.Equal(decision, stored.Status);
            var final = await db.SchoolApplicationDecisions.SingleAsync(
                x => x.ApplicationId == submitted.Id && x.Status != SchoolApplicationStatus.UnderReview);
            Assert.Equal(decision, final.Status);
            Assert.Equal(valid.InitialManagerUserId, final.FinalInitialManagerUserId);
            Assert.Equal(valid.InitialManagerUserId, stored.FinalInitialManagerUserId);
            var auditAction = "school_application." + decision;
            Assert.Single(await db.AdminAuditLogs.Where(x => x.TargetId == submitted.Id.ToString()
                && x.Action == auditAction).ToArrayAsync());
            var orders = db.Orders.Where(x => x.SchoolApplicationId == submitted.Id);
            Assert.False(await db.PaymentAttempts.AnyAsync(x => orders.Any(o => o.Id == x.OrderId)));
            Assert.False(await orders.AnyAsync());
            Assert.False(await db.Memberships.AnyAsync(m => m.UserId == owner.UserId));
        });
        Assert.Empty(host.Services.GetRequiredService<PaymentGatewayTestControl>().CreationRequests);
    }

    [Fact]
    public async Task SchoolFailedApprovalCommitRollsBackDecisionAuditAndReplayReceipt()
    {
        var admin = await AdminAsync();
        var owner = await ActorAsync();
        await CompleteSchoolManagerAsync(owner);
        var submitted = await SchoolAction(owner, await SchoolDraftAsync(owner), "submit");
        var review = await SchoolAction(admin, submitted, "review", "شروع بررسی");
        var command = new SchoolApplicationActionCommand(Guid.NewGuid(), review.Version,
            "تأیید مدیر اولیه", SchoolApplicationStatus.Approved, owner.UserId);
        var path = $"/api/admin/v1/school-applications/{review.Id}/decisions";
        var fault = new InterruptSchoolApproval(review.Id);
        using var free = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        using var host = free.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<MakanDbContext>((_, options) => options.AddInterceptors(fault))));
        using var reviewer = SessionClient(host, admin);
        using var failure = await reviewer.PostAsJsonAsync(path, command, Json);
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        Assert.True(fault.Triggered);
        await WithDb(async db =>
        {
            var application = await db.SchoolApplications.SingleAsync(x => x.Id == review.Id);
            Assert.Equal(SchoolApplicationStatus.UnderReview, application.Status);
            Assert.Equal(review.Version, application.Version);
            Assert.Null(application.FinalInitialManagerUserId);
            Assert.False(await db.SchoolApplicationDecisions.AnyAsync(x => x.ApplicationId == review.Id &&
                x.Status == SchoolApplicationStatus.Approved));
            Assert.False(await db.SchoolApplicationOperations.AnyAsync(x => x.ClientOperationId == command.ClientOperationId));
            Assert.False(await db.AdminAuditLogs.AnyAsync(x => x.TargetId == review.Id.ToString() &&
                x.Action == "school_application.Approved"));
        });
        using var recovery = SessionClient(free, admin);
        var retry = await PostAsync<SchoolApplicationResult>(recovery, path, command);
        Assert.Equal(SchoolApplicationStatus.Approved, retry.Status);
    }

    private sealed class InterruptSchoolApproval(Guid id) : SaveChangesInterceptor
    {
        public bool Triggered { get; private set; }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData,
            int result, CancellationToken cancellationToken = default)
        {
            // خرابی فقط پس از نوشتن تصمیم همین پرونده و پیش از قطعی شدن تراکنش تزریق می‌شود.
            if (eventData.Context?.ChangeTracker.Entries<SchoolApplicationDecision>().Any(x =>
                x.Entity.ApplicationId == id && x.Entity.Status == SchoolApplicationStatus.Approved) == true)
            {
                Assert.NotNull(eventData.Context.Database.CurrentTransaction);
                Triggered = true;
                throw new InvalidOperationException("قطع آزمایشی تراکنش تصمیم آموزشگاه");
            }
            return ValueTask.FromResult(result);
        }
    }
}
