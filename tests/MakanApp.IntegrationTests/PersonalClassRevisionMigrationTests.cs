using MakanApp.Domain.Academic;
using MakanApp.Domain.Identity;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class PersonalClassRevisionMigrationTests(MakanAppWebApplicationFactory factory)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PersonalClassRevisionsUpgradeDoesNotBackfillHistoryAndSqlEnforcesKeys(bool withBaseline)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var source = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var connection = new SqlConnectionStringBuilder(source.Database.GetConnectionString())
        { InitialCatalog = "MakanApp_PersonalClassRevision_Migration_" + Guid.NewGuid().ToString("N") };
        Assert.StartsWith("(localdb)", connection.DataSource, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("MakanApp_PersonalClassRevision_Migration_", connection.InitialCatalog, StringComparison.Ordinal);
        await using var db = new MakanDbContext(new DbContextOptionsBuilder<MakanDbContext>().UseSqlServer(connection.ConnectionString).Options);
        Assert.False(await db.Database.CanConnectAsync());
        try
        {
            const string baseline = "20261213051809_AddTermsSessionActivityAndAssistantHistory";
            const string target = "20261213141604_AddPersonalClassRequestRevisionsAndSettings";
            var migrator = db.GetService<IMigrator>();
            var now = DateTime.UtcNow;
            var user = User.Create(now);
            var classId = Guid.NewGuid();
            var id = Guid.NewGuid();
            if (withBaseline)
            {
                await migrator.MigrateAsync(baseline);
                Assert.Equal(82, (await db.Database.GetAppliedMigrationsAsync()).Count());
                db.Users.Add(user);
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT [academic].[PersonalClasses]
                        ([Id],[HostUserId],[ClientOperationId],[Title],[CreatedAtUtc],[State],[MigrationState])
                    VALUES ({classId},{user.Id},{Guid.NewGuid()},N'کلاس قبلی',{now},3,1)
                    """);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT [academic].[PersonalClassRequests]
                        ([Id],[RequesterUserId],[ClientOperationId],[CreationPayloadHash],[Title],[Purpose],
                         [SuggestedCapacity],[Status],[CreatedAtUtc],[UpdatedAtUtc],[SubmittedAtUtc])
                    VALUES ({id},{user.Id},{Guid.NewGuid()},REPLICATE('A',64),N'درخواست قبلی',N'ادبیات',8,2,{now},{now},{now})
                    """);
            }
            await migrator.MigrateAsync(target);
            await migrator.MigrateAsync(target);
            Assert.Equal(83, (await db.Database.GetAppliedMigrationsAsync()).Count());
            db.ChangeTracker.Clear();
            Assert.Empty(await db.PersonalClassRequestRevisions.ToArrayAsync());
            Assert.Empty(await db.PersonalClassRequestRevisionEvents.ToArrayAsync());
            if (!withBaseline) return;
            var request = await db.PersonalClassRequests.SingleAsync(x => x.Id == id);
            Assert.Equal("درخواست قبلی", request.Title);
            Assert.Equal(PersonalClassRequestStatus.Submitted, request.Status);
            Assert.Equal(now, request.SubmittedAtUtc);
            Assert.Null(request.LatestSubmittedRevisionNumber);
            Assert.Null(request.Rules);
            var legacy = await db.PersonalClasses.SingleAsync(x => x.Id == classId);
            Assert.Equal("کلاس قبلی", legacy.Title);
            Assert.Equal(user.Id, legacy.HostUserId);
            Assert.Null(legacy.Purpose);
            Assert.Null(legacy.Description);
            Assert.Null(legacy.Rules);
            Assert.Null(legacy.SettingsUpdatedAtUtc);
            Task<int> Insert(Guid key, int number, int capacity) => db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT [academic].[PersonalClassRequestRevisions]
                    ([RequestId],[RevisionNumber],[Title],[Purpose],[SubmittedByUserId],[SubmittedAtUtc],[SuggestedCapacity])
                VALUES ({key},{number},N'تمرین',N'هدف',{user.Id},{now},{capacity})
                """);
            Assert.Equal(547, (await Assert.ThrowsAsync<SqlException>(() => Insert(Guid.NewGuid(), 1, 1))).Number);
            Assert.Equal(547, (await Assert.ThrowsAsync<SqlException>(() => Insert(id, 0, 1))).Number);
            Assert.Equal(547, (await Assert.ThrowsAsync<SqlException>(() => Insert(id, 1, 0))).Number);
            Assert.Equal(1, await Insert(id, 1, 1));
            Assert.Equal(2627, (await Assert.ThrowsAsync<SqlException>(() => Insert(id, 1, 1))).Number);
            var missingAudit = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT [academic].[PersonalClassRequestRevisionEvents] ([AuditId],[RequestId],[RevisionNumber],[InputVersion])
                VALUES ({Guid.NewGuid()},{id},1,0x0000000000000001)
                """));
            Assert.Equal(547, missingAudit.Number);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
