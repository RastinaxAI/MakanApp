using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace MakanApp.IntegrationTests;

// هیچ اتصال برنامه یا تنظیمات محیط انتشار ورودی این سازنده نیست.
internal static class IsolatedTestSql
{
    internal const string LocalDb = @"(localdb)\MSSQLLocalDB";
    private static readonly Lazy<SqlConnectionStringBuilder> Target = new(CreateTarget);

    internal static SqlConnectionStringBuilder ForDatabase(string database, bool pooling = true, bool mars = false)
    {
        ValidateName(database);
        return new SqlConnectionStringBuilder(Target.Value.ConnectionString)
        {
            InitialCatalog = database,
            Pooling = pooling,
            MultipleActiveResultSets = mars
        };
    }

    internal static SqlConnectionStringBuilder Observer(SqlConnection blocker)
    {
        if (blocker.State != System.Data.ConnectionState.Open)
            throw new InvalidOperationException("اتصال مبنا باید باز باشد.");
        // از اتصال باز فقط مقصد واقعی را می‌خوانیم. اطلاعات ورود متعلق به سازندهٔ اولیه است.
        var settings = ForDatabase(blocker.Database, pooling: false);
        if (!blocker.DataSource.Equals(settings.DataSource, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("سرور ناظر با اتصال مبنا تطبیق ندارد.");
        settings.ConnectTimeout = 5;
        settings.Enlist = false;
        return settings;
    }

    internal static void ValidateName(string database)
    {
        if (!Regex.IsMatch(database, @"\AMakanApp_[A-Za-z0-9_]+_[a-f0-9]{32}\z", RegexOptions.CultureInvariant) ||
            database.Length > 128)
            throw new InvalidOperationException("فقط پایگاه موقت با شناسهٔ تصادفی مجاز است.");
    }

    internal static void RequireTarget(SqlConnectionStringBuilder candidate)
    {
        ValidateName(candidate.InitialCatalog);
        var target = Target.Value;
        if (!candidate.DataSource.Equals(target.DataSource, StringComparison.OrdinalIgnoreCase) ||
            candidate.IntegratedSecurity != target.IntegratedSecurity ||
            candidate.UserID != target.UserID || candidate.AttachDBFilename.Length != 0 ||
            candidate.FailoverPartner.Length != 0)
            throw new InvalidOperationException("مقصد آزمایش با نمونهٔ ایزوله یکسان نیست.");
    }

    internal static string Loopback(string port)
    {
        if (!ushort.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
            number < 1024 || number == 1433)
            throw new InvalidOperationException("پورت اختصاصی کانتینر آزمون نامعتبر است.");
        return $"tcp:127.0.0.1,{number}";
    }

    private static SqlConnectionStringBuilder CreateTarget()
    {
        var port = Environment.GetEnvironmentVariable("MAKAN_TEST_SQLSERVER_PORT");
        var user = Environment.GetEnvironmentVariable("MAKAN_TEST_SQLSERVER_USER");
        var password = Environment.GetEnvironmentVariable("MAKAN_TEST_SQLSERVER_PASSWORD");
        if (port is null && user is null && password is null)
        {
            if (!OperatingSystem.IsWindows())
                throw new InvalidOperationException("برای اجرای غیر ویندوز، نمونهٔ محلی اختصاصی SQL Server 2022 لازم است.");
            return new() { DataSource = LocalDb, IntegratedSecurity = true, TrustServerCertificate = true };
        }

        if (port is null || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("تنظیمات پایگاه مستقل آزمایش ناقص است.");

        var sql = new SqlConnectionStringBuilder
        {
            DataSource = Loopback(port), InitialCatalog = "master", UserID = user, Password = password,
            Encrypt = true, TrustServerCertificate = true, Pooling = false, ConnectTimeout = 10
        };
        // پیش از ساخت هر پایگاه، هویت و نسخهٔ نمونهٔ محلی اختصاصی بررسی می‌شود.
        using var connection = new SqlConnection(sql.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT CASE WHEN CONVERT(int, SERVERPROPERTY('ProductMajorVersion')) = 16
                AND CONVERT(nvarchar(128), SERVERPROPERTY('MachineName')) = N'makan-test-sql'
                AND NOT EXISTS (SELECT 1 FROM sys.databases WHERE database_id > 4
                                AND name NOT LIKE N'MakanApp[_]%[_]%' )
                AND DB_ID(N'MakanApp') IS NULL AND DB_ID(N'MakanApp_Test') IS NULL
                THEN 1 ELSE 0 END
            """;
        if (command.ExecuteScalar() is not 1)
            throw new InvalidOperationException("نسخه یا هویت نمونهٔ SQL Server آزمایش تأیید نشد.");
        return sql;
    }
}
