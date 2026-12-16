using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MakanApp.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace MakanApp.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class MaxScoreExporterRegressionTests
{
    private const string Approved = "dfed48e56c0a7fa68296f164d32bb7a96ac2744c2f7b0d5990a9b0f0356be9ac";
    private const string Target = "20261214050247_AddEducationalSourceAllocations";
    private static readonly Lazy<Task<string>> Script = new(async () =>
    {
        var path = await TestPowerShell.ExportAsync("0", Target, "maxscore-acceptance");
        var sql = await File.ReadAllTextAsync(path);
        Assert.DoesNotMatch(new Regex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase), sql);
        var add = sql.IndexOf("ADD [MaxScore] decimal(9,2) NULL", StringComparison.Ordinal);
        var fill = sql.IndexOf("SET [MaxScore] = 20 WHERE [MaxScore] IS NULL", StringComparison.Ordinal);
        var required = sql.IndexOf("ALTER COLUMN [MaxScore] decimal(9,2) NOT NULL", StringComparison.Ordinal);
        Assert.True(add > 0 && fill > add && required > fill);
        Assert.Contains("EXEC(N''", sql[add..fill]);
        Assert.Contains("EXEC(N''", sql[fill..required]);
        // فقط برای مقایسه با رسید Windows، قرارداد انتهای خط را یکسان می‌کنیم.
        byte[] canonical = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sql.ReplaceLineEndings("\r\n"))];
        if (OperatingSystem.IsWindows()) Assert.Equal(Approved, Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(path))));
        Assert.Equal(Approved, Convert.ToHexStringLower(SHA256.HashData(canonical)));
        return sql;
    });

    [Theory]
    [InlineData(0, false)]
    [InlineData(9, false)]
    [InlineData(9, true)]
    [InlineData(79, false)]
    [InlineData(84, false)]
    [InlineData(85, false)]
    public async Task OfficialSqlPreservesHistorySchemaAndExistingVersionsAcrossTwoExecutions(int baseline, bool seed)
    {
        var sql = await Script.Value;
        var target = IsolatedTestSql.ForDatabase($"MakanApp_MaxScore_{Guid.NewGuid():N}", pooling: false);
        await OwnedTestDatabase.RunAsync(target, async () =>
        {
            await using var db = new MakanDbContext(new DbContextOptionsBuilder<MakanDbContext>()
                .UseSqlServer(target.ConnectionString).Options);
            var expected = db.Database.GetMigrations().Take(85).ToArray();
            Assert.Equal(Target, expected[84]);
            Assert.Equal("20261004170944_AddAssignmentEvaluations", expected[9]);
            if (baseline > 0)
                await db.GetService<IMigrator>().MigrateAsync(expected[baseline - 1]);
            Assert.Equal(expected.Take(baseline), await db.Database.GetAppliedMigrationsAsync());
            if (seed) await ExecuteAsync(target, Seed);
            var before = seed ? Assert.IsType<string>(await ExecuteAsync(target, Identity)) : null;
            for (var pass = 1; pass <= 2; pass++)
            {
                // هر بار روی یک اتصال مستقل، خود فایل رسمی بی‌کم‌وکاست اجرا می‌شود.
                await ExecuteAsync(target, sql);
                Assert.Equal(expected, await db.Database.GetAppliedMigrationsAsync());
                Assert.Equal(1, await ExecuteAsync(target, Schema));
                if (!seed) continue;
                Assert.Equal(before, await ExecuteAsync(target, Identity));
                Assert.Equal(pass == 1 ? 20m : 17.25m, await ExecuteAsync(target, "SELECT MaxScore FROM assessment.AssignmentVersions"));
                var error = await Assert.ThrowsAsync<SqlException>(() =>
                    ExecuteAsync(target, "UPDATE assessment.AssignmentVersions SET MaxScore=0"));
                Assert.Equal(547, error.Number);
                if (pass == 1) await ExecuteAsync(target, "UPDATE assessment.AssignmentVersions SET MaxScore=17.25");
            }
        });
    }

    private static async Task<object?> ExecuteAsync(SqlConnectionStringBuilder target, string sql)
    {
        await using var connection = new SqlConnection(target.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 300;
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }

    private const string Schema = """
        SELECT COUNT(*) FROM sys.columns c WHERE object_id=OBJECT_ID('assessment.AssignmentVersions')
        AND name='MaxScore' AND is_nullable=0 AND precision=9 AND scale=2 AND TYPE_NAME(user_type_id)='decimal'
        AND default_object_id=0 AND EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=c.object_id
        AND name='CK_AssignmentVersions_MaxScore' AND is_not_trusted=0 AND is_disabled=0)
        """;

    private const string Identity = """
        SELECT CONCAT(v.Id,v.Title,v.Description,v.OrganizationId,v.ClassId,v.AssignmentId,v.CreatedByMembershipId,
            v.DueAtUtc,v.MaxAttempts,v.CreatedAtUtc,a.Id,c.Id,o.Id,m.Id,u.Id)
        FROM assessment.AssignmentVersions v JOIN assessment.Assignments a ON a.Id=v.AssignmentId
        JOIN academic.Classes c ON c.Id=v.ClassId JOIN organization.Organizations o ON o.Id=v.OrganizationId
        JOIN organization.Memberships m ON m.Id=v.CreatedByMembershipId JOIN [identity].Users u ON u.Id=m.UserId
        WHERE v.Title='Step12-preserved'
        """;

    private const string Seed = """
        DECLARE @u uniqueidentifier=NEWID(),@o uniqueidentifier=NEWID(),@m uniqueidentifier=NEWID(),@c uniqueidentifier=NEWID(),@p uniqueidentifier=NEWID(),@cl uniqueidentifier=NEWID(),@a uniqueidentifier=NEWID(),@t datetime2='2026-03-01';
        INSERT [identity].Users(Id,CreatedAtUtc) VALUES(@u,@t);
        INSERT organization.Organizations(Id,Name,Status,CreatedAtUtc) VALUES (@o,'Step12 synthetic',1,@t);
        INSERT organization.Memberships(Id,UserId,OrganizationId,Status,CreatedAtUtc,ActivatedAtUtc) VALUES (@m,@u,@o,1,@t,@t);
        INSERT academic.AcademicPeriods(Id,OrganizationId,Title,StartDate,EndDate,Status,CreatedAtUtc) VALUES (@p,@o,'Step12','2026-03-01','2026-08-01',1,@t);
        INSERT academic.Courses(Id,OrganizationId,Title,Status,CreatedAtUtc) VALUES (@c,@o,'Step12',1,@t);
        INSERT academic.Classes(Id,OrganizationId,AcademicPeriodId,CourseId,Title,Capacity,Status,CreatedAtUtc) VALUES (@cl,@o,@p,@c,'Step12',15,1,@t);
        INSERT assessment.Assignments(Id,OrganizationId,ClassId,CreatedByMembershipId,CurrentVersionNumber,Status,CreatedAtUtc,UpdatedAtUtc) VALUES (@a,@o,@cl,@m,1,1,@t,@t);
        INSERT assessment.AssignmentVersions(Id,OrganizationId,ClassId,AssignmentId,VersionNumber,Title,Description,DueAtUtc,AllowLateSubmission,MaxAttempts,CreatedByMembershipId,CreatedAtUtc) VALUES(NEWID(),@o,@cl,@a,1,'Step12-preserved','Synthetic',DATEADD(day,10,@t),0,1,@m,@t);
        """;
}
