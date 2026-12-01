using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Identity;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Messaging;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task DiscoveryNormalizationFindsPersianProfileNameEvenWhenDisplayNameIsDifferentAndCreatesDirect()
    {
        using var caller = factory.CreateClient(); using var target = factory.CreateClient();
        var a = await CreateMessagingUserAsync(caller); var b = await CreateMessagingUserAsync(target);
        using (var profile = await target.PatchAsJsonAsync("/api/v1/me/profile", new CompleteProfileCommand(
            "علي", "كاظمي", "نام نمایشی متفاوت", b.Username), JsonOptions)) profile.EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>(); var oldUsernameQuery = "@" + b.Username.ToUpperInvariant();
            Assert.False(await (from account in db.Users join person in db.Persons on account.PersonId equals person.Id
                where account.Id == b.UserId && (account.NormalizedUsername!.Contains(oldUsernameQuery) ||
                    (person.DisplayName ?? person.FirstName + " " + person.LastName).Contains("علی کاظمی")) select account.Id).AnyAsync());
        }
        foreach (var query in new[] { "علی کاظمی", "علي كاظمي", "کاظمی", "كاظمي", "  علی   کاظمی  ", "@" + b.Username, b.Username.ToUpperInvariant(), b.Username[2..] })
        {
            var page = await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={Uri.EscapeDataString(query)}", JsonOptions);
            var person = Assert.Single(page!.Items, x => x.UserId == b.UserId); Assert.Null(person.PhoneNumber);
            Assert.DoesNotContain(page.Items, x => x.UserId == a.UserId);
        }
        using var resolved = await caller.PostAsJsonAsync("/api/v1/people/resolve", new ResolvePersonCommand(" @" + b.Username + " ", null), JsonOptions);
        resolved.EnsureSuccessStatusCode(); Assert.Equal(b.UserId, (await resolved.Content.ReadFromJsonAsync<PeopleResolveResult>(JsonOptions))!.Profile!.UserId);
        var direct = await StartDirectAndReadAsync(caller, b.UserId, ConversationScope.Personal);
        await SendMessageAndReadAsync(caller, direct.ConversationId, Guid.NewGuid(), "پس از کشف مخاطب");
        using var messages = await target.GetAsync($"/api/v1/conversations/{direct.ConversationId}/messages"); messages.EnsureSuccessStatusCode();
    }
    [Fact]
    public async Task DiscoveryZeroWidthSpaceWorkspaceAndBlockKeepIndependentPolicies()
    {
        using var caller = factory.CreateClient(); using var target = factory.CreateClient();
        var a = await CreateMessagingUserAsync(caller); var b = await CreateMessagingUserAsync(target);
        using (var profile = await target.PatchAsJsonAsync("/api/v1/me/profile", new CompleteProfileCommand("علی‌رضا", "کاویانی", "علی‌رضا کاویانی", b.Username), JsonOptions)) profile.EnsureSuccessStatusCode();
        var org = await factory.CreateOrganizationAsync(NewOrganizationName());
        var member = await factory.CreateMembershipAsync(a.UserId, org, OrganizationRole.Manager);
        await factory.SetCommunicationAgeCategoryAsync(b.UserId, MakanApp.Domain.Identity.CommunicationAgeCategory.Unknown);
        foreach (var organization in new[] { false, true, false })
        {
            if (organization) await SelectOrganizationAsync(caller, member.MembershipId, OrganizationRole.Manager); else await SelectPersonalAsync(caller);
            foreach (var query in new[] { "علی رضا", "علی‌رضا" })
            { var page = await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={Uri.EscapeDataString(query)}", JsonOptions); Assert.Contains(page!.Items, x => x.UserId == b.UserId); }
        }
        using var block = await target.PostAsync($"/api/v1/messaging/blocks/{a.UserId}", null); block.EnsureSuccessStatusCode();
        var hidden = await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={Uri.EscapeDataString(b.Username)}", JsonOptions); Assert.Empty(hidden!.Items);
        using var direct = await StartDirectAsync(caller, b.UserId, ConversationScope.Personal); Assert.Equal(HttpStatusCode.NotFound, direct.StatusCode);
    }
    [Fact]
    public async Task DiscoveryUnlinkedPersonIsNotAnAccountAndLinkedPersonUsesUserId()
    {
        using var caller = factory.CreateClient(); using var target = factory.CreateClient();
        await CreateMessagingUserAsync(caller); var user = await CreateMessagingUserAsync(target);
        var org = await factory.CreateOrganizationAsync(NewOrganizationName());
        var linked = await factory.CreateOrganizationPersonAsync(org, await factory.GetUserPersonIdAsync(user.UserId));
        var person = await factory.CreatePersonWithoutUserAsync(); var unlinked = await factory.CreateOrganizationPersonAsync(org, person);
        var name = "unlinked." + Guid.NewGuid().ToString("N")[..10];
        await using (var scope = factory.Services.CreateAsyncScope()) {
            var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
            (await db.Persons.SingleAsync(x => x.Id == person)).Update(name, "fixture", name, DateTime.UtcNow); await db.SaveChangesAsync(); }
        var found = (await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={user.Username}", JsonOptions))!;
        Assert.Equal(user.UserId, Assert.Single(found.Items).UserId); Assert.NotEqual(linked, user.UserId);
        Assert.Empty((await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={name}", JsonOptions))!.Items);
        using var unavailable = await caller.GetAsync($"/api/v1/people/{unlinked}"); Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
        await using var verify = factory.Services.CreateAsyncScope();
        Assert.False(await verify.ServiceProvider.GetRequiredService<MakanDbContext>().Users.AnyAsync(x => x.PersonId == person));
    }
    [Fact]
    public async Task DiscoveryPagingExcludesSuspendedAndIncompleteProfilesBeforeStableOrdering()
    {
        using var caller = factory.CreateClient(); await CreateMessagingUserAsync(caller);
        var prefix = "page." + Guid.NewGuid().ToString("N")[..10];
        var expected = new List<Guid>();
        for (var index = 0; index < 5; index++)
        {
            using var target = factory.CreateClient(); var user = await CreateMessagingUserAsync(target);
            using var profile = await target.PatchAsJsonAsync("/api/v1/me/profile", new CompleteProfileCommand(
                "مصنوعی", "صفحه بندی", "fixture paging", prefix + "." + index), JsonOptions);
            profile.EnsureSuccessStatusCode();
            if (index == 0) await factory.SuspendUserAsync(user.UserId);
            else if (index == 1)
            {
                await using var scope = factory.Services.CreateAsyncScope();
                // فقط fixture ایزولهٔ پروفایل ناتمام؛ هیچ حساب عادی یا دادهٔ مقصد تغییر نمی‌کند.
                await scope.ServiceProvider.GetRequiredService<MakanDbContext>().Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE [identity].[Users] SET [ProfileCompletedAtUtc]=NULL WHERE [Id]={user.UserId}");
            }
            else expected.Add(user.UserId);
        }
        var first = (await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={prefix}&page=1&pageSize=2", JsonOptions))!;
        var second = (await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={prefix}&page=2&pageSize=2", JsonOptions))!;
        var repeated = (await caller.GetFromJsonAsync<PeopleSearchPageResult>($"/api/v1/people/search?q={prefix}&page=1&pageSize=2", JsonOptions))!;
        Assert.Equal(expected.Take(2), first.Items.Select(x => x.UserId)); Assert.True(first.HasMore);
        Assert.Equal(expected.Skip(2), second.Items.Select(x => x.UserId)); Assert.False(second.HasMore);
        Assert.Equal(first.Items.Select(x => x.UserId), repeated.Items.Select(x => x.UserId));
        Assert.Equal(3, first.Items.Concat(second.Items).Select(x => x.UserId).Distinct().Count());
        Assert.All(first.Items.Concat(second.Items), x => Assert.Null(x.PhoneNumber));
    }

}
