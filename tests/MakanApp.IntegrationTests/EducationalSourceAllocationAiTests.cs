using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SourceAllocationKnowledgeRechecksExactContextAndSuppressesRevokedOrMismatchedEvidence(bool regrant, bool wrongVersion)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        await KnowledgeContract(SubscriptionOwner.Organization(s.OrganizationId));
        var source = await PublishOrganizationSource(s.Manager);
        var allocation = await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1);
        var control = new KnowledgeTransport();
        using var host = KnowledgeHost(control);
        using var manager = KnowledgeClient(host, s.Manager);
        using var learner = KnowledgeClient(host, s.Student);
        using (var ingest = await manager.PostAsJsonAsync(KnowledgePath(source, "ingest"),
            new KnowledgeMutationCommand(Guid.NewGuid(), source.Version, "آزمون تخصیص"), JsonOptions))
            ingest.EnsureSuccessStatusCode();

        var query = new KnowledgeQueryCommand(Guid.NewGuid(), "پرسش آزمایشی", [new(source.SourceId, 1)]);
        var calls = control.Calls;
        using (var withoutClass = await learner.PostAsJsonAsync("/api/v1/ai/knowledge/retrieve", query, JsonOptions))
            await ExpectSourceFailure(withoutClass, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
        Assert.Equal(calls, control.Calls);

        await SelectScopedClass(s.Student, s.StudentId, s.OrganizationId, OrganizationRole.Student, s.ClassId);
        using (var allowed = await learner.PostAsJsonAsync("/api/v1/ai/knowledge/retrieve", query, JsonOptions))
        {
            allowed.EnsureSuccessStatusCode();
            var response = (await allowed.Content.ReadFromJsonAsync<KnowledgeRetrieveResponse>(JsonOptions))!;
            Assert.Equal(source.SourceId, Assert.Single(response.Results).SourceId);
        }
        Assert.Equal(new KnowledgeSourceVersion(source.SourceId, 1), Assert.Single(control.Allowlists[^1]));
        Assert.Single(control.Staged);
        if (wrongVersion) control.RetrievalVersionOverride = 2;
        else
            control.BeforeRetrievalResponse = async () =>
            {
                var revoked = await RevokeAllocation(s.Manager, source.SourceId, allocation);
                if (regrant)
                    await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1, revoked.Version);
            };
        using (var suppressed = await learner.PostAsJsonAsync("/api/v1/ai/knowledge/retrieve",
            query with { ClientOperationId = Guid.NewGuid() }, JsonOptions))
        {
            Assert.Equal(wrongVersion ? HttpStatusCode.BadGateway : regrant ? HttpStatusCode.Conflict : HttpStatusCode.NotFound, suppressed.StatusCode);
            Assert.DoesNotContain("Synthetic knowledge evidence", await suppressed.Content.ReadAsStringAsync());
        }
        Assert.Equal(0, control.RagCalls);
        if (!regrant && !wrongVersion)
        {
            calls = control.Calls;
            using var retry = await learner.PostAsJsonAsync("/api/v1/ai/knowledge/retrieve", query, JsonOptions);
            await ExpectSourceFailure(retry, HttpStatusCode.NotFound, SourceErrorCodes.NotFound);
            Assert.Equal(calls, control.Calls);
        }
        Assert.Single(control.Staged);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceAllocationScopedKeepsParentIsolationPublicationAndRealUploader(bool legacyRole)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        await SourceContract(SubscriptionOwner.Organization(s.OrganizationId), 10);
        var source = await PublishOrganizationSource(s.Manager);
        var other = await factory.CreateAcademicClassAsync(s.OrganizationId);
        var grant = await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        if (legacyRole)
            await db.FileAssets.Where(x => x.Id == source.File!.FileAssetId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.UploadedByRole, (OrganizationRole?)null));
        var child = await db.Enrollments.Where(x => x.Id == s.EnrollmentId).Select(x => x.LearnerOrganizationPersonId).SingleAsync();
        var sibling = await factory.CreateOrganizationPersonAsync(s.OrganizationId, await factory.CreatePersonWithoutUserAsync());
        await factory.CreateEnrollmentAsync(s.OrganizationId, other.ClassId, sibling);
        using var parent = factory.CreateClient();
        var actor = await CreateMessagingUserAsync(parent);
        await factory.CreateMembershipAsync(actor.UserId, s.OrganizationId, OrganizationRole.Parent);
        var relationship = await factory.CreateGuardianRelationAsync(actor.UserId, s.OrganizationId, child);
        await factory.CreateGuardianRelationAsync(actor.UserId, s.OrganizationId, sibling);
        var (session, _) = await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, s.ClassId, child);

        var reader = scope.ServiceProvider.GetRequiredService<ScopedLearningSourceService>();
        var selection = new[] { new KnowledgeSourceVersion(source.SourceId, 1) };
        var snapshot = await reader.PrepareAsync(actor.UserId, session, ScopedLearningSourceKind.ClassShared, selection, default);
        Assert.Equal(child, snapshot.Read.Principal.SelectedChildId);
        var preserved = Assert.Single(snapshot.Read.Publications);
        Assert.Equal(source.SourceId, preserved.SourceId);
        Assert.Equal(s.ManagerId, preserved.CreatedByUserId);
        var file = Assert.Single(preserved.Versions);
        Assert.Equal(source.File!.FileAssetId, file.FileId);
        Assert.Equal(s.ManagerId, file.UploadedByUserId);
        Assert.Equal(legacyRole ? (OrganizationRole?)null : OrganizationRole.Manager, file.UploadedByRole);
        Assert.Equal($"{source.SourceId:D}:1", Assert.Single(ScopedWireContract.Map(snapshot).Adapter!.Bindings).PublicationId);
        using (var none = await parent.GetAsync($"/api/v1/sources/{source.SourceId}/content"))
            Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        using (var none = await parent.GetAsync($"/api/v1/files/{source.File.FileAssetId}/content"))
            Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);

        await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, other.ClassId, sibling);
        await Assert.ThrowsAsync<AiServiceException>(() =>
            reader.PrepareAsync(actor.UserId, session, ScopedLearningSourceKind.ClassShared, selection, default));
        await SelectScopedClass(parent, actor.UserId, s.OrganizationId, OrganizationRole.Parent, s.ClassId, child);
        snapshot = await reader.PrepareAsync(actor.UserId, session, ScopedLearningSourceKind.ClassShared, selection, default);
        var revoked = await RevokeAllocation(s.Manager, source.SourceId, grant);
        await Assert.ThrowsAsync<AiServiceException>(() => reader.RevalidateAsync(actor.UserId, session, snapshot, default));
        await SetAllocation(s.Manager, source.SourceId, SourceAllocationTarget.Class, s.ClassId, 1, revoked.Version);
        var reauthorized = await reader.PrepareAsync(actor.UserId, session, ScopedLearningSourceKind.ClassShared, selection, default);
        Assert.NotEqual(snapshot.Read.AuthorizationRevision, reauthorized.Read.AuthorizationRevision);
        Assert.Equal(snapshot.Read.ContentRevision, reauthorized.Read.ContentRevision);
        await Assert.ThrowsAsync<AiServiceException>(() => reader.RevalidateAsync(actor.UserId, session, snapshot, default));
        await factory.RevokeGuardianRelationAsync(relationship);
        await Assert.ThrowsAsync<AiServiceException>(() => reader.RevalidateAsync(actor.UserId, session, reauthorized, default));
    }

    [Fact]
    public async Task SourceAllocationOpenApiKeepsExistingSourceRoutesAndDocumentsNewBearerOperations()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        using var openApi = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = openApi.RootElement.GetProperty("paths");
        foreach (var (path, method) in new[]
        {
            ("/api/v1/sources/{id}/allocations", "get"),
            ("/api/v1/sources/{id}/allocations/{target}/{targetId}", "put"),
            ("/api/v1/sources/{id}/allocations/{allocationId}/revoke", "post")
        })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            Assert.True(operation.GetProperty("responses").TryGetProperty("404", out _));
        }
        Assert.True(paths.GetProperty("/api/v1/sources/{id}/content").TryGetProperty("get", out _));
        var result = openApi.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("EducationalSourceResult");
        Assert.True(result.GetProperty("properties").TryGetProperty("allocation", out _));
        Assert.False(result.GetProperty("properties").TryGetProperty("allocationStamp", out _));
    }
}
