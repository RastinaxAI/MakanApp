using System.Net;
using System.Net.Http.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Commerce;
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
    [Theory]
    [InlineData(OrganizationRole.Teacher, PrivateLearningKind.TeacherPrivate, ScopedLearningSourceKind.TeacherPrivate)]
    [InlineData(OrganizationRole.Student, PrivateLearningKind.StudentPersonal, ScopedLearningSourceKind.StudentPersonal)]
    public async Task ScopedSnapshotPrivateSourceRequiresExplicitKindAndMatchingOwner(OrganizationRole role, PrivateLearningKind kind, ScopedLearningSourceKind scoped)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var teacher = role == OrganizationRole.Teacher;
        var client = teacher ? s.Teacher : s.Student;
        var user = teacher ? s.TeacherId : s.StudentId;
        await SourceContract(SubscriptionOwner.Individual(user), 10);
        var file = await SourceUpload(client, true);
        var command = SourceCommand(EducationalSourceScope.Personal, file.Id) with { PrivateKind = kind };
        var created = await SourceCreate(client, command);
        var published = await SourcePublish(client, created);
        var (session, member) = await SelectScopedClass(client, user, s.OrganizationId, role, s.ClassId);
        using var replay = await client.PostAsJsonAsync("/api/v1/sources", command, JsonOptions);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using var wrong = await client.PostAsJsonAsync("/api/v1/sources", command with
            { PrivateKind = teacher ? PrivateLearningKind.StudentPersonal : PrivateLearningKind.TeacherPrivate }, JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        var legacy = await SourcePublish(client, await SourceCreate(client, SourceCommand(EducationalSourceScope.Personal, (await SourceUpload(client, true)).Id)));
        await using var scope = factory.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<ScopedLearningSourceService>();
        var snapshot = await reader.PrepareAsync(user, session, scoped, [new(published.SourceId, 1)], default);
        Assert.Equal(member, snapshot.Read.Principal.MembershipId);
        Assert.Equal(file.Id, Assert.Single(Assert.Single(snapshot.Read.Publications).Versions).FileId);
        Assert.Equal(kind, published.PrivateKind);
        var authority = ScopedWireContract.Map(snapshot);
        Assert.Equal("private_ownership", Assert.Single(authority.Relations));
        Assert.Equal(user, Assert.Single(authority.Publications).OwnerUserId);
        var binding = Assert.Single(authority.Adapter!.Bindings);
        Assert.Equal(user, binding.PrivateOwnerUserId);
        Assert.Equal(member, binding.PrivateMembershipId);
        Assert.Equal(s.OrganizationId, binding.PrivateOrganizationId);
        Assert.Equal(snapshot.Read.Principal.StudentId, binding.PrivateLearnerId);
        Assert.Equal(snapshot.Read.Principal.StudentId, authority.Principal.OrganizationPersonId);
        await Assert.ThrowsAsync<AiServiceException>(() => reader.PrepareAsync(user, session, scoped, [new(legacy.SourceId, 1)], default));
        var (managerSession, _) = await SelectScopedClass(s.Manager, s.ManagerId, s.OrganizationId, OrganizationRole.Manager, s.ClassId);
        await Assert.ThrowsAsync<AiServiceException>(() => reader.PrepareAsync(s.ManagerId, managerSession, scoped, [new(published.SourceId, 1)], default));
        using var hidden = await s.Manager.GetAsync($"/api/v1/sources/{published.SourceId}/content");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var knowledge = scope.ServiceProvider.GetRequiredService<KnowledgeAuthorizationService>();
        var denied = await Assert.ThrowsAsync<EducationalSourceException>(() =>
            knowledge.ResolveForChatAsync(user, session, [new(published.SourceId, 1)], null, default));
        Assert.Equal(SourceErrorCodes.NotFound, denied.Code);
    }

    [Theory]
    [InlineData("guardian")]
    [InlineData("enrollment")]
    public async Task ScopedSnapshotParentUsesOnlySelectedChildAndCurrentClass(string revoke)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var first = await PublishScopedClass(s);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var firstChild = await db.Enrollments.Where(e => e.Id == s.EnrollmentId).Select(e => e.LearnerOrganizationPersonId).SingleAsync();
        var secondClass = await factory.CreateAcademicClassAsync(s.OrganizationId);
        var sibling = await factory.CreateOrganizationPersonAsync(s.OrganizationId, await factory.CreatePersonWithoutUserAsync());
        var enrollment = await factory.CreateEnrollmentAsync(s.OrganizationId, secondClass.ClassId, sibling);
        var second = await SourcePublish(s.Manager, await SourceCreate(s.Manager, SourceCommand(EducationalSourceScope.Class,
            (await SourceUpload(s.Manager, false)).Id, secondClass.ClassId)));
        using var parent = factory.CreateClient();
        var actor = await CreateMessagingUserAsync(parent);
        await factory.CreateMembershipAsync(actor.UserId, s.OrganizationId, OrganizationRole.Parent);
        await factory.CreateGuardianRelationAsync(actor.UserId, s.OrganizationId, firstChild);
        var guardian = await factory.CreateGuardianRelationAsync(actor.UserId, s.OrganizationId, sibling);
        var (session, _) = await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, s.ClassId, firstChild);
        var reader = scope.ServiceProvider.GetRequiredService<ScopedLearningSourceService>();
        var snapshot = await reader.PrepareAsync(actor.UserId, session, ScopedLearningSourceKind.ClassShared, [new(first.SourceId,1)], default);
        Assert.Equal(firstChild, snapshot.Read.Principal.SelectedChildId);
        Assert.Null(snapshot.Read.Principal.StudentId);
        var authority = ScopedWireContract.Map(snapshot);
        Assert.Equal(firstChild, authority.Principal.SelectedChildId);
        Assert.Null(Assert.Single(authority.Adapter!.Bindings).PrivateLearnerId);
        Assert.Equal(snapshot.Read.SessionExpiresAtUtc.UtcDateTime, authority.Adapter.EffectiveSessionExpiresAtUtc);
        Assert.Null(authority.Principal.TeacherId);
        Assert.Equal(new[] { "parent_child", "parent_selected_class" }, authority.Relations);
        Assert.Equal(first.SourceId, Assert.Single(authority.AllowedPublications).SourceId);
        await Assert.ThrowsAsync<AiServiceException>(() => reader.PrepareAsync(actor.UserId, session, ScopedLearningSourceKind.ClassShared,
            [new(first.SourceId,1), new(second.SourceId,1)], default));
        foreach (var kind in new[] { ScopedLearningSourceKind.TeacherPrivate, ScopedLearningSourceKind.StudentPersonal })
            await Assert.ThrowsAsync<AiServiceException>(() => reader.PrepareAsync(actor.UserId, session, kind, [new(first.SourceId,1)], default));
        using var bytes = await parent.GetAsync($"/api/v1/sources/{first.SourceId}/content");
        Assert.Equal(HttpStatusCode.NotFound, bytes.StatusCode);
        using var raw = await parent.GetAsync($"/api/v1/files/{first.File!.FileAssetId}/content");
        Assert.Equal(HttpStatusCode.NotFound, raw.StatusCode);
        await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, secondClass.ClassId, sibling);
        await Assert.ThrowsAsync<AiServiceException>(() => reader.RevalidateAsync(actor.UserId, session, snapshot, default));
        var siblingSnapshot = await reader.PrepareAsync(actor.UserId, session, ScopedLearningSourceKind.ClassShared, [new(second.SourceId,1)], default);
        Assert.Equal(sibling, siblingSnapshot.Read.Principal.SelectedChildId);
        if (revoke == "guardian") await factory.RevokeGuardianRelationAsync(guardian);
        else
        {
            (await db.Enrollments.SingleAsync(e => e.Id == enrollment)).Withdraw(factory.Clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<AiServiceException>(() => reader.RevalidateAsync(actor.UserId, session, siblingSnapshot, default));
    }
}
