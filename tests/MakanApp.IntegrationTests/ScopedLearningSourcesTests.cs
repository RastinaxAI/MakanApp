using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Ai;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    private async Task<(Guid Session, Guid Member)> SelectScopedClass(HttpClient client, Guid user, Guid org,
        OrganizationRole role, Guid cls, Guid? child = null) =>
        await SelectScopedContext(client, user, org, role, cls, child);

    private async Task<(Guid Session, Guid Member)> SelectScopedContext(HttpClient client, Guid user, Guid org,
        OrganizationRole role, Guid? cls, Guid? child = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var member = await db.Memberships.Where(m => m.UserId == user && m.OrganizationId == org).Select(m => m.Id).SingleAsync();
        var session = await db.UserSessions.Where(s => s.UserId == user && s.RevokedAtUtc == null).Select(s => s.Id).SingleAsync();
        var old = await db.AssistantContextSelections.AsNoTracking().SingleOrDefaultAsync(s => s.SessionId == session);
        using var selected = await client.PutAsJsonAsync("/api/v1/ai/assistant-context",
            new SelectAssistantContextCommand(cls.HasValue ? AssistantDataContextKind.OrganizationClass : AssistantDataContextKind.Organization, Guid.NewGuid(), member, role,
                child, cls, old is null ? null : Convert.ToBase64String(old.RowVersion)), JsonOptions);
        selected.EnsureSuccessStatusCode();
        return (session, member);
    }

    private async Task<EducationalSourceResult> PublishScopedClass(OfficialScenario s)
    {
        await SourceContract(SubscriptionOwner.Organization(s.OrganizationId), 10);
        var file = await SourceUpload(s.Manager, false);
        var created = await SourceCreate(s.Manager, SourceCommand(EducationalSourceScope.Class, file.Id, s.ClassId));
        return await SourcePublish(s.Manager, created);
    }

    [Theory]
    [InlineData("account")]
    [InlineData("session")]
    [InlineData("membership")]
    [InlineData("teacher-assignment")]
    [InlineData("role")]
    [InlineData("archive")]
    public async Task ScopedSnapshotRequiresCurrentAuthorityForEveryRead(string revoke)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var published = await PublishScopedClass(s);
        var (session, member) = await SelectScopedClass(s.Teacher, s.TeacherId, s.OrganizationId, OrganizationRole.Teacher, s.ClassId);
        await using var scope = factory.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<ScopedLearningSourceService>();
        var received = await reader.PrepareAsync(s.TeacherId, session, ScopedLearningSourceKind.ClassShared,
            [new(published.SourceId, published.Revision)], default);
        var file = Assert.Single(Assert.Single(received.Read.Publications).Versions);
        Assert.Equal(s.ManagerId, file.UploadedByUserId);
        Assert.Equal(OrganizationRole.Manager, file.UploadedByRole);
        Assert.Equal(member, received.Read.Principal.MembershipId);
        var authority = ScopedWireContract.Map(received);
        Assert.Equal("teacher_assignment", Assert.Single(authority.Relations));
        Assert.Equal(member, authority.Principal.TeacherId);
        var sourceBinding = Assert.Single(authority.Adapter!.Bindings);
        Assert.Equal(published.SourceId, sourceBinding.SourceId);
        Assert.Equal($"{published.SourceId:D}:{published.Revision}", sourceBinding.PublicationId);
        Assert.Equal(sourceBinding.PublicationId, sourceBinding.SourceVersionIds[^1]);
        Assert.Equal(s.ManagerId, Assert.Single(authority.Publications).CreatedByUserId);
        Assert.Equal("Manager", Assert.Single(authority.Publications[0].Versions).UploadedByRole);
        Assert.Equal(new WirePublicationGrant(published.SourceId, published.Revision), Assert.Single(authority.AllowedPublications));
        await reader.RevalidateAsync(s.TeacherId, session, received, default);
        await using (var change = factory.Services.CreateAsyncScope())
        {
            var db = change.ServiceProvider.GetRequiredService<MakanDbContext>();
            var now = factory.Clock.GetUtcNow().UtcDateTime;
            switch (revoke)
            {
                case "account": (await db.Users.SingleAsync(u => u.Id == s.TeacherId)).Suspend(now); break;
                case "session": (await db.UserSessions.SingleAsync(v => v.Id == session)).Revoke(now); break;
                case "membership": (await db.Memberships.SingleAsync(m => m.Id == member)).End(now); break;
                case "teacher-assignment": (await db.TeacherAssignments.SingleAsync(t => t.Id == s.TeacherAssignmentId)).End(now); break;
                case "role": (await db.RoleAssignments.SingleAsync(r => r.MembershipId == member)).End(now); break;
                case "archive": (await db.EducationalSources.SingleAsync(v => v.Id == published.SourceId)).Archive(now); break;
                default: throw new ArgumentOutOfRangeException(nameof(revoke));
            }
            await db.SaveChangesAsync();
        }
        var error = await Record.ExceptionAsync(() => reader.RevalidateAsync(s.TeacherId, session, received, default));
        Assert.NotNull(error);
        Assert.True(error is AiServiceException or MakanApp.Application.Organization.OrganizationException or MakanApp.Application.Identity.IdentityException,
            error.GetType().Name);
    }

    [Fact]
    public async Task ScopedSnapshotNeverIncludesOtherClassOrOtherOrganization()
    {
        using var a = await CreateOfficialScenarioAsync(false);
        using var b = await CreateOfficialScenarioAsync(false);
        var classA = await PublishScopedClass(a);
        var foreign = await PublishScopedClass(b);
        var other = await factory.CreateAcademicClassAsync(a.OrganizationId);
        var personalFile = await SourceUpload(a.Manager, false);
        var sameOrg = await SourcePublish(a.Manager, await SourceCreate(a.Manager, SourceCommand(EducationalSourceScope.Class, personalFile.Id, other.ClassId)));
        var (session, _) = await SelectScopedClass(a.Manager, a.ManagerId, a.OrganizationId, OrganizationRole.Manager, a.ClassId);
        await using var scope = factory.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<ScopedLearningSourceService>();
        foreach (var hidden in new[] { foreign, sameOrg })
        {
            var e = await Assert.ThrowsAsync<AiServiceException>(() => reader.PrepareAsync(a.ManagerId, session, ScopedLearningSourceKind.ClassShared,
                [new(classA.SourceId, classA.Revision), new(hidden.SourceId, hidden.Revision)], default));
            Assert.Equal(AiSourceErrorCodes.NotAllowed, e.Code);
        }
    }
}
