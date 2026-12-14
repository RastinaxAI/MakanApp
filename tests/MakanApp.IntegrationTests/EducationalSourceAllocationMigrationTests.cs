using MakanApp.Domain.Academic;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Knowledge;
using MakanApp.Domain.Organization;
using MakanApp.Domain.Storage;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed class EducationalSourceAllocationMigrationTests
{
    [Theory]
    [InlineData(0, Migration.InitialDatabase)]
    [InlineData(79, "20261201164953_AddAiConversationEducationalClassBindings")]
    [InlineData(84, "20261213191450_CompleteAcademyLifecycleAndPeopleImport")]
    public async Task SourceAllocationMigrationKeepsHistoricalSourceVersionAndChecksSqlInvariants(int count, string start)
    {
        const string prefix = "MakanApp_SourceAllocationMig_";
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = prefix + Guid.NewGuid().ToString("N"),
            IntegratedSecurity = true, TrustServerCertificate = true
        };
        Assert.StartsWith(prefix, connection.InitialCatalog);
        await using var db = new MakanDbContext(new DbContextOptionsBuilder<MakanDbContext>().UseSqlServer(connection.ConnectionString).Options);
        Assert.False(await db.Database.CanConnectAsync());
        var migrator = db.GetService<IMigrator>();
        const string target = "20261214050247_AddEducationalSourceAllocations";
        const string previous = "20261213191450_CompleteAcademyLifecycleAndPeopleImport";
        var now = new DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc);
        var school = Organization.Create("آموزشگاه مهاجرت", now);
        var foreign = Organization.Create("آموزشگاه دیگر", now);
        var user = User.Create(now);
        var period = AcademicPeriod.Create(school.Id, "ترم قدیمی", new(2026, 9, 1), new(2027, 6, 30), now);
        var course = Course.Create(school.Id, "درس قدیمی", now);
        var classroom = Class.CreateDraft(school.Id, period.Id, course.Id, "کلاس قدیمی", 10, now);
        var foreignCourse = Course.Create(foreign.Id, "درس جدا", now);
        var file = FileAsset.CreatePending(Guid.NewGuid(), school.Id, user.Id, "historic.pdf", "legacy-fixture", "application/pdf",
            now, now.AddHours(1), OrganizationRole.Manager);
        file.MarkReady(64, new string('A', 64), now);
        var source = EducationalSource.Create(EducationalSourceScope.Organization, user.Id, school.Id, null,
            Guid.NewGuid(), new string('B', 64), now);
        var version = EducationalSourceVersion.Create(source.Id, 1, file.Id, user.Id, "عنوان تاریخی", null, EducationalSourceType.Document, now);
        version.RecordFileValidation(SourceSafetyStatus.FileValidated);
        version.Publish(true, now);
        source.Publish(version, now);
        try
        {
            if (count != 0)
            {
                await migrator.MigrateAsync(start);
                Assert.Equal(count, (await db.Database.GetAppliedMigrationsAsync()).Count());
                await SeedHistoricalAsync();
            }
            await migrator.MigrateAsync(target);
            await migrator.MigrateAsync(target);
            Assert.Equal(85, (await db.Database.GetAppliedMigrationsAsync()).Count());
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Empty(await db.EducationalSourceAllocations.ToArrayAsync());
            if (count == 0) await SeedHistoricalAsync();
            Assert.Equal("عنوان تاریخی", await db.EducationalSourceVersions.Where(v => v.SourceId == source.Id).Select(v => v.Title).SingleAsync());
            var historicalRole = count == 79 ? (OrganizationRole?)null : OrganizationRole.Manager;
            Assert.Equal(historicalRole, await db.FileAssets.Where(f => f.Id == file.Id).Select(f => f.UploadedByRole).SingleAsync());

            var invalidTarget = await Assert.ThrowsAsync<SqlException>(() => InsertGrant(classroom.Id, course.Id, 1));
            Assert.Equal(547, invalidTarget.Number);

            var allocation = EducationalSourceAllocation.Create(school.Id, source.Id, SourceAllocationTarget.Class, classroom.Id, 1, user.Id, now);
            db.EducationalSourceAllocations.Add(allocation);
            await db.SaveChangesAsync();
            Assert.Equal(8, allocation.RowVersion.Length);
            var duplicate = await Assert.ThrowsAsync<SqlException>(() => InsertGrant(classroom.Id, null, 1));
            Assert.Contains(duplicate.Number, new[] { 2601, 2627 });
            var wrongTenant = await Assert.ThrowsAsync<SqlException>(() => InsertGrant(null, foreignCourse.Id, 1));
            Assert.Equal(547, wrongTenant.Number);
            var wrongVersion = await Assert.ThrowsAsync<SqlException>(() => InsertGrant(null, course.Id, 99));
            Assert.Equal(547, wrongVersion.Number);
            var rollback = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(previous));
            Assert.Equal(51072, rollback.Number);
            Assert.Single(await db.EducationalSourceAllocations.ToArrayAsync());
            await migrator.MigrateAsync(target);
            Assert.Equal(allocation.RowVersion, (await db.EducationalSourceAllocations.AsNoTracking().SingleAsync()).RowVersion);
        }
        finally { await db.Database.EnsureDeletedAsync(); }

        async Task SeedHistoricalAsync()
        {
            foreach (var row in new object[] { school, foreign, user, period, course, classroom, foreignCourse, file, source, version })
                await LegacyAcademicMigrationFixture.InsertAsync(db, row);
        }

        Task<int> InsertGrant(Guid? classId, Guid? courseId, int number) => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT [knowledge].[EducationalSourceAllocations]
                ([Id],[OrganizationId],[SourceId],[SourceVersion],[ClassId],[CourseId],[AssignedByUserId],[AssignedAtUtc])
            VALUES ({Guid.NewGuid()},{school.Id},{source.Id},{number},{classId},{courseId},{user.Id},{now})
            """);
    }
}
