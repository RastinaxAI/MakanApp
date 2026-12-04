using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Messaging;
using MakanApp.Domain.Messaging;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Platform;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    public static IEnumerable<object[]> GlobalMessagingRolePairs() =>
        from sender in new[] { "Ordinary", "Student", "Teacher", "Parent", "Manager" }
        from receiver in new[] { "Ordinary", "Student", "Teacher", "Parent", "Manager" }
        select new object[] { sender, receiver };

    [Theory]
    [MemberData(nameof(GlobalMessagingRolePairs))]
    public async Task GlobalRoleMatrixCreatesOneDirectWithoutSchoolClassSubscriptionContactOrOnlineRequirement(string senderRole, string receiverRole)
    {
        using var sender = factory.CreateClient(); using var receiver = factory.CreateClient();
        var a = await CreateMessagingUserAsync(sender); var b = await CreateMessagingUserAsync(receiver);
        var organizationA = await SelectGlobalRoleFixtureAsync(sender, a.UserId, senderRole);
        var organizationB = await SelectGlobalRoleFixtureAsync(receiver, b.UserId, receiverRole);
        if (organizationA.HasValue && organizationB.HasValue) Assert.NotEqual(organizationA, organizationB);
        using var created = await StartDirectAsync(sender, b.UserId, ConversationScope.Organization);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var direct = (await created.Content.ReadFromJsonAsync<DirectConversationResult>(JsonOptions))!;
        Assert.Equal(ConversationScope.Personal, direct.Scope); Assert.Null(direct.OrganizationId);
        using var reverse = await StartDirectAsync(receiver, a.UserId, ConversationScope.Personal);
        Assert.Equal(HttpStatusCode.OK, reverse.StatusCode);
        var reused = (await reverse.Content.ReadFromJsonAsync<DirectConversationResult>(JsonOptions))!;
        Assert.True(reused.AlreadyExisted); Assert.Equal(direct.ConversationId, reused.ConversationId);
        // گیرنده اصلاً به Hub متصل نشده و هیچ مخاطب یا رابطهٔ آموزشی مشترکی ساخته نمی‌شود.
        var receipt = await SendMessageAndReadAsync(sender, direct.ConversationId, Guid.NewGuid(), "ارتباط سراسری مستقل");
        var messages = (await receiver.GetFromJsonAsync<ConversationMessagePageResult>(
            $"/api/v1/conversations/{direct.ConversationId}/messages", JsonOptions))!;
        Assert.Equal(receipt.MessageId, Assert.Single(messages.Messages).MessageId);
        Assert.Equal(0, await factory.CountUserContactsAsync(a.UserId, b.UserId));
        Assert.Equal(0, await factory.CountActivePersonalCommunicationGrantsAsync(a.UserId, b.UserId));
        Assert.Equal(1, await factory.CountDirectConversationsAsync(a.UserId, b.UserId, ConversationScope.Personal, null));
        await WithGlobalMessagingDbAsync(async db =>
        {
            Assert.False(await db.Subscriptions.AnyAsync(s => s.OwnerId == a.UserId || s.OwnerId == b.UserId || organizationA.HasValue && s.OrganizationId == organizationA || organizationB.HasValue && s.OrganizationId == organizationB));
            return 0;
        });
    }

    [Theory]
    [InlineData(PlatformRoleKeys.PlatformOwner)]
    [InlineData(PlatformRoleKeys.Operations)]
    [InlineData(PlatformRoleKeys.Support)]
    [InlineData(PlatformRoleKeys.Finance)]
    [InlineData(PlatformRoleKeys.Content)]
    [InlineData(PlatformRoleKeys.SecurityAudit)]
    [InlineData(PlatformRoleKeys.AbuseReviewer)]
    public async Task ActualPlatformRoleDoesNotRestrictOwnGlobalMessagingOrGrantOthersHistory(string roleKey)
    {
        using var actor = factory.CreateClient(); using var peer = factory.CreateClient(); using var outsider = factory.CreateClient();
        var a = await CreateMessagingUserAsync(actor); var b = await CreateMessagingUserAsync(peer); var c = await CreateMessagingUserAsync(outsider);
        var assignmentId = await WithGlobalMessagingDbAsync(async db =>
        {
            var roleId = await db.PlatformRoles.Where(role => role.Key == roleKey).Select(role => role.Id).SingleAsync();
            var assignment = PlatformRoleAssignment.CreateActive(a.UserId, roleId, null, factory.Clock.GetUtcNow().UtcDateTime);
            db.PlatformRoleAssignments.Add(assignment);
            await db.SaveChangesAsync(); return assignment.Id;
        });
        try
        {
            var own = await StartDirectAndReadAsync(actor, b.UserId, ConversationScope.Personal);
            await SendMessageAndReadAsync(actor, own.ConversationId, Guid.NewGuid(), "پیام شخصی نقش پلتفرم");
            var others = await StartDirectAndReadAsync(peer, c.UserId, ConversationScope.Personal);
            using var denied = await actor.GetAsync($"/api/v1/conversations/{others.ConversationId}/messages");
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
            Assert.Equal(MessagingErrorCodes.ConversationNotFound, await ReadProblemCodeAsync(denied));
        }
        finally
        {
            await WithGlobalMessagingDbAsync(async db =>
            {
                var assignment = await db.PlatformRoleAssignments.SingleAsync(item => item.Id == assignmentId && item.UserId == a.UserId);
                assignment.End(a.UserId, factory.Clock.GetUtcNow().UtcDateTime);
                await db.SaveChangesAsync(); return 0;
            });
        }
    }

    [Fact]
    public async Task NewGlobalDirectNeverExposesOrReusesLegacyOrganizationHistory()
    {
        using var actor = factory.CreateClient(); using var peer = factory.CreateClient(); using var outsider = factory.CreateClient();
        var a = await CreateMessagingUserAsync(actor); var b = await CreateMessagingUserAsync(peer);
        await CreateMessagingUserAsync(outsider);
        var organization = await factory.CreateOrganizationAsync(NewOrganizationName());
        var manager = await factory.CreateMembershipAsync(a.UserId, organization, OrganizationRole.Manager);
        var teacher = await factory.CreateMembershipAsync(b.UserId, organization, OrganizationRole.Teacher);
        await SelectOrganizationAsync(actor, manager.MembershipId, OrganizationRole.Manager);
        await SelectOrganizationAsync(peer, teacher.MembershipId, OrganizationRole.Teacher);
        var legacy = await factory.CreateLegacyOrganizationDirectFixtureAsync(organization, a.UserId, b.UserId);
        var historical = await SendMessageAndReadAsync(actor, legacy.ConversationId, Guid.NewGuid(), "تاریخچهٔ خصوصی سازمان");
        var direct = await StartDirectAndReadAsync(actor, b.UserId, ConversationScope.Organization);
        Assert.NotEqual(legacy.ConversationId, direct.ConversationId);
        Assert.Equal(ConversationScope.Personal, direct.Scope); Assert.Null(direct.OrganizationId);
        var current = await SendMessageAndReadAsync(actor, direct.ConversationId, Guid.NewGuid(), "پیام سراسری تازه");
        await SelectPersonalAsync(peer);
        var publicHistory = (await peer.GetFromJsonAsync<ConversationMessagePageResult>(
            $"/api/v1/conversations/{direct.ConversationId}/messages", JsonOptions))!;
        Assert.Equal(current.MessageId, Assert.Single(publicHistory.Messages).MessageId);
        Assert.DoesNotContain(publicHistory.Messages, message => message.MessageId == historical.MessageId);
        using var authorizedLegacy = await peer.GetAsync($"/api/v1/conversations/{legacy.ConversationId}/messages");
        using var hiddenGlobal = await outsider.GetAsync($"/api/v1/conversations/{direct.ConversationId}/messages");
        Assert.Equal(HttpStatusCode.OK, authorizedLegacy.StatusCode); Assert.Equal(HttpStatusCode.NotFound, hiddenGlobal.StatusCode);
        await SelectOrganizationAsync(peer, teacher.MembershipId, OrganizationRole.Teacher);
        var oldHistory = (await peer.GetFromJsonAsync<ConversationMessagePageResult>(
            $"/api/v1/conversations/{legacy.ConversationId}/messages", JsonOptions))!;
        Assert.Equal(historical.MessageId, Assert.Single(oldHistory.Messages).MessageId);
        await factory.EndMembershipAsync(teacher.MembershipId);
        using var revokedLegacy = await peer.GetAsync($"/api/v1/conversations/{legacy.ConversationId}/messages");
        Assert.Equal(HttpStatusCode.NotFound, revokedLegacy.StatusCode);
        // حتی با انتخاب سازمانی منقضی، بافت شخصی از نشست حساب معتبر ساخته می‌شود.
        await SendMessageAndReadAsync(peer, direct.ConversationId, Guid.NewGuid(), "حساب شخصی بعد از پایان عضویت");
        Assert.Equal(1, await factory.CountDirectConversationsAsync(a.UserId, b.UserId, ConversationScope.Organization, organization));
        Assert.Equal(1, await factory.CountDirectConversationsAsync(a.UserId, b.UserId, ConversationScope.Personal, null));
    }

    [Fact]
    public async Task ConcurrentDirectRequestsAcrossScopesAndCreatorsConvergeToOneGlobalPair()
    {
        using var first = factory.CreateClient(); using var second = factory.CreateClient();
        var a = await CreateMessagingUserAsync(first); var b = await CreateMessagingUserAsync(second);
        await SelectGlobalRoleFixtureAsync(first, a.UserId, "Student");
        await SelectGlobalRoleFixtureAsync(second, b.UserId, "Parent");
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
            StartDirectAsync(i % 2 == 0 ? first : second, i % 2 == 0 ? b.UserId : a.UserId,
                i % 3 == 0 ? ConversationScope.Personal : ConversationScope.Organization)));
        var ids = new List<Guid>();
        foreach (var response in responses)
        {
            using (response)
            {
                Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Created });
                var direct = (await response.Content.ReadFromJsonAsync<DirectConversationResult>(JsonOptions))!;
                Assert.Equal(ConversationScope.Personal, direct.Scope); Assert.Null(direct.OrganizationId); ids.Add(direct.ConversationId);
            }
        }
        Assert.Single(ids.Distinct());
        Assert.Equal(1, await factory.CountDirectConversationsAsync(a.UserId, b.UserId, ConversationScope.Personal, null));
    }

    private async Task<Guid?> SelectGlobalRoleFixtureAsync(HttpClient client, Guid userId, string roleName)
    {
        if (!Enum.TryParse<OrganizationRole>(roleName, out var role)) return null;
        var organization = await factory.CreateOrganizationAsync(NewOrganizationName());
        var membership = await factory.CreateMembershipAsync(userId, organization, role);
        await SelectOrganizationAsync(client, membership.MembershipId, role);
        return organization;
    }

    private async Task<T> WithGlobalMessagingDbAsync<T>(Func<MakanDbContext, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<MakanDbContext>());
    }
}
