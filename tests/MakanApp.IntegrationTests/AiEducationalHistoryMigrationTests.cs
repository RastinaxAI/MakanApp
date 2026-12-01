using MakanApp.Application.Ai;
using MakanApp.Domain.Identity;
using MakanApp.Infrastructure.Ai;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class AdaptiveAiMigrationTests
{
    [Fact]
    public async Task EducationalHistoryUpgradePreservesLegacyPairsAndDefaultsToNoEducationalPins()
    {
        await Isolated(async options => {
            await using var db = new MakanDbContext(options); var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261122085930_AddMessagingMediaReviews");
            var owner = User.Create(DateTime.UtcNow); db.Users.Add(owner); await db.SaveChangesAsync();
            var id = Guid.NewGuid(); var operation = Guid.NewGuid(); var hash = new byte[32]; var now = DateTime.UtcNow;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO [intelligence].[AiConversations] ([Id],[OwnerUserId],[ContextFingerprint],[NextSequence],[SourcePins],[CreatedAtUtc],[UpdatedAtUtc])
                VALUES ({id},{owner.Id},{hash},3,N'[]',{now},{now});
                INSERT INTO [intelligence].[AiConversationTurns] ([Id],[ConversationId],[OwnerUserId],[OperationId],[Sequence],[Role],[Text],[IsCompleted],[IntentHash],[CreatedAtUtc],[CompletedAtUtc])
                VALUES ({Guid.NewGuid()},{id},{owner.Id},{operation},1,1,N'synthetic question',1,{hash},{now},{now}),
                       ({Guid.NewGuid()},{id},{owner.Id},{operation},2,2,N'synthetic answer',1,{hash},{now},{now});
                """);
            await migrator.MigrateAsync(); await migrator.MigrateAsync();
            Assert.False(db.Database.HasPendingModelChanges());
            var old = await db.AiConversations.AsNoTracking().SingleAsync(); Assert.Empty(old.EducationalClassIds);
            var store = new EfAiConversationStore(db, TimeProvider.System);
            Assert.Equal(2, (await store.ReadHistoryAsync(owner.Id, id, null, hash, Authorize, default)).History.Count);
            var nextOperation = Guid.NewGuid(); var classId = Guid.NewGuid();
            await store.OpenAsync(owner.Id, id, nextOperation, hash, hash, Authorize, default);
            await store.CompleteAsync(owner.Id, id, nextOperation, hash, "new question", "new answer", [], Authorize, default, [classId]);
            Assert.Equal(classId, Assert.Single((await db.AiConversations.AsNoTracking().SingleAsync()).EducationalClassIds));
            Assert.Equal(4, await db.AiConversationTurns.CountAsync());
            var invalid = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [intelligence].[AiConversations] SET [EducationalClassIds]=N'invalid-json' WHERE [Id]={id}"));
            Assert.Equal(547, invalid.Number);
            var rollback = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync("20261122085930_AddMessagingMediaReviews"));
            Assert.Equal(51000, rollback.Number);
        });
    }
}
