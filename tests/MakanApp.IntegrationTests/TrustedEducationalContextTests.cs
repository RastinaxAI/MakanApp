using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Ai;
using MakanApp.Application.Knowledge;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Commerce;
using MakanApp.Domain.Intelligence;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Theory]
    [InlineData(OrganizationRole.Student)]
    [InlineData(OrganizationRole.Teacher)]
    [InlineData(OrganizationRole.Manager)]
    public async Task TrustedEducationAndOperationRecoveryBindOneClassAndRecheckGrants(OrganizationRole role)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var (actor, user) = role switch
        {
            OrganizationRole.Teacher => (s.Teacher, s.TeacherId),
            OrganizationRole.Student => (s.Student, s.StudentId),
            _ => (s.Manager, s.ManagerId)
        };
        var other = await factory.CreateAcademicClassAsync(s.OrganizationId);
        var (session, member) = await SelectScopedClass(actor, user, s.OrganizationId, role, s.ClassId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var context = scope.ServiceProvider.GetRequiredService<TrustedEducationalContextResolver>();
        if (role == OrganizationRole.Student)
        {
            var student = await db.Enrollments.Where(x => x.Id == s.EnrollmentId).Select(x => x.LearnerOrganizationPersonId).SingleAsync();
            await factory.CreateEnrollmentAsync(s.OrganizationId, other.ClassId, student);
        }
        if (role == OrganizationRole.Teacher) await factory.CreateTeacherAssignmentAsync(s.OrganizationId, other.ClassId, member);
        var selected = await context.ResolveAsync(user, session, default);
        Assert.NotNull(selected);
        Assert.Equal(s.ClassId, selected.ClassId);
        Assert.Null(selected.GradeLevel);
        Assert.Null(selected.EducationalStage);
        Assert.DoesNotContain(user.ToString(), JsonSerializer.Serialize(selected));
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, actor);
        var id = Guid.NewGuid();
        await AdaptiveChat(client, new("درس", null) { OperationId = id });
        Assert.True((await Receipt(client, id)).ResultAvailable);
        await SelectScopedClass(actor, user, s.OrganizationId, role, other.ClassId);
        var changed = await context.ResolveAsync(user, session, default);
        Assert.Equal(other.CourseId, changed!.CourseId);
        Assert.Equal(other.PeriodId, changed.AcademicPeriodId);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ReceiptPath(id))).StatusCode);
        await SelectScopedClass(actor, user, s.OrganizationId, role, s.ClassId);
        if (role == OrganizationRole.Teacher)
            (await db.TeacherAssignments.SingleAsync(x => x.Id == s.TeacherAssignmentId)).End(DateTime.UtcNow);
        else if (role == OrganizationRole.Student)
            (await db.Enrollments.SingleAsync(x => x.Id == s.EnrollmentId)).Withdraw(DateTime.UtcNow);
        else (await db.Memberships.SingleAsync(x => x.Id == member)).Suspend();
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<AiServiceException>(() => context.ResolveAsync(user, session, default));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ReceiptPath(id))).StatusCode);
    }

    [Fact]
    public async Task TrustedEducationAndOperationRecoveryNeverUnionSiblingGrants()
    {
        using var s = await CreateOfficialScenarioAsync(false);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var context = scope.ServiceProvider.GetRequiredService<TrustedEducationalContextResolver>();
        var student = await db.Enrollments.Where(x => x.Id == s.EnrollmentId).Select(x => x.LearnerOrganizationPersonId).SingleAsync();
        var sibling = await factory.CreateOrganizationPersonAsync(s.OrganizationId, await factory.CreatePersonWithoutUserAsync());
        await factory.CreateEnrollmentAsync(s.OrganizationId, s.ClassId, sibling);
        using var parent = factory.CreateClient();
        var actor = await CreateMessagingUserAsync(parent);
        await factory.CreateMembershipAsync(actor.UserId, s.OrganizationId, OrganizationRole.Parent);
        var link = await factory.CreateGuardianRelationAsync(actor.UserId, s.OrganizationId, student);
        await factory.CreateGuardianRelationAsync(actor.UserId, s.OrganizationId, sibling);
        var (session, _) = await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, s.ClassId, student);
        Assert.Equal(s.ClassId, (await context.ResolveAsync(actor.UserId, session, default))!.ClassId);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, parent);
        var id = Guid.NewGuid();
        await AdaptiveChat(client, new("درس فرزند", null) { OperationId = id });
        Assert.True((await Receipt(client, id)).ResultAvailable);
        await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, s.ClassId, sibling);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ReceiptPath(id))).StatusCode);
        await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, s.ClassId, student);
        await factory.RevokeGuardianRelationAsync(link);
        await Assert.ThrowsAsync<AiServiceException>(() => context.ResolveAsync(actor.UserId, session, default));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ReceiptPath(id))).StatusCode);
    }

    [Fact]
    public async Task TrustedEducationAndOperationRecoveryFollowOrganizationWithoutCrossScopeFallback()
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var org = await factory.CreateOrganizationAsync(NewOrganizationName());
        var other = await factory.CreateAcademicClassAsync(org);
        await factory.CreateMembershipAsync(s.ManagerId, org, OrganizationRole.Manager);
        var (session, _) = await SelectScopedClass(s.Manager, s.ManagerId, s.OrganizationId, OrganizationRole.Manager, s.ClassId);
        using var host = AdaptiveHost();
        using var client = KnowledgeClient(host, s.Manager);
        var id = Guid.NewGuid();
        await AdaptiveChat(client, new("زمینه", null) { OperationId = id });
        await SelectScopedClass(s.Manager, s.ManagerId, org, OrganizationRole.Manager, other.ClassId);
        await using var scope = factory.Services.CreateAsyncScope();
        var resolver = scope.ServiceProvider.GetRequiredService<TrustedEducationalContextResolver>();
        Assert.Equal(other.ClassId, (await resolver.ResolveAsync(s.ManagerId, session, default))!.ClassId);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ReceiptPath(id))).StatusCode);
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        (await db.AcademicPeriods.SingleAsync(x => x.Id == other.PeriodId)).Close();
        await db.SaveChangesAsync();
        Assert.Null(await resolver.ResolveAsync(s.ManagerId, session, default));
    }

    [Fact]
    public async Task TrustedEducationPersonalClassTitlesAndConflictingPreferencesCannotGrantGrade()
    {
        using var setup = factory.CreateClient();
        var user = await CreateMessagingUserAsync(setup);
        await PersonalKnowledgeContext(setup);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var session = await db.UserSessions.Where(x => x.UserId == user.UserId).Select(x => x.Id).SingleAsync();
        var resolver = scope.ServiceProvider.GetRequiredService<TrustedEducationalContextResolver>();
        Assert.Null(await resolver.ResolveAsync(user.UserId, session, default));
        foreach (var title in new[] { "پایه سوم", "پایه ششم" })
            db.PersonalClasses.Add(PersonalClass.Create(user.UserId, title, Guid.NewGuid(), DateTime.UtcNow));
        await db.SaveChangesAsync();
        Assert.Null(await resolver.ResolveAsync(user.UserId, session, default));
    }

    [Fact]
    public async Task OperationRecoveryRechecksAllocatedVersionAfterRevocation()
    {
        using var school = await CreateOfficialScenarioAsync(false);
        await KnowledgeContract(SubscriptionOwner.Organization(school.OrganizationId));
        var source = await PublishOrganizationSource(school.Manager);
        var grant = await SetAllocation(school.Manager, source.SourceId, SourceAllocationTarget.Class, school.ClassId, 1);
        using var host = AdaptiveHost();
        using var manager = KnowledgeClient(host, school.Manager);
        using var student = KnowledgeClient(host, school.Student);
        using var ingest = await manager.PostAsJsonAsync(KnowledgePath(source, "ingest"),
            new KnowledgeMutationCommand(Guid.NewGuid(), source.Version, "تست رسید"), JsonOptions);
        ingest.EnsureSuccessStatusCode();
        await SelectScopedClass(school.Student, school.StudentId, school.OrganizationId, OrganizationRole.Student, school.ClassId);
        var id = Guid.NewGuid();
        await AdaptiveChat(student, new("درس", null)
        {
            OperationId = id, Mode = AiChatMode.SourcesOnly, SelectedSources = [new(source.SourceId, 1)]
        });
        Assert.True((await Receipt(student, id)).ResultAvailable);
        await RevokeAllocation(school.Manager, source.SourceId, grant);
        using var hidden = await student.GetAsync(ReceiptPath(id));
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(AiInvocationErrorCodes.NotFound, await AdaptiveProblem(hidden));
    }
}
