using System.Diagnostics;
using System.Text.Json;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task OfficialSpacesMaintenanceDefaultsToReadOnlyAndRejectsUnapprovedApplyBeforeAnyWrite()
    {
        using var scenario = await CreateOfficialScenarioAsync(false);
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var connection = db.Database.GetConnectionString()!;
        var before = await Counts();
        var dry = await Run("--organization-id", scenario.OrganizationId.ToString());
        Assert.Equal(0, dry.ExitCode);
        using (var document = JsonDocument.Parse(dry.Output))
        {
            Assert.Equal("DryRun", document.RootElement.GetProperty("mode").GetString());
            Assert.True(document.RootElement.GetProperty("wouldCreate").GetInt32() > 0);
        }
        Assert.Equal(before, await Counts());
        var missingApproval = await Run("--apply", "--organization-id", scenario.OrganizationId.ToString());
        Assert.NotEqual(0, missingApproval.ExitCode); Assert.Equal(before, await Counts());
        var wrongApproval = await Run("--apply", "--organization-id", scenario.OrganizationId.ToString(), "--approved-plan-sha256", new string('0', 64));
        Assert.NotEqual(0, wrongApproval.ExitCode); Assert.Equal(before, await Counts());
        var contradictory = await Run("--apply", "--dry-run", "--organization-id", scenario.OrganizationId.ToString(), "--approved-plan-sha256", new string('0', 64));
        Assert.NotEqual(0, contradictory.ExitCode); Assert.Equal(before, await Counts());
        using var approved = JsonDocument.Parse(dry.Output);
        var apply = await Run("--apply", "--organization-id", scenario.OrganizationId.ToString(), "--approved-plan-sha256",
            approved.RootElement.GetProperty("planSha256").GetString()!);
        Assert.Equal(0, apply.ExitCode);
        var repaired = await Counts(); Assert.Equal(4, repaired.Conversations - before.Conversations);
        Assert.Equal(before.Publications, repaired.Publications);
        var rerun = await Run("--organization-id", scenario.OrganizationId.ToString());
        Assert.Equal(0, rerun.ExitCode);
        using var current = JsonDocument.Parse(rerun.Output);
        Assert.Equal(0, current.RootElement.GetProperty("wouldCreate").GetInt32());
        var repeat = await Run("--apply", "--organization-id", scenario.OrganizationId.ToString(), "--approved-plan-sha256",
            current.RootElement.GetProperty("planSha256").GetString()!);
        Assert.Equal(0, repeat.ExitCode); Assert.Equal(repaired, await Counts());

        async Task<(int Provisions, int Conversations, int Publications)> Counts() => (
            await db.OfficialSpaceProvisions.CountAsync(p => p.OrganizationId == scenario.OrganizationId),
            await db.Conversations.CountAsync(c => c.OrganizationId == scenario.OrganizationId),
            await db.AcademicActivityPublications.CountAsync(p => p.OrganizationId == scenario.OrganizationId));

        async Task<(int ExitCode, string Output)> Run(params string[] arguments)
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(root.FullName, "MakanApp.sln"))) root = root.Parent ?? throw new InvalidOperationException();
            var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
            var tool = Path.Combine(root.FullName, "tools", "organization", "MakanApp.OfficialSpacesMaintenance", "bin", configuration, "net10.0", "MakanApp.OfficialSpacesMaintenance.dll");
            Assert.True(File.Exists(tool));
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(tool); foreach (var argument in arguments) start.ArgumentList.Add(argument);
            // فقط connection متعلق به fixture ایزوله به فرایند فرزند داده می‌شود؛ هیچ مقدار محرمانه‌ای چاپ نمی‌شود.
            start.Environment["ConnectionStrings__MakanDatabase"] = connection;
            start.Environment["MAKAN_MAINTENANCE_TIMINGS"] = "1";
            using var process = Process.Start(start) ?? throw new InvalidOperationException();
            var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
            using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                await process.WaitForExitAsync(budget.Token);
            }
            catch (OperationCanceledException exception) when (budget.IsCancellationRequested)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                // فقط نشانگرهای مجاز ابزار وارد گزارش شکست می‌شوند.
                var stages = (await stderr).Split('\n').Select(line => line.Trim())
                    .Where(line => System.Text.RegularExpressions.Regex.IsMatch(line,
                        @"^MAINTENANCE_STAGE (main|context|migrations-read|plan-read|report-written) [0-9]+$"));
                throw new TimeoutException($"MAINTENANCE_TIMEOUT cpuMs={process.TotalProcessorTime.TotalMilliseconds:F0} stages={string.Join(",", stages)}", exception);
            }
            finally
            {
                if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            }
            _ = await stderr;
            return (process.ExitCode, await stdout);
        }
    }
}
