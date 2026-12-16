using System.Diagnostics;
using Microsoft.Data.SqlClient;

namespace MakanApp.IntegrationTests;

internal static class TestPowerShell
{
    internal static string Repository
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "MakanApp.sln")))
                directory = directory.Parent;
            return directory?.FullName ?? throw new DirectoryNotFoundException("ریشهٔ پروژه پیدا نشد.");
        }
    }

    internal static async Task<(int ExitCode, string Output)> RunAsync(string script, string[] arguments,
        TimeSpan limit, string? connection = null, CancellationToken cancellation = default)
    {
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "powershell.exe" : "pwsh")
        {
            WorkingDirectory = Repository, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var item in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-File", script }.Concat(arguments))
            start.ArgumentList.Add(item);

        start.Environment["MAKAN_TEST_RECOVERY_MODULE"] = Path.Combine(Repository, "tools", "production", "recovery", "MakanRecovery.psm1");
        start.Environment.Remove("MAKAN_RECOVERY_CONNECTION");
        start.Environment.Remove("UNSET_RECOVERY_TEST_ONLY");
        start.Environment.Remove("MAKAN_TEST_SQLSERVER_PASSWORD");
        start.Environment.Remove("ConnectionStrings__MakanDatabase");
        if (connection != null)
        {
            var sql = new SqlConnectionStringBuilder(connection);
            IsolatedTestSql.RequireTarget(sql);
            // هر دو نسخهٔ PowerShell از System.Data.SqlClient استفاده می‌کنند.
            // نام‌های سازگار را صریح می‌سازیم تا متن رمز با Replace تغییر نکند.
            var compatible = new System.Data.Common.DbConnectionStringBuilder
            {
                ["Data Source"] = sql.DataSource,
                ["Initial Catalog"] = sql.InitialCatalog,
                ["Integrated Security"] = sql.IntegratedSecurity,
                ["Connect Timeout"] = sql.ConnectTimeout,
                ["TrustServerCertificate"] = sql.TrustServerCertificate,
                ["Persist Security Info"] = false,
                ["Pooling"] = false
            };
            // LocalDB همان مسیر محلیِ قبلی با Windows Authentication است.
            // اجبار TLS روی Shared Memory در System.Data.SqlClient خطای ۲۰ می‌دهد.
            // روی TCP ایزوله، رمزنگاری همواره الزامی است.
            if (!sql.DataSource.Equals(IsolatedTestSql.LocalDb, StringComparison.OrdinalIgnoreCase))
                compatible["Encrypt"] = true;
            if (!sql.IntegratedSecurity)
            {
                compatible["User ID"] = sql.UserID;
                compatible["Password"] = sql.Password;
            }
            start.Environment["MAKAN_RECOVERY_CONNECTION"] = compatible.ConnectionString;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(limit);
        cancellation.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new InvalidOperationException("POWERSHELL_START_FAILED");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(deadline.Token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            await Task.WhenAll(stdout, stderr);
            throw;
        }
        var output = (await stdout) + (await stderr);
        if (connection != null)
        {
            var password = new SqlConnectionStringBuilder(connection).Password;
            if (output.Contains("Password=", StringComparison.OrdinalIgnoreCase) ||
                output.Contains("Data Source=", StringComparison.OrdinalIgnoreCase) ||
                (password.Length > 0 && output.Contains(password, StringComparison.Ordinal)))
                throw new InvalidOperationException("RECOVERY_OUTPUT_REDACTED");
        }
        return (process.ExitCode, output);
    }

    internal static async Task<string> ExportAsync(string from, string to, string directory)
    {
        var path = Path.Combine(Repository, ".artifacts", directory, Guid.NewGuid().ToString("N"), "migration-safe.sql");
        var result = await RunAsync(Path.Combine(Repository, "tools", "production", "export-migration-sql.ps1"),
            ["-OutputPath", path, "-FromMigration", from, "-ToMigration", to, "-Configuration",
#if DEBUG
             "Debug",
#else
             "Release",
#endif
             "-NoBuild"], TimeSpan.FromMinutes(2));
        Xunit.Assert.Equal(0, result.ExitCode);
        return path;
    }
}
