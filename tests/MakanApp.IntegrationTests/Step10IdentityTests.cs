using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Identity;
using MakanApp.Application.Platform;
using MakanApp.Domain.Platform;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Messaging;
using MakanApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    private const string TermsAdmin = "/api/admin/v1/terms";
    private const string CurrentTerms = "/api/v1/terms/current";
    private const string AcceptTerms = "/api/v1/terms/acceptances";
    private const string SessionsPath = "/api/v1/auth/sessions";

    [Fact]
    public async Task Step10TermsPublishedOnlyVersionChangePreservesReceiptAndFreeMessaging()
    {
        await factory.ResetPlatformIamAsync();
        using var owner = factory.CreateClient();
        using var client = factory.CreateClient();
        using var anonymous = factory.CreateClient();
        var admin = await CreateMessagingUserAsync(owner);
        var account = await CreateMessagingUserAsync(client);
        await factory.BootstrapPlatformOwnerAsync(admin.UserId);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.False(await db.Set<TermsAcceptance>().AnyAsync(x => x.UserId == account.UserId));
        Assert.False((await client.GetFromJsonAsync<TermsStatus>(CurrentTerms))!.Accepted);
        using var direct = await StartDirectAsync(client, admin.UserId, ConversationScope.Personal);
        direct.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(CurrentTerms)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(AcceptTerms, new AcceptTermsCommand(Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(TermsAdmin)).StatusCode);

        var now = factory.Clock.GetUtcNow();
        var draft = new CreateTermsCommand("t1", "p1", "synthetic-terms-1", "synthetic-privacy-1", now.AddMinutes(-1));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(TermsAdmin, draft)).StatusCode);
        async Task<Guid> Create(CreateTermsCommand input)
        {
            using var response = await owner.PostAsJsonAsync(TermsAdmin, input);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<TermsDocument>())!.Id;
        }
        var id = await Create(draft);
        using var support = factory.CreateClient();
        var staff = await CreateMessagingUserAsync(support);
        (await owner.PostAsJsonAsync("/api/admin/v1/role-assignments",
            new GrantPlatformRoleCommand(staff.UserId, PlatformRoleKeys.Support, "آزمون محدودیت دسترسی حقوقی"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await support.GetAsync(TermsAdmin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await support.PostAsJsonAsync(TermsAdmin, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await support.PostAsync($"{TermsAdmin}/{id}/publish", null)).StatusCode);
        Assert.Equal(id, Assert.Single((await owner.GetFromJsonAsync<TermsDocument[]>(TermsAdmin))!).Id);
        var accept = new AcceptTermsCommand(id);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(AcceptTerms, accept)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(AcceptTerms, new AcceptTermsCommand(Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"{TermsAdmin}/{id}/publish", null)).StatusCode);
        (await owner.PostAsync($"{TermsAdmin}/{id}/publish", null)).EnsureSuccessStatusCode();
        (await owner.PostAsync($"{TermsAdmin}/{id}/publish", null)).EnsureSuccessStatusCode();
        Assert.False((await client.GetFromJsonAsync<TermsStatus>(CurrentTerms))!.Accepted);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(AcceptTerms,
            new { releaseId = id, userId = admin.UserId })).StatusCode);
        var requests = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => client.PostAsJsonAsync(AcceptTerms, accept)));
        foreach (var response in requests) response.EnsureSuccessStatusCode();
        var first = await client.GetFromJsonAsync<TermsStatus>(CurrentTerms);
        Assert.True(first!.Accepted);
        Assert.Equal(DateTimeKind.Utc, first.AcceptedAtUtc!.Value.Kind);
        Assert.Equal(id, first.Current!.Id);
        Assert.Single(await db.Set<TermsAcceptance>().Where(x => x.ReleaseId == id).ToListAsync());
        Assert.False((await owner.GetFromJsonAsync<TermsStatus>(CurrentTerms))!.Accepted);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(TermsAdmin, draft with
            { TermsVersion = "t2", PrivacyText = "changed" })).StatusCode);
        var next = await Create(draft with { PrivacyVersion = "p2", PrivacyText = "synthetic-privacy-2",
            EffectiveAtUtc = now.AddHours(1) });
        (await owner.PostAsync($"{TermsAdmin}/{next}/publish", null)).EnsureSuccessStatusCode();
        Assert.Equal(first, await client.GetFromJsonAsync<TermsStatus>(CurrentTerms));
        try
        {
            factory.Clock.SetUtcNow(now.UtcDateTime.AddHours(1));
            var changed = await client.GetFromJsonAsync<TermsStatus>(CurrentTerms);
            Assert.Equal(next, changed!.Current!.Id);
            Assert.False(changed.Accepted);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(AcceptTerms, accept)).StatusCode);
            (await client.PostAsJsonAsync(AcceptTerms, new AcceptTermsCommand(next))).EnsureSuccessStatusCode();
            var history = await db.Set<TermsAcceptance>().Where(x => x.UserId == account.UserId).ToArrayAsync();
            Assert.Equal(2, history.Length);
            Assert.Equal(first.AcceptedAtUtc, history.Single(x => x.ReleaseId == id).AcceptedAtUtc);
            Assert.Equal(2, await db.AdminAuditLogs.CountAsync(x => x.ActorUserId == admin.UserId && x.Action == "terms.publish"));
        }
        finally { factory.Clock.UseSystemTime(); }
    }

    private async Task<VerifyOtpResult> Step10Login(HttpClient client, string phone)
    {
        using var start = await client.PostAsJsonAsync("/api/v1/auth/otp/challenges", new RequestOtpCommand(phone));
        start.EnsureSuccessStatusCode();
        var challenge = await start.Content.ReadFromJsonAsync<RequestOtpResult>();
        using var end = await client.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new VerifyOtpCommand(challenge!.ChallengeId, phone, factory.GetLatestOtpCode(phone)));
        end.EnsureSuccessStatusCode();
        var login = (await end.Content.ReadFromJsonAsync<VerifyOtpResult>())!;
        UseBearerToken(client, login.AccessToken);
        return login;
    }

    [Fact]
    public async Task Step10ActivityConcurrentFirstSeenIntervalAndLegacyNullDoNotRotateSessions()
    {
        using var client = factory.CreateClient();
        using var other = factory.CreateClient();
        using var anonymous = factory.CreateClient();
        var now = DateTime.UtcNow;
        factory.Clock.SetUtcNow(now);
        try
        {
            var account = await Step10Login(client, "+989120088811");
            await Step10Login(other, "+989120088811");
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            var before = await db.UserSessions.AsNoTracking().Where(s => s.UserId == account.User.Id).ToArrayAsync();
            Assert.Equal(2, before.Length);
            (await client.GetAsync("/health/live")).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(SessionsPath)).StatusCode);
            UseBearerToken(anonymous, Guid.NewGuid().ToString("N"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(SessionsPath)).StatusCode);
            var ids = before.Select(s => s.Id).ToArray();
            Assert.False(await db.Set<SessionActivity>().AnyAsync(x => ids.Contains(x.SessionId)));
            var first = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.GetFromJsonAsync<UserSessionResult[]>(SessionsPath)));
            var current = first[0]!.Single(x => x.IsCurrent);
            Assert.Equal(now, current.LastActivityAtUtc);
            Assert.All(first, page => Assert.Null(page!.Single(x => !x.IsCurrent).LastActivityAtUtc));
            factory.Clock.SetUtcNow(now.AddMinutes(5).AddTicks(-1));
            Assert.Equal(current, (await client.GetFromJsonAsync<UserSessionResult[]>(SessionsPath))!.Single(x => x.IsCurrent));
            factory.Clock.SetUtcNow(now.AddMinutes(5));
            var next = (await client.GetFromJsonAsync<UserSessionResult[]>(SessionsPath))!.Single(x => x.IsCurrent);
            Assert.Equal(current with { LastActivityAtUtc = now.AddMinutes(5) }, next);
            factory.Clock.SetUtcNow(now.AddMinutes(2));
            Assert.Equal(next, (await client.GetFromJsonAsync<UserSessionResult[]>(SessionsPath))!.Single(x => x.IsCurrent));
            var after = await db.UserSessions.AsNoTracking().SingleAsync(s => s.Id == current.Id);
            Assert.Equal(before.Single(x => x.Id == current.Id).RowVersion, after.RowVersion);
            var second = ids.Single(id => id != current.Id);
            (await client.DeleteAsync($"{SessionsPath}/{second}")).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync(SessionsPath)).StatusCode);
            factory.Clock.SetUtcNow(current.ExpiresAtUtc.AddSeconds(1));
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(SessionsPath)).StatusCode);
            Assert.False(await db.Set<SessionActivity>().AnyAsync(x => x.SessionId == second));
            Assert.Equal(now.AddMinutes(5), (await db.Set<SessionActivity>().AsNoTracking().SingleAsync(x => x.SessionId == current.Id)).LastActivityAtUtc);
        }
        finally { factory.Clock.UseSystemTime(); }
    }

    [Fact]
    public async Task Step10ActivityFailureDoesNotInvalidateAuthenticatedRequest()
    {
        using var setup = factory.CreateClient();
        var login = await Step10Login(setup, "+989120088812");
        using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IIdentitySecurity>();
            services.AddSingleton(factory.Services.GetRequiredService<IIdentitySecurity>());
            services.RemoveAll<ISessionActivityRecorder>();
            services.AddScoped<ISessionActivityRecorder, FailedActivity>();
        }));
        using var client = host.CreateClient();
        UseBearerToken(client, login.AccessToken);
        var sessions = await client.GetFromJsonAsync<UserSessionResult[]>(SessionsPath);
        Assert.Null(Assert.Single(sessions!).LastActivityAtUtc);
    }

    private sealed class FailedActivity : ISessionActivityRecorder
    {
        public Task RecordAsync(SessionIdentity session, CancellationToken ct) => throw new InvalidOperationException();
    }
}
