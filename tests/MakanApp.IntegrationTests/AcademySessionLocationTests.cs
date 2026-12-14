using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Academic;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class SessionAttendanceEndpointsTests
{
    [Fact]
    public async Task AcademyLocationIsOptionalVersionedAndFollowsGuardianAndOrganizationAccess()
    {
        using var manager = factory.CreateClient();
        var actor = await CreateManagerAsync(manager);
        var data = await factory.CreateAcademicClassAsync(actor.OrganizationId);
        var learnerId = (await factory.CreateOrganizationPersonsAsync(actor.OrganizationId, 1)).Single();
        await factory.CreateEnrollmentAsync(actor.OrganizationId, data.ClassId, learnerId);
        var start = factory.Clock.GetUtcNow().UtcDateTime.AddHours(3);
        var end = start.AddHours(1);
        var commands = $"/api/v1/academic/classes/{data.ClassId}/sessions";
        const string url = "https://example.invalid/lesson";
        using var created = await manager.PostAsJsonAsync(commands,
            new CreateSessionCommand("جلسهٔ ترکیبی", start, end, "UTC", url) { PhysicalLocation = "  اتاق ۱۲  " }, JsonOptions);
        created.EnsureSuccessStatusCode();
        var hybrid = (await created.Content.ReadFromJsonAsync<SessionResult>(JsonOptions))!;
        Assert.Equal("اتاق ۱۲", hybrid.PhysicalLocation);
        Assert.Equal(url, hybrid.MeetingUrl);
        using var online = await manager.PostAsJsonAsync(commands,
            new CreateSessionCommand("آنلاین", end.AddHours(1), end.AddHours(2), "UTC", url), JsonOptions);
        online.EnsureSuccessStatusCode();
        Assert.Null((await online.Content.ReadFromJsonAsync<SessionResult>(JsonOptions))!.PhysicalLocation);
        var route = $"/api/v1/academic/sessions/{hybrid.Id}";
        using var outsider = factory.CreateClient();
        await CreateManagerAsync(outsider);
        using var hidden = await outsider.GetAsync(route);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        using var parent = factory.CreateClient();
        var account = await CreateAuthenticatedUserAsync(parent);
        var membership = await factory.CreateMembershipAsync(account.User.Id, actor.OrganizationId, OrganizationRole.Parent);
        var relation = await factory.CreateGuardianRelationAsync(account.User.Id, actor.OrganizationId, learnerId);
        await SelectWorkspaceAsync(parent, account.AccessToken, membership.MembershipId, OrganizationRole.Parent);
        await SelectChildAsync(parent, learnerId);
        Assert.Equal(hybrid.PhysicalLocation, (await parent.GetFromJsonAsync<SessionResult>(route, JsonOptions))!.PhysicalLocation);
        Assert.Contains(await GetScheduleAsync(parent, start.AddMinutes(-1), end.AddHours(4)), s => s.Id == hybrid.Id && s.PhysicalLocation == "اتاق ۱۲");

        var originalRevision = await Revision();
        var change = new UpdateSessionCommand(hybrid.Title, hybrid.StartUtc, hybrid.EndUtc, hybrid.TimeZoneId, hybrid.MeetingUrl, hybrid.RowVersion)
            { PhysicalLocation = "اتاق ۱۴" };
        using var invalid = await manager.PatchAsJsonAsync(route, change with { PhysicalLocation = new string('x', 501) }, JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var updated = await manager.PatchAsJsonAsync(route, change, JsonOptions);
        updated.EnsureSuccessStatusCode();
        var result = (await updated.Content.ReadFromJsonAsync<SessionResult>(JsonOptions))!;
        Assert.Equal("اتاق ۱۴", result.PhysicalLocation);
        Assert.Equal(originalRevision + 1, await Revision());
        Assert.NotEqual(hybrid.RowVersion, result.RowVersion);
        using var stale = await manager.PatchAsJsonAsync(route, change, JsonOptions);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var oldClient = await manager.PatchAsJsonAsync(route, new UpdateSessionCommand("عنوان تازه", start, end, "UTC",
            url, result.RowVersion), JsonOptions);
        oldClient.EnsureSuccessStatusCode();
        var kept = (await oldClient.Content.ReadFromJsonAsync<SessionResult>(JsonOptions))!;
        Assert.Equal("اتاق ۱۴", kept.PhysicalLocation);
        using var clear = await manager.PatchAsJsonAsync(route, new
        {
            kept.Title, StartUtc = start, EndUtc = end, kept.TimeZoneId, kept.MeetingUrl, ExpectedRowVersion = kept.RowVersion,
            PhysicalLocation = (string?)null
        }, JsonOptions);
        clear.EnsureSuccessStatusCode();
        Assert.Null((await clear.Content.ReadFromJsonAsync<SessionResult>(JsonOptions))!.PhysicalLocation);
        await factory.RevokeGuardianRelationAsync(relation);
        using var revoked = await parent.GetAsync(route);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);

        async Task<int> Revision()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<MakanDbContext>().AcademicSessions
                .Where(s => s.Id == hybrid.Id).Select(s => s.ActivityRevision).SingleAsync();
        }
    }
}
