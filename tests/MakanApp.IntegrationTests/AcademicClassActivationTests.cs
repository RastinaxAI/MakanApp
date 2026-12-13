using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Academic;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class AcademicEndpointsTests
{
    [Fact]
    public async Task DraftActivationPreservesClassHistoryAndOfficialSpacesUnderConcurrentRetry()
    {
        using var manager = factory.CreateClient();
        var actor = await CreateManagerAsync(manager);
        var period = await factory.CreateAcademicPeriodAsync(actor.OrganizationId);
        var course = await factory.CreateCourseAsync(actor.OrganizationId);
        const string classes = "/api/v1/academic/classes";
        using var created = await manager.PostAsJsonAsync(classes,
            new CreateClassCommand(period, course, "پیش‌نویس", 5, false, Guid.NewGuid()), JsonOptions);
        var draft = await ReadRequiredAsync<ClassResult>(created);
        Assert.Equal(ClassStatus.Draft, draft.Status);
        var path = $"{classes}/{draft.Id}";
        using var edited = await manager.PatchAsJsonAsync(path, new UpdateClassSettingsCommand("کلاس نهایی", 8, draft.Version, "اصلاح عنوان"), JsonOptions);
        var ready = await ReadRequiredAsync<ClassResult>(edited);
        var people = await factory.CreateOrganizationPersonsAsync(actor.OrganizationId, 1);
        var enrollment = await factory.CreateEnrollmentAsync(actor.OrganizationId, draft.Id, people.Single());
        var before = await SpaceIds();
        Assert.NotEmpty(before);
        using var stale = await Activate(manager, draft.Version);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var anonymous = factory.CreateClient();
        using var noSession = await Activate(anonymous, ready.Version);
        Assert.Equal(HttpStatusCode.Unauthorized, noSession.StatusCode);
        using var other = factory.CreateClient();
        await CreateManagerAsync(other);
        using var outside = await Activate(other, ready.Version);
        Assert.Equal(HttpStatusCode.NotFound, outside.StatusCode);
        using var teacher = factory.CreateClient();
        var user = await CreateAuthenticatedUserAsync(teacher);
        var member = await factory.CreateMembershipAsync(user.User.Id, actor.OrganizationId, OrganizationRole.Teacher);
        UseBearerToken(teacher, user.AccessToken);
        using var selected = await SelectWorkspaceAsync(teacher, member.MembershipId, OrganizationRole.Teacher);
        selected.EnsureSuccessStatusCode();
        using var denied = await Activate(teacher, ready.Version);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var results = await Task.WhenAll(Activate(manager, ready.Version), Activate(manager, ready.Version));
        try
        {
            Assert.Single(results, x => x.StatusCode == HttpStatusCode.OK);
            Assert.Single(results, x => x.StatusCode == HttpStatusCode.PreconditionFailed);
        }
        finally { foreach (var response in results) response.Dispose(); }
        var active = Assert.Single((await manager.GetFromJsonAsync<ClassResult[]>($"{classes}?classId={draft.Id}", JsonOptions))!);
        Assert.NotNull(active);
        Assert.Equal((draft.Id, actor.OrganizationId, ClassStatus.Active, ready.Title, ready.Capacity),
            (active.Id, active.OrganizationId, active.Status, active.Title, active.Capacity));
        using var repeated = await Activate(manager, active.Version);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal(EnrollmentStatus.Active, await factory.GetEnrollmentStatusAsync(enrollment));
        Assert.Equal(before, await SpaceIds());
        var visible = await manager.GetFromJsonAsync<ClassResult[]>(classes, JsonOptions);
        Assert.Single(visible!, c => c.Id == draft.Id);

        Task<HttpResponseMessage> Activate(HttpClient client, string version) =>
            client.PostAsJsonAsync(path + "/activate", new ActivateClassCommand(version), JsonOptions);
        async Task<Guid[]> SpaceIds()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<MakanDbContext>().OfficialSpaceProvisions
                .Where(x => x.ClassId == draft.Id).OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync();
        }
    }

    [Fact]
    public async Task ClassPagingIsStableScopedAndKeepsLegacyArray()
    {
        using var client = factory.CreateClient();
        var manager = await CreateManagerAsync(client);
        await factory.CreateAcademicClassAsync(manager.OrganizationId);
        await factory.CreateAcademicClassAsync(manager.OrganizationId);
        var other = await factory.CreateOrganizationAsync(NewOrganizationName());
        var foreign = await factory.CreateAcademicClassAsync(other);
        const string path = "/api/v1/academic/classes";
        var legacy = await client.GetFromJsonAsync<ClassResult[]>(path, JsonOptions);
        Assert.Equal(2, legacy!.Length);
        var metrics = factory.Services.GetRequiredService<MessagingPerformanceMetrics>();
        var single = await MeasureClassQuery(1);
        var multiple = await MeasureClassQuery(2);
        Assert.True(single > 0);
        Assert.Equal(single, multiple);

        async Task<int> MeasureClassQuery(int size)
        {
            using var sample = metrics.Begin("academic.classes.page", size);
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{path}?page=1&pageSize={size}");
            request.Headers.Add(MessagingPerformanceMetrics.HeaderName, sample.Id.ToString());
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return sample.QueryCount;
        }

        for (var index = 0; index < legacy.Length; index++)
        {
            var page = await client.GetFromJsonAsync<ClassResult[]>($"{path}?page={index + 1}&pageSize=1", JsonOptions);
            Assert.Equal(legacy[index].Id, Assert.Single(page!).Id);
        }
        Assert.Empty((await client.GetFromJsonAsync<ClassResult[]>(path + "?page=3&pageSize=1", JsonOptions))!);
        foreach (var invalid in new[] { "?page=0", "?pageSize=101", "?pageSize=0" })
        {
            using var response = await client.GetAsync(path + invalid);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.Empty((await client.GetFromJsonAsync<ClassResult[]>($"{path}?classId={foreign.ClassId}", JsonOptions))!);
    }
}
