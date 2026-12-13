using MakanApp.Application.Ai;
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
    [InlineData("gap")]
    [InlineData("overflow")]
    [InlineData("digest")]
    [InlineData("legacy")]
    public async Task ScopedSnapshotChecksEntireVersionChainAndPreservesUnknownProvenance(string fixture)
    {
        using var s = await CreateOfficialScenarioAsync(false);
        var publication = await PublishScopedClass(s);
        var (session, _) = await SelectScopedClass(s.Manager, s.ManagerId, s.OrganizationId, OrganizationRole.Manager, s.ClassId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var source = await db.EducationalSources.SingleAsync(v => v.Id == publication.SourceId);
        var file = await db.FileAssets.SingleAsync(f => f.Id == publication.File!.FileAssetId);
        if (fixture == "legacy") db.Entry(file).Property(f => f.UploadedByRole).CurrentValue = null;
        else if (fixture == "digest") db.Entry(file).Property(f => f.Sha256Hash).CurrentValue = new string('z', 64);
        else
        {
            var count = fixture == "gap" ? 3 : ScopedLearningSourceService.MaximumVersions + 1;
            var now = factory.Clock.GetUtcNow().UtcDateTime;
            for (var number = 2; number <= count; number++)
            {
                source.AdvanceVersion(now);
                if (fixture == "gap" && number == 2) continue;
                var version = EducationalSourceVersion.Create(source.Id, number, file.Id, s.ManagerId, "منبع ساختگی", null, EducationalSourceType.Document, now);
                version.RecordFileValidation(SourceSafetyStatus.FileValidated);
                version.Publish(true, now);
                source.Publish(version, now);
                db.EducationalSourceVersions.Add(version);
            }
        }
        await db.SaveChangesAsync();
        var reader = scope.ServiceProvider.GetRequiredService<ScopedLearningSourceService>();
        var prepare = () => reader.PrepareAsync(s.ManagerId, session, ScopedLearningSourceKind.ClassShared, [new(source.Id,source.PublishedVersion!.Value)], default);
        if (fixture == "legacy")
        {
            var snapshot = await prepare();
            var actual = Assert.Single(Assert.Single(snapshot.Read.Publications).Versions);
            var wire = ScopedWireContract.Map(snapshot);
            Assert.Equal("manager_class", Assert.Single(wire.Relations));
            Assert.Equal(s.ManagerId, wire.Publications[0].CreatedByUserId);
            Assert.Null(wire.Publications[0].Versions[0].UploadedByRole);
            Assert.Null(wire.Principal.TeacherId);
            Assert.Equal(s.ManagerId, actual.UploadedByUserId);
            Assert.Null(actual.UploadedByRole);
        }
        else
        {
            var denied = await Assert.ThrowsAsync<AiServiceException>(prepare);
            Assert.Equal(AiSourceErrorCodes.NotReady, denied.Code);
        }
    }
}
