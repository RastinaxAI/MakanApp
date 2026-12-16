using MakanApp.Application.Identity;
using MakanApp.Application.Ai;
using MakanApp.Application.Commerce;
using MakanApp.Application.Messaging;
using MakanApp.Application.Notification;
using MakanApp.Application.Platform;
using MakanApp.Application.Storage;
using MakanApp.Api.Realtime;
using MakanApp.Domain.Identity;
using MakanApp.Infrastructure.Identity;
using MakanApp.Infrastructure.Messaging;
using MakanApp.Infrastructure.Persistence;
using MakanApp.Infrastructure.Reports.Exports;
using MakanApp.Infrastructure.Outbox;
using MakanApp.Infrastructure.Notification;
using MakanApp.Infrastructure.Observability;
using MakanApp.Infrastructure.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MakanAppWebApplicationFactory :
    WebApplicationFactory<Program>,
    IAsyncLifetime
{
    private const string ConnectionStringEnvironmentVariable =
        "ConnectionStrings__MakanDatabase";

    public string DatabaseName { get; } = $"MakanApp_Integration_{Guid.NewGuid():N}";
    private string _instanceConnectionString;
    private OwnedTestDatabase? _database;
    private string? _recoverySecurityKey;

    private readonly string? _originalConnectionString =
        Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
    private readonly string? _originalOtpEnabled = Environment.GetEnvironmentVariable("Otp__Enabled");
    private readonly string? _originalAllowMock = Environment.GetEnvironmentVariable("Otp__AllowMockAuthentication");

    public string StorageRootPath { get; } = Path.Combine(
        Path.GetTempPath(),
        "MakanApp-StorageTests",
        Guid.NewGuid().ToString("N"));

    public ControllableTimeProvider Clock { get; } = new();
    public RealtimeTestDiagnostics RealtimeDiagnostics { get; } = new();
    public OtpProviderTestControl OtpProvider =>
        Services.GetRequiredService<OtpProviderTestControl>();
    public NotificationDeliveryProviderTestControl NotificationDeliveryProvider =>
        Services.GetRequiredService<NotificationDeliveryProviderTestControl>();
    public PaymentGatewayTestControl PaymentGateway =>
        Services.GetRequiredService<PaymentGatewayTestControl>();
    public SensitiveLogTestControl SensitiveLogs =>
        Services.GetRequiredService<SensitiveLogTestControl>();
    public ContentSafetyProviderTestControl ContentSafetyProvider =>
        Services.GetRequiredService<ContentSafetyProviderTestControl>();
    public AiServiceTestControl AiService =>
        Services.GetRequiredService<AiServiceTestControl>();

    public MakanAppWebApplicationFactory()
    {
        // suite موجود رفتار واقعی OTP را می‌سنجد؛ Mock فقط در میزبان اختصاصی تست فعال می‌شود.
        Environment.SetEnvironmentVariable("Otp__Enabled", "true");
        Environment.SetEnvironmentVariable("Otp__AllowMockAuthentication", "false");
        _instanceConnectionString = IsolatedTestSql.ForDatabase(DatabaseName, mars: true).ConnectionString;
        Environment.SetEnvironmentVariable(ConnectionStringEnvironmentVariable, _instanceConnectionString);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:MakanDatabase", _instanceConnectionString);
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MakanDatabase"] = _instanceConnectionString,
                ["Sms:Provider"] = "Development",
                // مجموعهٔ تاریخی، قرارداد Commercial را صریحاً نگه می‌دارد؛ تست نامحدود override مستقل دارد.
                ["AiUsage:Mode"] = "Commercial",
                ["Commerce:EnforcementEnabled"] = "true",
                ["AccountDeletion:ExecutionEnabled"] = _accountDeletionProbe ? "true" : "false",
                ["AccountDeletion:GracePeriodHours"] = _accountDeletionProbe ? "0" : null,
                ["Identity:Otp:MaxRequestsPerWindow"] = "5",
                ["Identity:Session:AccessLifetimeSeconds"] = "86400",
                ["Identity:Session:RefreshLifetimeSeconds"] = "2592000",
                ["Storage:RootPath"] = StorageRootPath,
                ["Storage:MaxFileSizeBytes"] = "1024",
                ["Storage:UnattachedLifetimeHours"] = "1",
                ["Storage:AllowedContentTypes:0"] = "text/plain",
                ["Storage:AllowedContentTypes:1"] = "application/pdf",
                ["Storage:AllowedContentTypes:2"] = "image/png",
                ["Storage:AllowedContentTypes:3"] = "video/mp4",
                ["Storage:AllowedContentTypes:4"] = "audio/mpeg",
                ["Storage:AllowedContentTypes:5"] = "image/jpeg"
            });
            if (_recoverySecurityKey is not null)
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Identity:SecurityKey"] = _recoverySecurityKey
                });
            }
        });
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<RealtimeBoundaryGate>();
            services.AddHttpContextAccessor();
            services.AddSingleton<MessagingPerformanceMetrics>();
            var deletionDispatcher = services.FirstOrDefault(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AccountDeletionDispatcher));
            if (deletionDispatcher is not null) services.Remove(deletionDispatcher);
            services.AddDbContext<MakanDbContext>((provider, options) =>
                options.UseSqlServer(_instanceConnectionString)
                    .AddInterceptors(provider.GetRequiredService<RealtimeBoundaryGate>(),
                        new RealtimeSqlDiagnostics(RealtimeDiagnostics), provider.GetRequiredService<MessagingPerformanceMetrics>()));
            // فقط drill صریح Ring دیسکی مستقل دارد؛ fixture معمولی ring شخصی توسعه‌دهنده را لمس نمی‌کند.
            if (_recoveryDataProtectionRoot is null)
                services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            else
            {
                services.RemoveAll<IDataProtectionProvider>();
                services.AddDataProtection().SetApplicationName("MakanApp.RecoveryDrill")
                    .PersistKeysToFileSystem(new DirectoryInfo(_recoveryDataProtectionRoot));
            }
            var operationalMetricsPublisher = services.FirstOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType == typeof(OperationalMetricsPublisher));
            if (operationalMetricsPublisher is not null) services.Remove(operationalMetricsPublisher);
            var terminalCleanupDispatcher = services.FirstOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType == typeof(TerminalFileCleanupDispatcher));
            if (terminalCleanupDispatcher is not null) services.Remove(terminalCleanupDispatcher);
            var examDeadlineDispatcher = services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                descriptor.ImplementationType == typeof(MakanApp.Infrastructure.Assessment.ExamDeadlineDispatcher));
            if (examDeadlineDispatcher is not null) services.Remove(examDeadlineDispatcher);
            services.AddSingleton<MessagingEphemeralTestControl>();
            services.RemoveAll<IMessagingEphemeralNotifier>();
            services.AddScoped<IMessagingEphemeralNotifier>(provider => new RecordingMessagingEphemeralNotifier(
                provider.GetRequiredService<SignalRMessagingEphemeralNotifier>(), provider.GetRequiredService<MessagingEphemeralTestControl>()));
            var ephemeralDispatcher = services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                descriptor.ImplementationType == typeof(MessagingEphemeralDispatcher));
            if (ephemeralDispatcher is not null) services.Remove(ephemeralDispatcher);
            var scheduledDispatcher = services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                descriptor.ImplementationType == typeof(ScheduledMessageDispatcher));
            if (scheduledDispatcher is not null) services.Remove(scheduledDispatcher);
            var reportDispatcher = services.FirstOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService) &&
                descriptor.ImplementationType == typeof(ReportExportDispatcher));
            if (reportDispatcher is not null)
            {
                services.Remove(reportDispatcher);
            }

            var outboxDispatcher = services.FirstOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService) &&
                descriptor.ImplementationType == typeof(OutboxDispatcher));
            if (outboxDispatcher is not null)
            {
                services.Remove(outboxDispatcher);
            }

            var notificationDeliveryDispatcher = services.FirstOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService) &&
                descriptor.ImplementationType == typeof(NotificationDeliveryDispatcher));
            if (notificationDeliveryDispatcher is not null)
            {
                services.Remove(notificationDeliveryDispatcher);
            }

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<SessionOptions>();
            services.AddSingleton(new SessionOptions
            {
                AccessLifetime = TimeSpan.FromDays(1),
                RefreshLifetime = TimeSpan.FromDays(30),
                MaximumDeviceNameLength = 100
            });
            services.RemoveAll<StorageOptions>();
            services.AddSingleton(new StorageOptions
            {
                RootPath = StorageRootPath,
                MaxFileSizeBytes = 1024,
                UnattachedLifetime = TimeSpan.FromHours(1),
                AllowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "text/plain",
                    "application/pdf",
                    "image/png",
                    "image/jpeg",
                    "video/mp4",
                    "audio/mpeg"
                }
            });
            services.AddSingleton<StorageFailureSwitch>();
            services.AddSingleton(RealtimeDiagnostics);
            services.AddSingleton<RealtimeFailureSwitch>();
            services.AddSingleton<OtpProviderTestControl>();
            services.AddSingleton<NotificationDeliveryProviderTestControl>();
            services.AddSingleton<PaymentGatewayTestControl>();
            services.AddSingleton<SensitiveLogTestControl>();
            services.AddSingleton<ContentSafetyProviderTestControl>();
            services.AddSingleton<AiServiceTestControl>();
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider, RecordingTestLoggerProvider>();
            services.RemoveAll<DevelopmentOtpStore>();
            services.RemoveAll<DevelopmentOtpProvider>();
            services.AddSingleton<DevelopmentOtpStore>();
            services.AddSingleton<DevelopmentOtpProvider>();
            services.RemoveAll<IOtpDeliveryProvider>();
            services.AddSingleton<IOtpDeliveryProvider, FaultInjectingOtpDeliveryProvider>();
            // فقط میزبان تست، تحویل واقعی را با provider قابل‌کنترل جایگزین می‌کند؛ SMS واقعی نداریم.
            services.AddKeyedSingleton<IOtpDeliveryProvider>(PhoneChangeService.RealDeliveryKey,
                (sp, _) => sp.GetRequiredService<IOtpDeliveryProvider>());
            services.RemoveAll<IPushNotificationProvider>();
            services.AddSingleton<IPushNotificationProvider, RecordingPushNotificationProvider>();
            services.RemoveAll<INotificationSmsProvider>();
            services.AddSingleton<INotificationSmsProvider, RecordingNotificationSmsProvider>();
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway, RecordingPaymentGateway>();
            services.RemoveAll<IContentSafetyProvider>();
            services.AddSingleton<IContentSafetyProvider, RecordingContentSafetyProvider>();
            services.RemoveAll<IAiServiceClient>();
            services.AddSingleton<IAiServiceClient, RecordingAiServiceClient>();
            services.RemoveAll<IAiRuntimeAvailability>();
            services.AddSingleton<IAiRuntimeAvailability, TestAiRuntimeAvailability>();
            services.RemoveAll<NotificationDeliveryOptions>();
            services.RemoveAll<PushDeviceOptions>();
            services.AddSingleton(new PushDeviceOptions { AllowedWebPushHosts = ["push.example.test"] });
            services.AddSingleton(new NotificationDeliveryOptions
            {
                BatchSize = 50,
                ClaimLease = TimeSpan.FromSeconds(1),
                IdlePollingInterval = TimeSpan.FromMilliseconds(10),
                InitialRetryDelay = TimeSpan.FromSeconds(1),
                MaximumRetryDelay = TimeSpan.FromSeconds(5),
                ProviderTimeout = TimeSpan.FromMilliseconds(100),
                MaximumAttempts = 3
            });
            services.RemoveAll<IMessagingRealtimeNotifier>();
            services.AddScoped<IMessagingRealtimeNotifier>(serviceProvider =>
                new FaultInjectingMessagingRealtimeNotifier(
                    serviceProvider.GetRequiredService<SignalRMessagingRealtimeNotifier>(),
                    serviceProvider.GetRequiredService<RealtimeFailureSwitch>()));
            services.RemoveAll<IFileStorage>();
            services.AddSingleton<IFileStorage>(serviceProvider =>
                new FaultInjectingFileStorage(
                    serviceProvider.GetRequiredService<LocalFileStorage>(),
                    serviceProvider.GetRequiredService<StorageFailureSwitch>()));
            if (_recoverySecurityKey is not null)
            {
                services.RemoveAll<IIdentitySecurity>();
                services.AddSingleton<IIdentitySecurity>(new IdentityCryptography(
                    System.Text.Encoding.UTF8.GetBytes(_recoverySecurityKey)));
                services.RemoveAll<IHostedService>();
            }
        });
    }

    public sealed class ControllableTimeProvider : TimeProvider
    {
        private readonly object _sync = new();
        private DateTimeOffset? _utcNow;

        public override DateTimeOffset GetUtcNow()
        {
            lock (_sync)
            {
                return _utcNow ?? DateTimeOffset.UtcNow;
            }
        }

        public void SetUtcNow(DateTime utcNow)
        {
            if (utcNow.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException("زمان تست باید UTC باشد.", nameof(utcNow));
            }

            lock (_sync)
            {
                _utcNow = new DateTimeOffset(utcNow);
            }
        }

        public void UseSystemTime()
        {
            lock (_sync)
            {
                _utcNow = null;
            }
        }
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        // در .NET 10، Worker هم‌زمان با Start اجرا می‌شود؛ Schema تست باید قبل از Host آماده باشد.
        await using var schema = CreateIsolatedSchemaContext();
        // ابتدا ساخت انحصاری؛ در صورت برخورد نام هرگز پایگاه موجود حذف نمی‌شود.
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        _database = new OwnedTestDatabase(new SqlConnectionStringBuilder(_instanceConnectionString));
        await _database.InitializeAsync(InitializeHostAsync, deadline.Token);

        async Task InitializeHostAsync()
        {
            await schema.Database.MigrateAsync(deadline.Token);
            // Host پس از آماده‌شدن Schema و پیش از بازگشت از Initialize ساخته می‌شود تا به تنظیمات همان fixture بسته بماند.
            await using var scope = Services.CreateAsyncScope();
            var configured = new SqlConnectionStringBuilder(scope.ServiceProvider.GetRequiredService<MakanDbContext>().Database.GetConnectionString());
            var expected = new SqlConnectionStringBuilder(_instanceConnectionString);
            if (!configured.DataSource.Equals(expected.DataSource, StringComparison.OrdinalIgnoreCase) ||
                !configured.InitialCatalog.Equals(expected.InitialCatalog, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("اتصال Host باید دقیقاً به دیتابیس مستقل همین fixture تعلق داشته باشد.");
        }
    }

    private MakanDbContext CreateIsolatedSchemaContext()
    {
        var connection = new SqlConnectionStringBuilder(_instanceConnectionString);
        var isolated = connection.InitialCatalog == DatabaseName ||
            System.Text.RegularExpressions.Regex.IsMatch(connection.InitialCatalog,
                "^MakanApp_(DevelopmentTestUsers_[a-f0-9]{32}|KnowledgeProbe_[a-f0-9]{32}|DeletionProbe_[a-f0-9]{32}|Recovery_[A-Za-z0-9_]{8,80})\\z");
        IsolatedTestSql.RequireTarget(connection);
        if (!isolated)
            throw new InvalidOperationException("عملیات Schema فقط در پایگاه مستقل تست مجاز است.");
        return new MakanDbContext(new DbContextOptionsBuilder<MakanDbContext>().UseSqlServer(connection.ConnectionString).Options);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        try
        {
            // ابتدا Workerها متوقف می‌شوند؛ حذف پایگاه موقت نباید با Query پس‌زمینه رقابت کند.
            if (_database is null) await DisposeAsync();
            else
            {
                await OwnedTestDatabase.WithCleanupOnFailureAsync(async () => await DisposeAsync(), _database.DisposeAsync);
                await _database.DisposeAsync();
            }
        }
        finally
        {
            try
            {
                DeleteStorageRoot();
            }
            finally
            {
                Environment.SetEnvironmentVariable(
                    ConnectionStringEnvironmentVariable,
                    _originalConnectionString);
                Environment.SetEnvironmentVariable("Otp__Enabled", _originalOtpEnabled);
                Environment.SetEnvironmentVariable("Otp__AllowMockAuthentication", _originalAllowMock);
            }
        }
    }

    private void DeleteStorageRoot()
    {
        var expectedParent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "MakanApp-StorageTests"))
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var resolvedRoot = Path.GetFullPath(StorageRootPath);
        if (resolvedRoot.StartsWith(expectedParent, StringComparison.OrdinalIgnoreCase) &&
            Directory.Exists(resolvedRoot))
        {
            Directory.Delete(resolvedRoot, true);
        }
    }

    public string GetLatestOtpCode(string phoneNumber)
    {
        if (!PhoneNumberNormalizer.TryNormalize(phoneNumber, out var normalizedPhoneNumber))
        {
            throw new ArgumentException("شماره تست OTP معتبر نیست.", nameof(phoneNumber));
        }

        return OtpProvider.GetLatestCode(normalizedPhoneNumber);
    }

    public async Task ExpireChallengeAsync(Guid challengeId)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var expiredAtUtc = DateTime.UtcNow.AddMinutes(-1);
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [identity].[OtpChallenges] SET [ExpiresAtUtc] = {expiredAtUtc} WHERE [Id] = {challengeId}");
    }

    public async Task<int> CountOtpChallengesAsync(string normalizedPhoneNumber)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        return await dbContext.OtpChallenges.CountAsync(
            challenge => challenge.NormalizedPhoneNumber == normalizedPhoneNumber);
    }

    public async Task<bool> IsChallengeProtectedWithCodeAsync(
        Guid challengeId,
        string code)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var security = scope.ServiceProvider.GetRequiredService<IIdentitySecurity>();
        var challenge = await dbContext.OtpChallenges
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == challengeId);
        return challenge.CodeHash.SequenceEqual(security.HashOtp(code, challenge.Salt));
    }

    public async Task<int> CountUsersForPhoneAsync(string normalizedPhoneNumber)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        return await dbContext.UserCredentials.CountAsync(
            credential => credential.Kind == CredentialKind.MobilePhone &&
                          credential.NormalizedIdentifier == normalizedPhoneNumber);
    }

    public async Task<bool> IsSessionRevokedAsync(string rawToken)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MakanDbContext>();
        var security = scope.ServiceProvider.GetRequiredService<IIdentitySecurity>();
        var tokenHash = security.HashSessionToken(rawToken);
        var session = await dbContext.UserSessions.SingleAsync(
            candidate => candidate.TokenHash.SequenceEqual(tokenHash));
        return session.RevokedAtUtc.HasValue;
    }
}
