using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Commerce;
using MakanApp.Application.Organization;
using MakanApp.Application.Platform;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Platform;
using MakanApp.Infrastructure.Outbox;
using MakanApp.Infrastructure.Persistence;
using MakanApp.Infrastructure.Platform;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class CommercialSubscriptionEndpointsTests
{
    private static HttpClient SessionClient(WebApplicationFactory<Program> host, TestActor actor)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = actor.Client.DefaultRequestHeaders.Authorization;
        return client;
    }

    [Theory]
    [InlineData(SchoolApplicationKind.LegalOrganization)]
    [InlineData(SchoolApplicationKind.IndividualTeacher)]
    public async Task FreeSchoolApprovalNeedsNoOrderPlanOrSubscriptionAndManagerMustAccept(SchoolApplicationKind kind)
    {
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync();
        var admin = await AdminAsync();
        using var manager = SessionClient(host, owner);
        using var reviewer = SessionClient(host, admin);
        var app = await ApprovedSchoolAsync(owner with { Client = manager }, admin with { Client = reviewer }, kind);
        Assert.Equal("NotRequired", app.Progress!.CommercialState);
        Assert.Equal("AwaitProvisioning", app.NextAction);
        Assert.Null(app.Progress.PlanVersionId);
        Assert.Null(app.Progress.ProvisioningRequestId);
        var route = $"/api/admin/v1/school-applications/{app.Id}/provisioning/retry";
        var command = new SchoolProvisioningRetryCommand(Guid.NewGuid(), app.Version, "آماده‌سازی پروندهٔ مصوب");
        using var denied = await manager.PostAsJsonAsync(route, command, Json);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var request = await PostAsync<SchoolApplicationResult>(reviewer, route, command);
        var replay = await PostAsync<SchoolApplicationResult>(reviewer, route, command);
        Assert.Equal(request.Progress!.ProvisioningRequestId, replay.Progress!.ProvisioningRequestId);
        Assert.Equal(request.Version, replay.Version);
        var payload = JsonSerializer.Serialize(new { RequestId = request.Progress.ProvisioningRequestId });
        await WithDb(async db => Assert.Single(await db.OutboxMessages.Where(m =>
            m.MessageType == EfPlatformOperationsStore.SchoolProvisioningMessageType && m.Payload == payload).ToArrayAsync()));
        await Task.WhenAll(RunWorker(), RunWorker());
        var ready = await GetAsync<SchoolApplicationResult>(manager, $"/api/v1/school-applications/{app.Id}");
        Assert.Equal("Ready", ready.NextAction);
        Assert.Equal(app.Data, ready.Data);
        Assert.Equal(kind, ready.Kind);
        Assert.Equal(app.Documents.Select(d => d.FileAssetId), ready.Documents.Select(d => d.FileAssetId));
        Assert.Equal("Completed", ready.Progress!.ProvisioningState);
        var invitation = Assert.IsType<Guid>(ready.Progress.ManagerInvitationId);
        await WithDb(async db =>
        {
            var intent = Assert.Single(await db.PlatformProvisioningRequests.Where(p => p.SchoolApplicationId == app.Id).ToArrayAsync());
            Assert.Equal(ready.Progress.OrganizationId, intent.OrganizationId);
            Assert.True(intent.IsFreeSchoolRequest());
            Assert.Null(intent.SourcePaymentId);
            Assert.False(await db.Subscriptions.AnyAsync(s => s.OrganizationId == intent.OrganizationId));
            Assert.False(await db.Orders.AnyAsync(o => o.SchoolApplicationId == app.Id));
            Assert.False(await db.Memberships.AnyAsync(m => m.OrganizationId == intent.OrganizationId));
            Assert.Single(await db.Invitations.Where(i => i.OrganizationId == intent.OrganizationId).ToArrayAsync());
            Assert.Equal(app.Data.SchoolName, (await db.Organizations.SingleAsync(o => o.Id == intent.OrganizationId)).Name);
        });
        using var accept = await manager.PostAsync($"/api/v1/invitations/{invitation}/accept", null);
        accept.EnsureSuccessStatusCode();
        var membership = await WithDb(db => db.Memberships.SingleAsync(m => m.OrganizationId == ready.Progress.OrganizationId && m.UserId == owner.UserId));
        await SelectAsync(owner with { Client = manager }, membership.Id, OrganizationRole.Manager);
        var gateway = host.Services.GetRequiredService<PaymentGatewayTestControl>();
        Assert.Empty(gateway.CreationRequests);
        Assert.Empty(gateway.VerificationRequests);

        async Task RunWorker()
        {
            await using var scope = host.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISchoolProvisioningWorkHandler>().HandleAsync(payload, default);
        }
    }

    [Fact]
    public async Task FreeSchoolHoldsOnlyUnresolvedBankAttemptAndContinuesVerifiedPaymentWithoutANewCharge()
    {
        var owner = await ActorAsync(); var admin = await AdminAsync();
        var app = await ApprovedSchoolAsync(owner, admin);
        var order = await PendingSchoolOrderAsync(owner, admin, app);
        var attempt = await PayAsync(owner, order.Order.OrderId);
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        using var reviewer = SessionClient(host, admin);
        var read = $"/api/admin/v1/school-applications/{app.Id}";
        var command = new SchoolProvisioningRetryCommand(Guid.NewGuid(), app.Version, "بررسی تراکنش قدیمی");
        var held = await GetAsync<SchoolApplicationResult>(reviewer, read);
        Assert.Equal("AwaitPaymentReconciliation", held.Progress!.ProvisioningState);
        using var pending = await reviewer.PostAsJsonAsync(read + "/provisioning/retry", command, Json);
        Assert.Equal(HttpStatusCode.Conflict, pending.StatusCode);
        Assert.Equal(SchoolApplicationErrorCodes.PaymentReconciliationRequired, await ProblemAsync(pending));
        await WithDb(async db => Assert.False(await db.PlatformProvisioningRequests.AnyAsync(r => r.SchoolApplicationId == app.Id)));
        await VerifyAsync(attempt.PaymentAttemptId);
        var resumed = await PostAsync<SchoolApplicationResult>(reviewer, read + "/provisioning/retry", command);
        var payload = JsonSerializer.Serialize(new { RequestId = resumed.Progress!.ProvisioningRequestId });
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISchoolProvisioningWorkHandler>().HandleAsync(payload, default);
        var ready = await GetAsync<SchoolApplicationResult>(reviewer, read);
        Assert.Equal("Completed", ready.Progress!.ProvisioningState);
        Assert.Equal(order.Order.OrderId, ready.Progress.OrderId);
        Assert.NotNull(ready.Progress.SubscriptionId);
        Assert.Single(factory.PaymentGateway.CreationRequests);
        Assert.Empty(host.Services.GetRequiredService<PaymentGatewayTestControl>().CreationRequests);
    }

    [Fact]
    public async Task FreeSchoolWithLegacyUnattemptedOrderCanProceedWithoutChangingFinancialHistory()
    {
        var admin = await AdminAsync(); var owner = await ActorAsync();
        var app = await ApprovedSchoolAsync(owner, admin);
        var order = await PendingSchoolOrderAsync(owner, admin, app);
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        using var reviewer = SessionClient(host, admin); using var applicant = SessionClient(host, owner);
        var current = await GetAsync<SchoolApplicationResult>(applicant, $"/api/v1/school-applications/{app.Id}");
        Assert.Equal("NotRequired", current.Progress!.CommercialState);
        var intent = await PostAsync<SchoolApplicationResult>(reviewer, $"/api/admin/v1/school-applications/{app.Id}/provisioning/retry",
            new SchoolProvisioningRetryCommand(Guid.NewGuid(), app.Version, "سفارش قدیمی بدون تراکنش"));
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISchoolProvisioningWorkHandler>()
            .HandleAsync(JsonSerializer.Serialize(new { RequestId = intent.Progress!.ProvisioningRequestId }), default);
        await WithDb(async db =>
        {
            var old = await db.Orders.SingleAsync(o => o.Id == order.Order.OrderId);
            Assert.Equal(MakanApp.Domain.Commerce.OrderStatus.PendingPayment, old.Status);
            Assert.False(await db.PaymentAttempts.AnyAsync(a => a.OrderId == old.Id));
            var request = await db.PlatformProvisioningRequests.SingleAsync(r => r.SchoolApplicationId == app.Id);
            Assert.True(request.IsFreeSchoolRequest());
            Assert.Equal(PlatformProvisioningStatus.Completed, request.Status);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FreeSchoolRechecksCurrentManagerAndApprovedDocumentBeforeCreatingIntent(bool invalidManager)
    {
        var owner = await ActorAsync(); var admin = await AdminAsync();
        var app = await ApprovedSchoolAsync(owner, admin);
        await WithDb(async db =>
        {
            if (invalidManager)
                (await db.Users.SingleAsync(u => u.Id == owner.UserId)).Suspend(factory.Clock.GetUtcNow().UtcDateTime);
            else
            {
                // نبود پیوند مدرک در پروندهٔ قدیمی را شبیه‌سازی می‌کنیم؛ فایلِ دارای Retention دست‌نخورده می‌ماند.
                var binding = await db.SchoolApplicationDocuments.SingleAsync(d => d.ApplicationId == app.Id && d.Revision == app.Revision);
                db.SchoolApplicationDocuments.Remove(binding);
            }
            await db.SaveChangesAsync();
        });
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        using var reviewer = SessionClient(host, admin);
        using var denied = await reviewer.PostAsJsonAsync($"/api/admin/v1/school-applications/{app.Id}/provisioning/retry",
            new SchoolProvisioningRetryCommand(Guid.NewGuid(), app.Version, "اعتبارسنجی پرونده"), Json);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        Assert.Equal(invalidManager ? SchoolApplicationErrorCodes.InitialManagerInvalid : SchoolApplicationErrorCodes.SubmissionIncomplete,
            await ProblemAsync(denied));
        await WithDb(async db => Assert.False(await db.PlatformProvisioningRequests.AnyAsync(r => r.SchoolApplicationId == app.Id)));
    }

    [Theory]
    [InlineData("Draft", HttpStatusCode.NotFound)]
    [InlineData("Submitted", HttpStatusCode.Conflict)]
    [InlineData("Rejected", HttpStatusCode.Conflict)]
    [InlineData("Cancelled", HttpStatusCode.Conflict)]
    public async Task FreeProvisioningRejectsApplicationOutsideApprovedState(string state, HttpStatusCode expected)
    {
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync(); var admin = await AdminAsync();
        using var reviewer = SessionClient(host, admin);
        var app = await SchoolDraftAsync(owner);
        if (state != "Draft") app = await SchoolAction(owner, app, "submit");
        if (state == "Rejected")
        {
            app = await SchoolAction(admin, app, "review", "بررسی");
            app = await SchoolAction(admin, app, "decisions", "رد پرونده", SchoolApplicationStatus.Rejected);
        }
        if (state == "Cancelled") app = await SchoolAction(owner, app, "cancel");
        using var denied = await reviewer.PostAsJsonAsync($"/api/admin/v1/school-applications/{app.Id}/provisioning/retry",
            new SchoolProvisioningRetryCommand(Guid.NewGuid(), app.Version, "بررسی محافظ تأیید"), Json);
        Assert.Equal(expected, denied.StatusCode);
        await WithDb(async db => Assert.False(await db.PlatformProvisioningRequests.AnyAsync(r => r.SchoolApplicationId == app.Id)));
    }

    [Fact]
    public async Task FreeProvisioningRecoversSameOrganizationAfterInvitationFailureAndRejectsCommercialWorker()
    {
        using var host = factory.WithAiUsageMode(AiUsageMode.Unmetered, commercialEnforcementEnabled: false);
        var owner = await ActorAsync(); var admin = await AdminAsync();
        using var reviewer = SessionClient(host, admin);
        var app = await ApprovedSchoolAsync(owner, admin);
        var route = $"/api/admin/v1/school-applications/{app.Id}/provisioning/retry";
        var accepted = await PostAsync<SchoolApplicationResult>(reviewer, route, new SchoolProvisioningRetryCommand(Guid.NewGuid(), app.Version, "شروع آماده‌سازی"));
        var payload = JsonSerializer.Serialize(new { RequestId = accepted.Progress!.ProvisioningRequestId });
        await using (var scope = factory.Services.CreateAsyncScope())
            await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<ISchoolProvisioningWorkHandler>().HandleAsync(payload, default));
        await WithDb(async db => Assert.Null((await db.PlatformProvisioningRequests.SingleAsync(r => r.SchoolApplicationId == app.Id)).OrganizationId));
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var options = new DbContextOptionsBuilder<MakanDbContext>(scope.ServiceProvider.GetRequiredService<DbContextOptions<MakanDbContext>>())
                .AddInterceptors(new FailSchoolInvitationOnce()).Options;
            await using var db = new MakanDbContext(options, factory.Clock, new CommercialOptions { EnforcementEnabled = false });
            var handler = new EfPlatformOperationsStore(db, factory.Clock, new EfOutbox(db), Options.Create(new SchoolProvisioningOptions()));
            await Assert.ThrowsAsync<DbUpdateException>(() => handler.HandleAsync(payload, default));
        }
        var failed = await GetAsync<SchoolApplicationResult>(reviewer, $"/api/admin/v1/school-applications/{app.Id}");
        Assert.Equal("NeedsAttention", failed.Progress!.ProvisioningState);
        Assert.NotNull(failed.Progress.OrganizationId);
        Assert.Null(failed.Progress.ManagerInvitationId);
        var recovery = new SchoolProvisioningRetryCommand(Guid.NewGuid(), failed.Version, "ادامه از مرحلهٔ دعوت");
        var second = await ActorAsync();
        await WithDb(async db =>
        {
            var role = await db.PlatformRoles.SingleAsync(r => r.Key == PlatformRoleKeys.PlatformOwner);
            db.PlatformRoleAssignments.Add(PlatformRoleAssignment.CreateActive(second.UserId, role.Id, admin.UserId, factory.Clock.GetUtcNow().UtcDateTime));
            await db.SaveChangesAsync();
        });
        using var secondAdmin = SessionClient(host, second);
        using var firstResponse = await StartBoth();
        async Task<HttpResponseMessage> StartBoth()
        {
            var responses = await Task.WhenAll(reviewer.PostAsJsonAsync(route, recovery, Json),
                secondAdmin.PostAsJsonAsync(route, recovery with { ClientOperationId = Guid.NewGuid() }, Json));
            try
            {
                Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
                return Assert.Single(responses, r => r.IsSuccessStatusCode);
            }
            finally
            {
                foreach (var response in responses.Where(r => !r.IsSuccessStatusCode)) response.Dispose();
            }
        }
        await using (var scope = host.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ISchoolProvisioningWorkHandler>().HandleAsync(payload, default);
        var ready = await GetAsync<SchoolApplicationResult>(reviewer, $"/api/admin/v1/school-applications/{app.Id}");
        Assert.Equal(failed.Progress.OrganizationId, ready.Progress!.OrganizationId);
        Assert.Equal(failed.Progress.ProvisioningRequestId, ready.Progress.ProvisioningRequestId);
        Assert.Equal("Completed", ready.Progress.ProvisioningState);
        await WithDb(async db => Assert.Single(await db.Invitations.Where(i => i.OrganizationId == ready.Progress.OrganizationId).ToArrayAsync()));
    }
}
