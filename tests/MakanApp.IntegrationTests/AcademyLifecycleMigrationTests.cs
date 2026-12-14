using MakanApp.Domain.Academic;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Organization;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed class AcademyLifecycleMigrationTests
{
    [Theory]
    [InlineData(0, Migration.InitialDatabase)]
    [InlineData(79, "20261201164953_AddAiConversationEducationalClassBindings")]
    [InlineData(83, "20261213141604_AddPersonalClassRequestRevisionsAndSettings")]
    public async Task AcademyMigrationKeepsHistoricSchoolDataAndAddsNullableFields(int count, string start)
    {
        const string prefix = "MakanApp_AcademyMig_";
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = prefix + Guid.NewGuid().ToString("N"),
            IntegratedSecurity = true, TrustServerCertificate = true
        };
        Assert.StartsWith(prefix, connection.InitialCatalog);
        await using var db = new MakanDbContext(new DbContextOptionsBuilder<MakanDbContext>().UseSqlServer(connection.ConnectionString).Options);
        Assert.False(await db.Database.CanConnectAsync());
        try
        {
            var migrator = db.GetService<IMigrator>();
            const string target = "20261213191450_CompleteAcademyLifecycleAndPeopleImport";
            var school = Guid.NewGuid();
            var period = Guid.NewGuid();
            var course = Guid.NewGuid();
            var classId = Guid.NewGuid();
            var session = Guid.NewGuid();
            var now = new DateTime(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc);
            if (count != 0)
            {
                await migrator.MigrateAsync(start);
                Assert.Equal(count, (await db.Database.GetAppliedMigrationsAsync()).Count());
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT [organization].[Organizations] ([Id],[Name],[Status],[CreatedAtUtc])
                    VALUES ({school},N'مدرسه پیشین',1,{now})
                    INSERT [academic].[AcademicPeriods] ([Id],[OrganizationId],[Title],[StartDate],[EndDate],[Status],[CreatedAtUtc])
                    VALUES ({period},{school},N'ترم پیشین','2026-09-01','2027-06-30',1,{now})
                    INSERT [academic].[Courses] ([Id],[OrganizationId],[Title],[Status],[CreatedAtUtc])
                    VALUES ({course},{school},N'درس پیشین',1,{now})
                    INSERT [academic].[Classes] ([Id],[OrganizationId],[AcademicPeriodId],[CourseId],[Title],[Capacity],[Status],[CreatedAtUtc],[ActivatedAtUtc])
                    VALUES ({classId},{school},{period},{course},N'کلاس پیشین',5,2,{now},{now})
                    INSERT [academic].[Sessions] ([Id],[OrganizationId],[ClassId],[Title],[StartUtc],[EndUtc],[TimeZoneId],[MeetingUrl],[Status],[CreatedAtUtc],[ActivityRevision])
                    VALUES ({session},{school},{classId},N'جلسه پیشین',{now},{now.AddHours(1)},N'UTC',N'https://example.invalid/pre-existing',1,{now},1)
                    """);
            }
            await migrator.MigrateAsync(target);
            await migrator.MigrateAsync(target);
            Assert.Equal(84, (await db.Database.GetAppliedMigrationsAsync()).Count());
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Empty(await db.SchoolPeopleImportReceipts.ToArrayAsync());
            if (count == 0) return;

            var schoolEntity = await db.Organizations.SingleAsync(o => o.Id == school);
            Assert.Equal("مدرسه پیشین", schoolEntity.Name);
            Assert.Null(schoolEntity.Address);
            Assert.Null(schoolEntity.Rules);
            Assert.Null(schoolEntity.SettingsUpdatedAtUtc);
            Assert.Null((await db.AcademicPeriods.SingleAsync(p => p.Id == period)).Description);
            Assert.Null((await db.Courses.SingleAsync(p => p.Id == course)).Description);
            var prior = await db.AcademicSessions.SingleAsync(s => s.Id == session);
            Assert.Equal(classId, prior.ClassId);
            Assert.Equal("https://example.invalid/pre-existing", prior.MeetingUrl);
            Assert.Equal(SessionStatus.Scheduled, prior.Status);
            Assert.Null(prior.PhysicalLocation);
            Assert.Equal(8, prior.RowVersion.Length);

            var actor = User.Create(now);
            db.Users.Add(actor);
            await db.SaveChangesAsync();
            var operation = Guid.NewGuid();
            Task<int> Receipt(Guid org) => db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT [organization].[SchoolPeopleImportReceipts] ([OrganizationId],[ActorUserId],[ClientOperationId],[RequestHash],[ResultJson],[CompletedAtUtc])
                VALUES ({org},{actor.Id},{operation},REPLICATE('A',64),N'[]',{now})
                """);
            Assert.Equal(547, (await Assert.ThrowsAsync<SqlException>(() => Receipt(Guid.NewGuid()))).Number);
            Assert.Equal(1, await Receipt(school));
            Assert.Equal(2627, (await Assert.ThrowsAsync<SqlException>(() => Receipt(school))).Number);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
