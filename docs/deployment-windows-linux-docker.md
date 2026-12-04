# راهنمای استقرار MakanApp در Windows، Linux و Docker

بازبینی `2026-11-26` از `source@f8178a47de94eae0ec2431adebcb9256a9789786`.

## مبنای جاری انتشار و تنظیمات

قرارداد این نسخه۴۹۸ عملیات/۴۴۲ مسیر/۷۹۶ schema و مدل۱۵۳ جدول/۷۸ Migration دارد؛ آخرین `20261122085930_AddMessagingMediaReviews`. مدل طراحی و Build موفق، applied schema یا بستهٔ نصب‌شدهٔ سرور نیست. Manifestهای بستهٔ قبلی تاریخچه‌اند؛ برای این Source باید artifact/SQL تازه ساخته و hash مقصد با همان بسته کنترل شود.

| تنظیم | سیاست این انتشار |
|---|---|
| Commerce:EnforcementEnabled | false؛ کنترل مالی قابلیت عادی خاموش، ACL/ظرفیت آموزشی و Safety محفوظ |
| AiUsage:Mode | Unmetered؛ OperationId و Unknown/Retry و ACL منابع پابرجا |
| Payments:Provider | Unavailable؛ Zibal/Store/Paid Provisioning در Runtime Deferred |
| AiService:Enabled / AiKnowledge:Enabled | تابع override محیط؛ base=false. شاهد Test محلی تاریخ‌دار است و وضعیت IIS مقصد را اثبات نمی‌کند |
| AiService:UseServiceAuthentication / AiKnowledge:UseServiceAuthentication | false طبق سیاست جاری؛ User Bearer به upstream منتقل نمی‌شود |
| Features:PersonalClass:AssignmentsEnabled / ExamsEnabled | false؛ Open Access این gateهای مستقل را باز نمی‌کند |
| AccountDeletion:ExecutionEnabled / Storage:TerminalCleanup:Enabled | execution/cleanup پیش‌فرض خاموش؛ بدون سیاست مصوب روشن نشوند |

تنظیم مؤثر پس از JSON و environment override کنترل شود؛ نبود Commerce:EnforcementEnabled در Options برابرtrue است. Secret، ConnectionString و کلید خصوصی در سند یا Git درج نشود. فایل‌های خصوصی محیط را با example یا فایل محیط دیگر جایگزین نکنید.

### Smoke پس از نصب مجاز

1. Environment، Source/Artifact hash، EF history، Health/live/ready و نسخهٔ قرارداد مقصد ثبت شود؛ startup Migration خودکار ندارد.
2. OTP mode، Bearer/refresh، CORS و مجوز منفی منابع؛ false بودن Enforcement و عدم قفل UI از Quota قدیمی کنترل شود.
3. AI معمولی و SSE: header Bearer، عدم buffer پاسخ در Proxy، flush واقعی delta، cancellation و done/error؛ HTTP200 تنها کافی نیست. RAG فقط غیرجریانی و ACL Source جاری است. timeout را برای پنهان‌کردن خطا افزایش ندهید.
4. فایل: Upload→Ready، PendingReview، تصمیم انسانی مجاز، Send/Retry و دریافت بایت با ACL جاری. Approval خودکار یا Resolve به‌جای تصمیم صریح مجاز نیست. Migration AddMessagingMediaReviews قبل binary وابسته اعمال شود.
5. تکلیف Published: Policy با دو RowVersion،412 کهنه،409 مهلت و حفظ Draft/FileAssetId؛ code خطا و X-Correlation-ID/Retry-After از Proxy عبور کنند.
6. Replay، restart و Data Protection ring پایدار، Worker recovery و Backup/Restore هدف مستقل بررسی شوند؛ مقادیر خصوصی در log نریزند.

این به‌روزرسانی هیچ Publish/Deploy، تماس Provider یا SQL سرور اجرا نمی‌کند. پذیرش Backend مقصد با اجرای تست ایزوله یکی نیست.


## ملاحظات پایدار Realtime و پیوست پاسخ

Data Protection استاندارد host اکنون برای cursor حساب در RealtimeCursorProtector مصرف می‌شود. تداوم cursor پس از restart/redeploy به persistence و دسترسی درست key ring وابسته است؛ Identity:SecurityKey جای آن را نمی‌گیرد. در IIS پروفایل/هویت App Pool و مسیر امن کلیدها، و در Linux/Docker مکان پایدار خارج از filesystem موقت container بررسی شوند. کد AddDataProtection پیش‌فرض دارد و setting خصوصی تازه‌ای برای محل ring یا ApplicationName اضافه نشده است؛ متغیر ساختگی Security:DataProtection نسازید. از دست‌رفتن کلید یا context/epoch ناسازگار،409 REALTIME_RESYNC_REQUIRED و Snapshot تازه می‌خواهد؛ readiness این تداوم را probe نمی‌کند. این مصرف جدید، بازگشت MFA/Step-Up نیست. چند replica/backplane و اشتراک کلیدها هنوز gate مستقل‌اند. [Runbook Realtime](operations/REALTIME_RUNBOOK_FA.md).

Outbox عمومی اکنون invalidation را پس از Commit و بیرون transaction ارسال می‌کند؛ crash می‌تواند همان EventId را تکرار کند. replay به Outboxهای موجود تکیه دارد؛ processed بودن مجوز purge نیست. bootstrap پیش از Snapshot، قطع/وصل و replay همان cursor، ContextRevision، صفحهٔ خالی با HasMore=true و RetryAfterMilliseconds و خطای503 با حفظ cursor در smoke هدف بررسی شوند. cursor/credential/payload در log نباشند.

در انتشار جاری `Commerce:EnforcementEnabled=false` است؛ ثبت قرارداد Admin یا وجود دوره/Grace به‌تنهایی gate مالی قابلیت عادی را فعال نمی‌کند. Summary باید خاموشی Enforcement را نشان دهد؛ ACL، ظرفیت واقعی آموزشی و Safety مستقل بررسی شوند. مدل دوره، رزرو و سوابق مالی محفوظ است؛ فعال‌سازی Enforcement، gateway یا قرارداد واقعی نیازمند تصمیم مستقل است.

DB و Storage پیوست آزمون، تکلیف، Lesson و Photo با هم backup/restore شوند. AnswerRevision تاریخی و فایل Retained با Detach حذف فیزیکی نمی‌شوند؛ Parent/Guardian و Teacher لغوشده grant raw attachment ندارند. MediaReview انسانی در Moderation موجود است؛ Pending/Rejected همچنان تحویل ندارد. [پیوست آموزشی](product/ACADEMIC_ANSWER_ATTACHMENTS_IMPLEMENTATION_FA.md) و [اشتراک](product/SUBSCRIPTION_FRONTEND_HANDOFF_FA.md).

این سند روش استقرار backend فعلی MakanApp و تأمین امن تنظیمات محرمانه را توضیح می‌دهد. مثال‌ها برای `.NET 10 LTS`، `SQL Server` و provider واقعی `MeliPayamakOtp` نوشته شده‌اند.

در انتشار تاریخی مالک، Production روی HTTP با استثنای صریح انتخاب شده بود؛ appsettings.Staging.json حذف شده. فایل واقعی Production محلی و ignored است و نمونهٔ عمومی .json.example بدون secret نسخه‌بندی می‌شود. دو استثنای Hosting:AllowInsecureHttp و Database:AllowUntrustedServerCertificate فقط با تأیید صریح مالک در فایل خصوصی همان انتشار فعال بودند؛ وضعیت محیط جدید باید جدا بررسی شود؛ پیش‌فرض امن تغییر نکرده است. HTTP، OTP و توکن را رمزگذاری نمی‌کند. این تصمیم gate امن [GAP-02](release/GAP_02_STAGING_CORE_SMOKE_VALIDATION.md) را نمی‌بندد و ابزارهای HTTPS-only را دور نمی‌زند. [مراحل جاری IIS](production/DEPLOYMENT_IIS.md) مبنای Windows است؛ نمونه‌های Linux/Docker حالت امن و مقادیر مختص محیط می‌خواهند.

> هیچ ServiceToken، connection string، password یا Identity:SecurityKey واقعی نباید وارد Git، image، Dockerfile، Compose file یا artifact مشترک شود. فایل خصوصی ignored محلی مجاز، ولی خروجی حاوی آن محرمانه و فقط برای انتقال امن اپراتور است.

## تغییرات جاری که قبل از deploy باید خوانده شوند

| محیط | OTP | بسته و حدود |
|---|---|---|
| Development/Test/Testing | Mock فقط false/true؛ Real برابر true/false | Mock مالکیت شماره را اثبات نمی‌کند؛ داده و secret Production مجاز نیست |
| Production/Staging | فقط true/false | unsafe OTP در startup رد می‌شود؛ تغییر نام محیط درمان خطای Production نیست |

IIS دو profile مستقل `TestIis` و `ProductionIis` دارد. فرمان‌های عمومی Linux/Docker این سند Production واقعی فرض می‌کنند؛ `Otp__Enabled=true` و `Otp__AllowMockAuthentication=false` را در تنظیمات امن همان محیط تأمین کنید. JSON مشترک فعلی false/true است و به‌تنهایی برای Production کافی نیست. templateهای Test/Production هم‌شکل‌اند، نه هم‌مقدار؛ فقط در نبود فایل خصوصی از example استفاده کنید.

`/health/ready` config/SQL/Storage را بررسی می‌کند؛ ring و probe صرفاً MFA حذف شده‌اند؛ Data Protection استاندارد host برای cursor حساب استفاده می‌شود و تداومش مستقل از readiness کنترل می‌شود. Identity key و Storage همان محیط حفظ می‌شوند؛ فایل‌ها/نسخه‌های پشتیبان قدیمی با این سند حذف نمی‌شوند. [تغییر Platform](platform/PLATFORM_AUTHENTICATION_CHANGE_FA.md).

بودجه Host با override اختیاری `Hosting:ShutdownTimeoutSeconds` در بازه ۵..۹۰s و ANCM با `shutdownTimeLimit=120` مستقل‌اند؛ WAS/idle/preload هم روی سرور بررسی می‌شوند. worker داخل host با توقف آن می‌ایستد. نخستین rollout report-export fencing جدید، legacy process را drain/stop می‌خواهد؛ scale-out realtime/Presence تأیید نشده است. [worker recovery](operations/WORKER_RELIABILITY_AND_RECOVERY.md).

`Storage:TerminalCleanup:Enabled=false` را صرفاً برای کامل‌شدن deploy روشن نکنید. grace حقوقی/محصولی پیش‌فرض ندارد؛ فقط bytes محلی Deleted/Rejected بدون reference مشمول‌اند، نه Ready/Pending یا SQL history. [retention](operations/RETENTION_AND_CLEANUP_POLICY.md). metric/trace محلی جای exporter، alert، reboot، load یا restore محیط هدف نیست.

AI/Knowledge با بودجه‌های مصوب و بدون retry خودکار POST اجرا می‌شوند؛ General SSE واقعی و RAG غیرجریانی است. Service Auth دو سرویس در این انتشار false است؛ پذیرش قبلی محلی جای Smoke مقصد نیست. base/private URL، کلید و JWT به frontend ندهید؛ [وضعیت AI](ai-handoff/08_AI_BACKEND_IMPLEMENTATION_STATUS.md).

## 1. تنظیمات الزامی Production

برنامه در Production حداقل به این مقادیر نیاز دارد:

| کلید .NET | کاربرد | محرمانه |
|---|---|---|
| `ConnectionStrings:MakanDatabase` | اتصال runtime به SQL Server | بله |
| `Identity:SecurityKey` | HMAC مربوط به OTP و session؛ پایدار و حداقل ۳۲ بایت UTF-8 | بله |
| `Sms:Provider` | برای ارسال واقعی برابر `MeliPayamakOtp` | خیر |
| `Sms:MeliPayamakOtp:BaseUrl` | برابر `https://console.melipayamak.com` | خیر |
| `Sms:MeliPayamakOtp:ServiceToken` | credential سرویس OTP ملی‌پیامک | بله |
| `Sms:MeliPayamakOtp:TimeoutSeconds` | timeout درخواست؛ مقدار پیشنهادی `10` | خیر |
| `Storage:RootPath` | محل پایدار فایل‌های آپلودشده | بسته به محیط |
| `AllowedHosts` | مقدار غیرخالی لازم؛ wildcard صریح طبق تصمیم فعلی مجاز و مستقل از mode CORS است | خیر |
| `Cors:AllowAnyOrigin` | پایه/نمونه‌های فعلی true؛ نبود فلگ fallback=false؛ محیط به‌تنهایی مجوز نیست | خیر |
| `Cors:AllowedOrigins` | فقط در mode=false: فهرست معتبر بدون wildcard؛ true این لیست را مصرف نمی‌کند | خیر |
| `ReverseProxy:Enabled` / `KnownProxies` | فعال و IP واقعی proxy مورد اعتماد | خیر |
| `Hosting:RequireHttps` / `AllowInsecureHttp` | پیش‌فرض true / false؛ استثنای HTTP فقط Production | خیر |
| `Database:AllowUntrustedServerCertificate` | پیش‌فرض false؛ Encrypt=False همیشه رد است | خیر |

در Environment Variable، جداکننده `:` با `__` جایگزین می‌شود:

```text
ConnectionStrings__MakanDatabase
Identity__SecurityKey
Sms__Provider
Sms__MeliPayamakOtp__BaseUrl
Sms__MeliPayamakOtp__ServiceToken
Sms__MeliPayamakOtp__TimeoutSeconds
Storage__RootPath
```

Environment Variable تنظیم هم‌نام داخل JSON را override می‌کند. این رفتار برای نگه‌داشتن تنظیمات عمومی در JSON و secretها خارج از artifact مناسب است.

با تنظیم یک مسیر مطلق در `Storage:RootPath`، ذخیره‌سازی محلی در Production فعال می‌شود. فایل‌ها از طریق endpointهای دارای کنترل دسترسی دریافت می‌شوند؛ این مسیر نباید داخل پوشه publish یا web root باشد. برای اجرای چند نمونه برنامه، دیسک محلی هر سرور به‌تنهایی کافی نیست و باید storage مشترک در نظر گرفته شود.

Swagger UI و OpenAPI در Production/Staging پیش‌فرض خاموش‌اند؛ فعال‌سازی صریح همراه با کنترل شبکه/دسترسی لازم است. APIهای حفاظت‌شده همچنان Bearer و مجوز جاری می‌خواهند.

CORS فقط از Cors:AllowAnyOrigin می‌آید، مستقل از محیط. تنظیم پایه و نمونه Test/Production فعلی true و AllowedHosts=* است؛ false به AllowedOrigins معتبر نیاز دارد و در Production/Staging قواعد HTTPS/استثنای HTTP جاری حفظ می‌شوند. true اجازه credentials یا auth bypass نمی‌دهد. [قرارداد کامل](production/CORS_CONFIGURATION_FA.md).

### 1.1 رفتار واقعی گزینه‌ها و محدودیت‌های میزبان

| مورد | رفتار فعلی |
|---|---|
| `Sms:Provider` در appsettings پایه | `Unavailable`؛ صرف Production بودن پیامک واقعی را فعال نمی‌کند |
| `Sms:Provider` در Development | فقط با OTP واقعی انتخاب می‌شود؛ Mock با false/true provider ارسال OTP را ثبت/فراخوانی نمی‌کند |
| `MeliPayamakOtp` | `ServiceToken` و `Identity:SecurityKey` پایدار حتی در Development الزامی‌اند |
| `Sms:MeliPayamakOtp:TimeoutSeconds` | پیش‌فرض10؛ فقط1 تا60؛ مقدار نامعتبر startup را رد می‌کند |
| `Sms:MeliPayamakOtp:BaseUrl` | HTTPS origin بدون credential، path، query یا fragment |
| `Identity:Otp:MinimumCodeLength` / `MaximumCodeLength` | پیش‌فرض4 / 64؛ بازه معتبر حداکثر256؛ UI نباید کد شش‌رقمی ثابت فرض کند |
| `Storage:RootPath` خالی در Production/Staging | startup fail-fast می‌شود؛ مسیر مطلق و پایدار لازم است |
| `Storage:RootPath` غیرخالی | `LocalFileStorage`؛ مسیر باید مطلق و قابل نوشتن باشد؛ خطا ممکن است هنگام resolve سرویس رخ دهد |
| Storage defaults | سقف فایل10MiB؛ PDF/PNG/JPEG/plain text؛ metadata انقضای Unattached برابر24ساعت است، purge عمومی نیست. cleanup محدود terminal فقط با opt-in و grace صریح |
| `/health` | فقط liveness؛ SQL، SMS، permission دیسک و outbox را probe نمی‌کند |
| Swagger/OpenAPI | در Production/Staging پیش‌فرض خاموش؛ فعال‌سازی صریح لازم است |
| CORS | true: Origin/Header/Method باز و بدون credentials؛ false: allowlist معتبر؛ انتخاب از Configuration، نه نام محیط |
| Multi-instance | shared storage و SignalR backplane در این نسخه فراهم نشده؛ استقرار تک‌instance مبنای این سند است |

کلید HMAC در deploy معمولی ثابت بماند. تغییر آن هم OTP ذخیره‌شده و هم نشست‌های موجود را نامعتبر می‌کند. کد OTP توسط provider تولید و ارسال می‌شود؛ backend همان کد normalize‌شده را hash می‌کند. درخواست SMS retry خودکار ندارد و timeout لزوماً اثبات نرسیدن پیامک نیست. URL provider شامل token است؛ علاوه بر log برنامه، proxy خروجی و ابزار APM نیز نباید URL/body حساس را ثبت کنند.

## 2. فایل server-only با appsettings.Production.json

فایل خصوصی می‌تواند روی ماشین مجاز اپراتور یا سرور کنار DLL نگه‌داری شود. نام واقعی appsettings.Production.json و در Git ignored است؛ Web SDK فایل موجود را هنگام Publish کپی می‌کند. برای clone تازه از نمونهٔ عمومی کپی بگیرید و مقادیر را فقط خصوصی وارد کنید. قالب امن کامل زیر نمونه است، نه مقادیر واقعی انتشار فعلی:

```json
{
  "ConnectionStrings": {
    "MakanDatabase": "<PRODUCTION_SQL_SERVER_CONNECTION_STRING>"
  },
  "Otp": {
    "Enabled": true,
    "AllowMockAuthentication": false
  },
  "Identity": {
    "SecurityKey": "<AT_LEAST_32_UTF8_BYTES_RANDOM_SECRET>"
  },
  "Sms": {
    "Provider": "MeliPayamakOtp",
    "MeliPayamakOtp": {
      "BaseUrl": "https://console.melipayamak.com",
      "ServiceToken": "<MELIPAYAMAK_OTP_SERVICE_TOKEN>",
      "TimeoutSeconds": 10
    }
  },
  "Storage": {
    "RootPath": "<PERSISTENT_STORAGE_PATH>"
  },
  "AllowedHosts": "api.example.test",
  "Cors": {
    "AllowAnyOrigin": false,
    "AllowedOrigins": [
      "https://app.example.test"
    ]
  },
  "Hosting": {
    "RequireHttps": true,
    "AllowInsecureHttp": false
  },
  "Database": {
    "AllowUntrustedServerCertificate": false
  },
  "ReverseProxy": {
    "Enabled": true,
    "KnownProxies": [
      "127.0.0.1"
    ]
  },
  "Swagger": {
    "Enabled": false
  },
  "Messaging": {
    "ContentSafetyProvider": "Internal"
  }
}
```

قواعد این فایل:

- مقدارهای داخل `<...>` حتماً روی سرور جایگزین شوند.
- فایل واقعی محلی می‌تواند در مسیر ignored پروژه باشد، ولی هرگز stage/commit/push نشود؛ نمونهٔ عمومی جای فایل خصوصی نیست.
- فایل همراه Docker image ساخته نشود.
- فقط account اجرای برنامه و Administrator/root به آن دسترسی خواندن داشته باشند.
- deploy بعدی نباید مقادیر قبلی را با نمونهٔ خالی، کلید تصادفی یا فایل محیط دیگری جایگزین کند. خروجی حاوی JSON واقعی محرمانه و غیرقابل‌اشتراک است.
- برنامه باید با environment برابر `Production` اجرا و بعد از تغییر فایل restart شود.

این فایل plaintext است و secret vault محسوب نمی‌شود؛ امنیت آن به ACL سیستم‌عامل و محدودکردن دسترسی سرور وابسته است.

فایل خصوصی Windows فعلی RequireHttps=false، AllowInsecureHttp=true و AllowUntrustedServerCertificate=true دارد. آن را بدون تغییر مسیرها، proxy و certificate به Linux/container کپی نکنید. پس از آماده شدن TLS معتبر، RequireHttps=true، هر دو استثنا=false، SQL TrustServerCertificate=False و originهای HTTPS تنظیم شوند. ارتباط ملی‌پیامک همچنان HTTPS است و با HTTP بودن API عوض نمی‌شود.

## 3. استقرار روی Windows Server با IIS

### 3.1 پیش‌نیاز

1. .NET 10 Hosting Bundle x64 سازگار با Runtime بسته را روی Windows Server نصب کنید.
2. یک Application Pool اختصاصی، برای مثال `MakanApp`, بسازید.
3. گزینه `.NET CLR Version` در Application Pool را روی `No Managed Code` قرار دهید.
   برای x64، Enable 32-Bit Applications=false و برای DPAPI، Load User Profile=true باشد؛ هویت قبلی App Pool را عوض نکنید. WebSocket Protocol نیز بررسی شود.
4. یک مسیر استقرار مشخص مانند مسیر زیر بسازید:

```text
C:\Sites\MakanApp
```

### 3.2 publish

روی build machine از ریشه repository اجرا کنید:

```powershell
dotnet restore MakanApp.sln
dotnet publish .\MakanApp.Api\MakanApp.Api.csproj `
  --configuration Release `
  --output .\artifacts\MakanApp.Api `
  --nologo
```

از سورس commit تأییدشده به پوشهٔ تازه Publish بگیرید؛ بسته‌های قبل از migrationهای جدید، ProfilePhoto/School را ندارند. binary و config سازگار منتقل شوند. پیش از migration، backup سازگار DB/Storage/تنظیمات خصوصی بگیرید؛ Identity key در deploy عادی ثابت است. RemovePlatformMfa داده حذف می‌کند؛ نسخه قدیمی پیش از اجرای آن drain/stop شود و هم‌پوشانی old/new برای این تغییر سازگار فرض نشود.

### 3.3 تنظیم appsettings مخصوص سرور

فایل زیر را فقط روی سرور ایجاد کنید:

```text
C:\Sites\MakanApp\appsettings.Production.json
```

از template بخش ۲ استفاده کنید. برای `Storage:RootPath` یک مسیر خارج از پوشه publish پیشنهاد می‌شود:

```text
C:\MakanAppData\Storage
```

در نتیجه deploy جدید فایل‌های کاربران را حذف نمی‌کند.

### 3.4 محدودکردن ACL

نام Application Pool مثال زیر `MakanApp` است؛ در صورت تفاوت، آن را جایگزین کنید:

```powershell
icacls "C:\Sites\MakanApp\appsettings.Production.json" /inheritance:r
icacls "C:\Sites\MakanApp\appsettings.Production.json" `
  /grant:r "BUILTIN\Administrators:(F)" "IIS AppPool\MakanApp:(R)"

New-Item -ItemType Directory -Path "C:\MakanAppData\Storage" -Force
icacls "C:\MakanAppData\Storage" `
  /grant "IIS AppPool\MakanApp:(OI)(CI)(M)"
```

قبل از فرمان نام App Pool و مسیرها را بررسی کنید. Publish/config حداقل دسترسی و Storage مجوز نوشتن identity واقعی می‌خواهند. در کد فعلی مسیر key ring یا PFX مخصوص MFA لازم نیست؛ cleanup فایل‌های قدیمی سرور فقط تصمیم عملیاتی جداست و جزو این سند اجرا نمی‌شود.

### 3.5 environment برنامه

در `web.config` تولیدشده توسط publish فقط environment غیرمحرمانه را می‌توان مشخص کرد:

```xml
<aspNetCore processPath="dotnet"
            arguments=".\MakanApp.Api.dll"
            stdoutLogEnabled="false"
            hostingModel="inprocess">
  <environmentVariables>
    <environmentVariable name="ASPNETCORE_ENVIRONMENT" value="Production" />
  </environmentVariables>
</aspNetCore>
```

قرار دادن `ServiceToken` در `web.config` پیشنهاد نمی‌شود، چون deploy می‌تواند آن را overwrite کند. اگر `appsettings.Production.json` استفاده می‌شود، token همان‌جا و فقط روی سرور باقی بماند.


پس از تغییر تنظیمات، Application Pool را recycle کنید:

```powershell
Restart-WebAppPool -Name "MakanApp"
```

web.config فعلی محیط Production را دارد و override ring اختصاصی MFA حذف شده است. DOTNET_ENVIRONMENT و ASPNETCORE_ENVIRONMENT متعارض نباشند؛ متغیرهای محیطی هم‌نام بر JSON اولویت دارند. برای بررسی، مقدار secret چاپ نشود.

### 3.6 Windows Service

پروژه فعلی مشخصاً برای Windows Service host پیکربندی نشده است. برای Windows Server، IIS مسیر آماده‌تر است. تبدیل رسمی به Windows Service باید در یک مرحله کدنویسی مستقل با lifecycle، working directory، logging و recovery policy بررسی شود.

اگر برنامه موقتاً به‌صورت مستقیم اجرا می‌شود، working directory باید پوشه publish باشد:

```powershell
Set-Location C:\Sites\MakanApp
$env:ASPNETCORE_ENVIRONMENT = "Production"
dotnet .\MakanApp.Api.dll --urls "http://127.0.0.1:5080"
```

این روش برای نگه‌داری production بدون service manager مناسب نیست.

## 4. استقرار روی Linux با systemd

### 4.1 مسیرهای پیشنهادی

```text
/opt/makanapp/app                 فایل‌های publish
/etc/makanapp/makanapp.env       secretها و configuration runtime
/var/lib/makanapp/storage        فایل‌های آپلودشده
```

یک user بدون shell تعاملی بسازید:

```bash
sudo useradd --system --home /opt/makanapp --shell /usr/sbin/nologin makanapp
sudo mkdir -p /opt/makanapp/app /etc/makanapp /var/lib/makanapp/storage
sudo chown -R makanapp:makanapp /opt/makanapp /var/lib/makanapp
```

### 4.2 فایل EnvironmentFile

فایل `/etc/makanapp/makanapp.env` را فقط روی سرور بسازید:

```text
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:5080
ConnectionStrings__MakanDatabase="<PRODUCTION_SQL_SERVER_CONNECTION_STRING>"
Otp__Enabled=true
Otp__AllowMockAuthentication=false
Identity__SecurityKey="<AT_LEAST_32_UTF8_BYTES_RANDOM_SECRET>"
Sms__Provider=MeliPayamakOtp
Sms__MeliPayamakOtp__BaseUrl=https://console.melipayamak.com
Sms__MeliPayamakOtp__ServiceToken="<MELIPAYAMAK_OTP_SERVICE_TOKEN>"
Sms__MeliPayamakOtp__TimeoutSeconds=10
Storage__RootPath=/var/lib/makanapp/storage
AllowedHosts=api.example.test
Cors__AllowAnyOrigin=false
Cors__AllowedOrigins__0=https://app.example.test
ReverseProxy__Enabled=true
ReverseProxy__KnownProxies__0=127.0.0.1
Hosting__RequireHttps=true
Hosting__AllowInsecureHttp=false
Database__AllowUntrustedServerCertificate=false
Swagger__Enabled=false
Messaging__ContentSafetyProvider=Internal
```

Permission فایل:

```bash
sudo chown root:root /etc/makanapp/makanapp.env
sudo chmod 600 /etc/makanapp/makanapp.env
```

فایل environment را داخل repository یا artifact قرار ندهید.

دامنه، origin، اتصال SQL و IP proxy مثال‌اند و باید با محیط واقعی سازگار شوند. نمونه‌های این سند حالت محدود CORS را صریح false انتخاب می‌کنند؛ این مقدار پیش‌فرض فعلی true را توصیف نمی‌کند. Storage باید persistent و برای هویت سرویس writable باشد؛ ring/PFX مخصوص MFA دیگر قرارداد فعال نیست.

### 4.3 واحد systemd

فایل `/etc/systemd/system/makanapp.service`:

```ini
[Unit]
Description=MakanApp Backend API
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=makanapp
Group=makanapp
WorkingDirectory=/opt/makanapp/app
ExecStart=/usr/bin/dotnet /opt/makanapp/app/MakanApp.Api.dll
EnvironmentFile=/etc/makanapp/makanapp.env
Restart=on-failure
RestartSec=5
NoNewPrivileges=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
```

فعال‌سازی:

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now makanapp
sudo systemctl status makanapp --no-pager
```

برای مشاهده log بدون چاپ فایل secret:

```bash
sudo journalctl -u makanapp -n 200 --no-pager
```

برای TLS عمومی، برنامه را پشت reverse proxy مانند Nginx قرار دهید و Kestrel را فقط روی loopback نگه دارید.

### 4.4 TLS termination، آدرس IP و SignalR

Program.cs خارج Testing طبق Hosting:RequireHttps redirect می‌کند و UseForwardedHeaders مشروط به ReverseProxy:Enabled و KnownProxies است. پشت TLS termination، scheme و IP واقعی باید بررسی شوند؛ redirect loop، scheme اشتباه و تجمیع کاربران زیر IP پروکسی نشانهٔ تنظیم ناقص‌اند. limiter OTP از RemoteIpAddress استفاده می‌کند. HTTP داخلی Kestrel پشت proxy امن، مجوز فعال کردن استثنای HTTP عمومی نیست.

نمونه systemd و Compose به‌تنهایی proxyهای مورد اعتماد را تعیین نمی‌کنند؛ مقادیر واقعی و صریح محیط را تزریق کنید. اعتماد عمومی به header اینترنت راه‌حل نیست. [راهنمای رسمی Forwarded Headers](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-9.0) مبنای بررسی زیرساخت باشد.

بازبودن CORS پشتیبانی query-token را اضافه نمی‌کند. `SessionAuthenticationHandler` فقط Authorization header را می‌خواند؛ browser WebSocket/SSE که token را در query می‌فرستد با قرارداد فعلی سازگار نیست. مسیر قابل بررسی مرورگر، SignalR LongPolling با `accessTokenFactory` و `withCredentials:false` است؛ نمونه در قرارداد فرانت‌اند آمده است. در proxy، درخواست‌های negotiate/poll/send/delete و timeout اتصال باید عبور کنند. پشتیبانی cookie-based affinity یا چند instance از این مثال قابل نتیجه‌گیری نیست. [ملاحظات رسمی امنیت SignalR](https://learn.microsoft.com/en-us/aspnet/core/signalr/security?view=aspnetcore-9.0) این تفاوت transport و credential را توضیح می‌دهد.

## 5. Dockerfile پیشنهادی

این بخش template است و در repository فعلی Dockerfile ایجاد نمی‌کند.

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY MakanApp.Domain/MakanApp.Domain.csproj MakanApp.Domain/
COPY MakanApp.Application/MakanApp.Application.csproj MakanApp.Application/
COPY MakanApp.Infrastructure/MakanApp.Infrastructure.csproj MakanApp.Infrastructure/
COPY MakanApp.Api/MakanApp.Api.csproj MakanApp.Api/

RUN dotnet restore MakanApp.Api/MakanApp.Api.csproj

COPY . .
RUN dotnet publish MakanApp.Api/MakanApp.Api.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "MakanApp.Api.dll"]
```

`.dockerignore` پیشنهادی:

```dockerignore
.git
.vs
**/bin
**/obj
artifacts
.artifacts
docs
appsettings.Production.json
**/appsettings.Production.json
**/*.pfx
**/*.key
secrets
**/secrets
*.env
.env*
```

هیچ secret نباید با `ARG` یا `ENV` داخل Dockerfile قرار بگیرد؛ این مقادیر می‌توانند در metadata یا history image باقی بمانند.

## 6. Docker Compose با appsettings server-only

این روش پس از تکمیل کلیدهای الزامی و مقادیر واقعی محیط با قرارداد configuration سازگار است؛ Docker/Compose در این workspace اجرا و validate نشده‌اند. فایل تنظیمات خارج repository روی host نگه‌داری و read-only mount می‌شود. مسیرهای فایل خصوصی Windows را به Linux عیناً کپی نکنید؛ Storage/ACL همان محیط لازم‌اند.

مثال Linux host:

```yaml
services:
  makanapp-api:
    image: registry.example.com/makanapp-api:<IMMUTABLE_RELEASE_TAG>
    restart: unless-stopped
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_HTTP_PORTS: "8080"
    ports:
      - "127.0.0.1:5080:8080"
    volumes:
      - /etc/makanapp/appsettings.Production.json:/app/appsettings.Production.json:ro
      - /var/lib/makanapp/storage:/data/storage
```

در فایل mountشده علاوه بر تنظیم OTP/Host/CORS/proxy/SQL/Identity/provider، Storage root متناظر container تنظیم شود:

```json
{
  "Storage": {
    "RootPath": "/data/storage"
  }
}
```

روی Windows host با Linux container، source مسیر bind mount می‌تواند برای مثال این باشد:

```yaml
volumes:
  - C:/MakanApp/config/appsettings.Production.json:/app/appsettings.Production.json:ro
  - C:/MakanApp/data/storage:/data/storage
```

دسترسی Docker daemon ذاتاً حساس است؛ فقط administratorهای مجاز باید به host، Compose project و فایل تنظیمات دسترسی داشته باشند.
همچنین UID کاربر non-root داخل container باید اجازه خواندن فایل تنظیمات و نوشتن در مسیر storage را داشته باشد.

UID/GID واقعی container باید config/secretهای لازم را بخواند و Storage را بنویسد. proxy داخل Docker الزاماً127.0.0.1 نیست؛ IP واقعی قابل اعتماد انتخاب شود. نمونه‌ها Linux/Docker را روی سرور آزمایش‌شده اعلام نمی‌کنند.

## 7. Docker Compose با Docker Secrets

Compose secret را به‌صورت فایل زیر `/run/secrets` در اختیار همان service قرار می‌دهد. برنامه فعلی `AddKeyPerFile` ندارد؛ بنابراین entrypoint زیر مقدار فایل‌ها را فقط هنگام شروع process به Environment Variable تبدیل می‌کند.

فایل‌ها را خارج از repository ایجاد کنید:

```text
/etc/makanapp/secrets/database_connection_string
/etc/makanapp/secrets/identity_security_key
/etc/makanapp/secrets/melipayamak_otp_service_token
```

Compose:

```yaml
services:
  makanapp-api:
    image: registry.example.com/makanapp-api:<IMMUTABLE_RELEASE_TAG>
    restart: unless-stopped
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_HTTP_PORTS: "8080"
      Sms__Provider: MeliPayamakOtp
      Sms__MeliPayamakOtp__BaseUrl: https://console.melipayamak.com
      Sms__MeliPayamakOtp__TimeoutSeconds: "10"
      Storage__RootPath: /data/storage
      AllowedHosts: api.example.test
      Cors__AllowAnyOrigin: "false"
      Cors__AllowedOrigins__0: https://app.example.test
      ReverseProxy__Enabled: "true"
      ReverseProxy__KnownProxies__0: <TRUSTED_PROXY_IP>
      Hosting__RequireHttps: "true"
      Hosting__AllowInsecureHttp: "false"
      Database__AllowUntrustedServerCertificate: "false"
      Swagger__Enabled: "false"
      Messaging__ContentSafetyProvider: Internal
      Otp__Enabled: "true"
      Otp__AllowMockAuthentication: "false"
    secrets:
      - database_connection_string
      - identity_security_key
      - melipayamak_otp_service_token
    volumes:
      - /var/lib/makanapp/storage:/data/storage
    entrypoint:
      - /bin/sh
      - -c
      - |
        export ConnectionStrings__MakanDatabase="$$(cat /run/secrets/database_connection_string)"
        export Identity__SecurityKey="$$(cat /run/secrets/identity_security_key)"
        export Sms__MeliPayamakOtp__ServiceToken="$$(cat /run/secrets/melipayamak_otp_service_token)"
        exec dotnet MakanApp.Api.dll
    ports:
      - "127.0.0.1:5080:8080"

secrets:
  database_connection_string:
    file: /etc/makanapp/secrets/database_connection_string
  identity_security_key:
    file: /etc/makanapp/secrets/identity_security_key
  melipayamak_otp_service_token:
    file: /etc/makanapp/secrets/melipayamak_otp_service_token
```

نکات:

- `$$` برای جلوگیری از interpolation زودهنگام Compose استفاده شده است.
- secretها داخل image یا Compose file قرار ندارند.
- هیچ command نباید مقدار secret را `echo` یا log کند.
- Compose standalone فایل secret را از host mount می‌کند؛ permission و امنیت host همچنان مهم است.
- برای orchestratorهای production از secret manager همان پلتفرم استفاده کنید.
- مجوز UID/GID روی volumeها و خواندن فایل‌های secret را مثل بخش ۶ بررسی کنید. Placeholder IP proxy باید جایگزین شود؛ trust عمومی یا مقدار نمونه مجاز نیست. هر نمونهٔ Linux/Docker دستورالعمل بررسی‌نشدهٔ محیط است، نه ادعای deployment موفق.

## 8. SQL Server در سرور و Docker

### خارج از Docker

`ConnectionStrings:MakanDatabase` باید به SQL Server واقعی production اشاره کند. `Server=.` فقط وقتی درست است که SQL Server روی همان Windows host و در context قابل‌دسترسی برنامه اجرا شود.

### داخل Docker

داخل container، `localhost` یا `.` به خود container اشاره می‌کند. اگر SQL Server service دیگری در همان Compose network است، از نام service استفاده کنید:

```text
Server=sqlserver,1433;Database=MakanApp;User Id=<USER>;Password=<PASSWORD>;Encrypt=True;TrustServerCertificate=False;MultipleActiveResultSets=True
```

این رشته فقط template است. certificate، authentication و firewall باید متناسب با زیرساخت واقعی تنظیم شوند. password داخل Compose یا Git قرار نگیرد.

اگر SQL Server روی host اجرا می‌شود، آدرس آن باید از داخل container قابل resolve و دسترسی باشد؛ `Server=.` مناسب نیست.

## مرز نسخهٔ جدید و migrationها

چهار migration نخست پس از Checklist عبارت‌اند از: RemovePlatformMfa، AddSelfDeclaredProfileDateOfBirth، AddUserProfilePhoto و CompleteSchoolManagement. اولی دو جدول PlatformMfaCredentials/PlatformMfaRecoveryCodes و AssuranceLevel/StepUpAtUtc در UserSessions را Drop می‌کند؛ Down فقط schema می‌سازد و دادهٔ از‌دست‌رفته را بازیابی نمی‌کند. سه migration بعد DOB nullable، مرجع عکس و Lesson/attachment/دعوت والد را می‌افزایند. نسخهٔ مدرسه `20261028202239_CompleteSchoolManagement` است و فهرست کامل افزوده‌های بعدی در فرهنگ دیتابیس آمده است؛ آخرین نسخه `20261122085930_AddMessagingMediaReviews` است. این سند هیچ‌کدام را روی دیتابیس عادی یا سرور اعمال نمی‌کند.

Blobهای عکس و Lesson در Storage موجودند؛ DB و Storage باید با هم backup/restore شوند. snapshot قدیمی بدون schema جدید برای binary جدید کافی نیست. ABI/APIهای قدیمی حفظ یا افزایشی‌اند، ولی DB compatibility old/new برای RemovePlatformMfa نیازمند rollout کنترل‌شده است.

## 9. Migration

MakanApp migration را در startup خودکار اجرا نمی‌کند. این تصمیم باید حفظ شود.

قبل از جابه‌جایی traffic:

1. از دیتابیس backup بگیرید.
2. connection string مقصد را صریح تنظیم کنید.
3. migrationها را از یک محیط کنترل‌شده دارای .NET SDK اجرا کنید.
4. نتیجه را بررسی کنید.
5. سپس نسخه جدید API را فعال کنید.

فرمان repository:

```powershell
$env:ConnectionStrings__MakanDatabase = '<TARGET_SQL_SERVER_CONNECTION_STRING>'
dotnet tool restore
dotnet tool run dotnet-ef database update `
  --project MakanApp.Infrastructure/MakanApp.Infrastructure.csproj `
  --startup-project MakanApp.Infrastructure/MakanApp.Infrastructure.csproj
```

Migration را داخل startup عادی container یا IIS قرار ندهید؛ اجرای هم‌زمان چند instance می‌تواند عملیات schema را مبهم و پرخطر کند.

برای artifact قابل بازبینی، از ریشه مخزن و SDK سازگار SQL idempotent بسازید؛ این فرمان به‌خودی‌خود آن را روی سرور اجرا نمی‌کند:

```powershell
& ./tools/production/export-migration-sql.ps1 -OutputPath .artifacts/deployment/migrations-idempotent-safe.sql
```

ابزار خروجی موجود را overwrite نمی‌کند؛ نام تازه انتخاب کنید. فایل خام قدیمی در backfill ستون‌های Visibility/GroupHistoryPolicy/MemberCapabilities خطای compile 207 داشت؛ فایل اصلاح‌شده با کامپایل مؤخر، history guard و rollback تراکنش فقط پس از Backup/بازبینی اجرا شود. دستور آزمون مستقل و SHA در [runbook IIS](production/DEPLOYMENT_IIS.md) آمده است. runtime principal به DDL یا db_owner نیاز ندارد. EF از MakanDbContextFactory و اتصال design-time می‌خواند، نه فایل خصوصی API؛ startup پروژهٔ Infrastructure و manifest ریشه استفاده شود. تولید SQL اتصال/اجرای سرور نیست.

برای rollback، ابتدا سازگاری نسخه قبلی کد با schema فعلی را بررسی کنید. برگشت image/binary به معنی برگشت دیتابیس نیست؛ migration معکوس یا restore داده به تأیید عملیاتی و ارزیابی از دست‌رفتن داده نیاز دارد. SQL Server و مسیر Storage باید هر دو backup و روش restore آزموده‌شده داشته باشند؛ backup فقط فایل‌های publish کافی نیست.

## 10. بررسی بعد از استقرار

### بررسی configuration بدون نمایش secret

Windows PowerShell:

```powershell
$token = [Environment]::GetEnvironmentVariable(
  "Sms__MeliPayamakOtp__ServiceToken",
  "Machine")

"ServiceToken configured: $(-not [string]::IsNullOrWhiteSpace($token))"
Remove-Variable token
```

Linux EnvironmentFile:

```bash
sudo test -s /etc/makanapp/makanapp.env \
  && echo "Environment file exists and is not empty"
```

این بررسی‌ها نباید مقدار secret را چاپ کنند.

### health و smoke test

1. محیط انتخاب‌شده و OTP جفت صحیح را بدون چاپ secret بررسی کنید؛ Test و Production را روی داده مشترک اجرا نکنید.
2. GET /health/live برای process و GET /health/ready برای config/SQL/storage باید 200 شوند؛ readiness provider خارجی یا کامل‌بودن schema را اثبات نمی‌کند.
3. applied migrationهای مقصد را با handoff نسخه تطبیق دهید؛ هیچ migration خودکار startup وجود ندارد.
4. در Production/Real فقط با شمارهٔ مجاز و تأیید صریح هزینه، OTP واقعی بخواهید؛ در Test/Mock SMS نباید فراخوانی شود.
5. پاسخ challenge برابر202 و بدون کد/credential است؛ سپس verify، me و دسترسی مجاز را بررسی کنید. HTTP401 بدون نشست برای مسیر حفاظت‌شده انتظار می‌رود.
6. با permissionهای مجاز، عملیات health/jobs/notifications، سن صف و snapshot stale را بررسی کنید؛ 200 مدیریتی به‌تنهایی healthy همه dependencyها نیست.
7. receiver واقعی Push/AI، recycle/reboot، backup/restore و alert تحویل‌شده gateهای جدا با شاهد محیط هدف هستند؛ از این smoke نتیجه نمی‌شوند.

### قرارداد فرانت‌اند و تست‌های عملیاتی پس از انتشار

۱. `/swagger/index.html` و `/openapi/v1.json` در Production/Staging با تنظیم پیش‌فرض باید404 بدهند. شمارش قدیمی۱۴۱ عملیات متعلق به snapshot اولیه سند است، نه API فعلی.

۲. preflight از origin واقعی فرانت‌اند را روی **HTTPS نهایی** بررسی کنید. در PowerShell برای جلوگیری از alias، `curl.exe` و در Linux `curl` استفاده شود:

```powershell
curl.exe -i -X OPTIONS 'https://api.example.com/api/v1/files' `
  -H 'Origin: https://app.example.com' `
  -H 'Access-Control-Request-Method: POST' `
  -H 'Access-Control-Request-Headers: authorization,content-type'
```

انتظار برای origin موجود در allowlist:204، `Access-Control-Allow-Origin` برابر همان origin، method/header مجاز و نبود `Access-Control-Allow-Credentials`. origin خارج allowlist نباید اجازه بگیرد. درخواست محافظت‌شده بدون token همچنان401 است؛ رفتار مرورگر/proxy جدا بررسی شود.

۳. با حساب و سازمان آزمایشی از پیش مجاز، workspace نقش متناظر را انتخاب و dashboard همان نقش را باز کنید. Parent بدون فرزند انتخاب‌شده در dashboard پاسخ200 خالی می‌دهد ولی `/reports/parent/...` قبل انتخاب فرزند404 با `CHILD_CONTEXT_NOT_FOUND` دارد. نمره منتشرنشده و یادداشت خصوصی نباید در Student/Parent دیده شوند؛ نقش اشتباه403 است.

۴. با فایل کوچک مجاز، upload، metadata و download را بررسی کنید؛ سپس پس از restart/redeploy همان فایل باید قابل دانلود باشد. مسیر فیزیکی را public/static نکنید؛ مجوز منبع از API اعمال می‌شود. محدودیت body در IIS/proxy باید سربار multipart را هم پوشش دهد؛ حد نهایی اندازه فایل در برنامه10MiB پیش‌فرض است.

۵. با دو نشست آزمایشی مجاز، ارسال پیام، دریافت event، قطع/اتصال و بازیابی از Delta را بررسی کنید. SignalR فقط notification است؛ موفقیت dispatch شرط پایدارشدن پیام نیست. خطا یا backlog `MessagingRealtimeOutbox` را از log/SQL مجاز پیگیری کنید؛ endpoint مانیتورینگ عمومی outbox وجود ندارد.

۶. در ورود واقعی، restart با کلید ثابت را روی محیط آزمایشی بررسی کنید؛ code رشته است و ارقام فارسی/عربی normalize می‌شوند. تست‌های خودکار provider از HTTP stub استفاده می‌کنند و موفقیت آن‌ها اثبات اعتبار token، اعتبار حساب یا تحویل SMS واقعی نیست.

## 11. Rotation و incident response

اگر `ServiceToken` افشا شد:

1. token را در پنل ملی‌پیامک revoke/rotate کنید.
2. مقدار جدید را فقط در محل secret سرور جایگزین کنید.
3. process برنامه را restart کنید.
4. logها و Git history را برای افشای احتمالی بررسی کنید.
5. token قدیمی را دوباره فعال نکنید.

اگر `Identity:SecurityKey` تغییر کند، hash نشست‌های موجود دیگر معتبر نخواهد بود و کاربران احتمالاً باید دوباره وارد شوند. این کلید را هنگام deploy عادی تصادفی تعویض نکنید.

## 12. خطاهای رایج

| نشانه | علت محتمل | اقدام |
|---|---|---|
| خطای `ServiceToken must be supplied` | token به process نرسیده یا environment اشتباه است | منبع تنظیم و restart process را بررسی کنید |
| خطای `Identity:SecurityKey must be supplied` با provider واقعی | کلید پایدار HMAC تنظیم نشده است | یک کلید ثابت حداقل ۳۲ بایتی در secret store همان محیط تنظیم و process را restart کنید |
| provider برابر `Unavailable` است | `Sms:Provider` در Production تنظیم نشده | مقدار را `MeliPayamakOtp` قرار دهید |
| SMS می‌رسد ولی کد بعد از restart همیشه invalid است | challenge با `Identity:SecurityKey` قبلی hash شده است | کلید پایدار تنظیم و OTP جدید درخواست کنید؛ challenge قدیمی قابل بازیابی نیست |
| برنامه بعد از deploy sessionها را رد می‌کند | `Identity:SecurityKey` تغییر کرده است | از کلید پایدار همان محیط استفاده کنید |
| `Invalid object name` | migration روی database runtime اعمال نشده | connection string migration/runtime را مقایسه کنید |
| فایل‌های upload بعد از recreate container حذف می‌شوند | storage volume ندارد | مسیر `Storage:RootPath` را روی volume پایدار قرار دهید |
| SQL داخل container در دسترس نیست | connection string هنوز `Server=.` یا `localhost` است | hostname قابل‌دسترسی SQL Server را استفاده کنید |
| تغییر JSON اثر ندارد | environment اشتباه یا process restart نشده است | `ASPNETCORE_ENVIRONMENT` و restart را بررسی کنید |
| `SMS_PROVIDER_REJECTED` با422 | provider درخواست را نپذیرفته | شماره و وضعیت سرویس را بررسی کنید؛ ارسال کور تکرار نشود |
| `SMS_RATE_LIMITED` با429 | محدودیت provider، مستقل از محدودیت محلی OTP | فاصله مجاز و وضعیت سرویس را بررسی کنید |
| `SMS_PROVIDER_AUTHENTICATION_FAILED` با503 | credential سرویس پیامک رد شده | secret سمت backend بررسی شود؛ این خطا logout کاربر نیست |
| upload با `FILE_STORAGE_FAILED` و503 | RootPath در Production خالی است یا storage آماده نیست | مسیر مطلق پایدار و permission سرویس را تنظیم کنید |
| مسیر نسبی storage یا access denied | LocalFileStorage نمی‌تواند root را آماده کند | مسیر مطلق و ACL/UID؛ liveness کافی نیست، readiness و log امن را بررسی کنید |
| REST کار می‌کند ولی browser SignalR وصل نمی‌شود | query-token WebSocket/SSE یا cookie همراه CORS wildcard | LongPolling دارای header و withCredentials:false در origin واقعی بررسی شود |
| داشبورد والد خالی ولی گزارش والد404 است | child انتخاب نشده | ابتدا Guardian child context انتخاب و هر دو query تازه شوند |
| پس از تغییر نقش، گزارش403 است | activeRole با مسیر گزارش یکسان نیست | workspace/role جاری و cache context را بررسی کنید |
| همه OTPها پشت proxy به محدودیت IP می‌خورند | RemoteIpAddress همان proxy است | trust و forwarded headers متناسب محیط بررسی شود |

## 13. چک‌لیست نهایی

- [ ] build و test قبل از publish موفق بوده‌اند.
- [ ] artifact هیچ secret واقعی ندارد.
- [ ] اگر فایل واقعی Production به خروجی انتقال اپراتور اضافه شده، آن خروجی محرمانه و غیرقابل‌اشتراک است؛ داخل image و Git قرار نمی‌گیرد.
- [ ] environment برنامه `Production` است.
- [ ] connection string فقط به database مقصد مورد تأیید اشاره می‌کند.
- [ ] `Identity:SecurityKey` پایدار و حداقل ۳۲ بایت است.
- [ ] `Sms:Provider=MeliPayamakOtp` تنظیم شده است.
- [ ] `ServiceToken` خارج از Git و image قرار دارد.
- [ ] فایل secret یا appsettings server-only دارای ACL محدود است.
- [ ] migrationها جداگانه و کنترل‌شده اعمال شده‌اند.
- [ ] storage روی مسیر/volume پایدار قرار دارد.
- [ ] TLS در reverse proxy/IIS تنظیم شده است.
- [ ] اگر انتشار HTTP با تأیید مالک انجام می‌شود، دو استثنا و خطر plaintext ثبت و gate امن TLS/GAP-02 باز مانده است؛ HTTP را امن اعلام نکرده‌ایم.
- [ ] Identity key و Storage/backup سازگار حفظ شده‌اند؛ MFA و ring اختصاصی آن شرط این نسخه نیستند؛ تداوم کلید cursor جدا بررسی شده است و دادهٔ حذف‌شدهٔ MFA با rollback برنامه برنمی‌گردد.
- [ ] health و OTP smoke test بعد از استقرار انجام شده‌اند.
- [ ] logها حاوی OTP، token یا connection string نیستند.
- [ ] preflight و REST واقعی با Bearer و بدون cookie بررسی شده‌اند.
- [ ] LongPolling، reconnect و Delta در مرورگر محیط هدف بررسی شده‌اند.
- [ ] Storage پس از restart باقی می‌ماند و backup آن با دیتابیس هماهنگ است.
- [ ] داشبوردها/گزارش‌ها با نقش و child context معتبر smoke test شده‌اند.
- [ ] tag نسخه ثابت، artifact قبلی و برنامه rollback سازگار موجود است.

## 14. منابع رسمی

- [ASP.NET Core configuration](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/?view=aspnetcore-9.0)
- [Host ASP.NET Core on Windows with IIS](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/?view=aspnetcore-9.0)
- [Host ASP.NET Core on Linux with Nginx](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/linux-nginx?view=aspnetcore-9.0)
- [.NET container images](https://learn.microsoft.com/en-us/dotnet/core/docker/container-images)
- [Docker Compose secrets](https://docs.docker.com/compose/how-tos/use-secrets/)


## تغییرات عملیاتی Messenger و Push — بازبینی 2026-10-29

### انتخاب transport اعلان

`Notifications:PushProvider=WebPushAndFcm` provider واقعی Web Push/VAPID و FCM HTTP v1 را ثبت می‌کند. کلیدهای تنظیمات زیر از کد DI/Options هستند؛ مقادیر واقعی فقط در secret/config محیط مجاز قرار بگیرند:

| کلید | مسئولیت |
|---|---|
| `Notifications:WebPush:VapidSubject` | subject معتبر VAPID مطابق validation موجود |
| `Notifications:WebPush:VapidPublicKey` | کلید عمومی EC؛ برای client مجاز قابل مصرف |
| `Notifications:WebPush:VapidPrivateKey` | secret امضای VAPID؛ هرگز در frontend/log/مخزن نباشد |
| `Notifications:WebPush:AllowedEndpointHosts` | allowlist دقیق hostهای HTTPS مقصد subscription؛ بدون آن ثبت Web Push آماده نیست |
| `Notifications:WebPush:TimeToLiveSeconds` | TTL transport با حدود معتبر options |
| `Notifications:Fcm:ProjectId` | پروژه مورد انتظار FCM |
| `Notifications:Fcm:ServiceAccountPath` | مسیر مطلق فایل credential با ACL محدود؛ fallback فقط `GOOGLE_APPLICATION_CREDENTIALS` |
| `Notifications:Fcm:TimeToLiveSeconds` | TTL پیام FCM طبق options |

وجود فایل credential یا معتبر بودن شکل VAPID، اعتبار حساب/provider یا تحویل دستگاه را اثبات نمی‌کند. worker خطای timeout/credential/registration را طبق طبقه‌بندی جاری نگه می‌دارد؛ secret، endpoint کامل subscription، registration token یا body پیام در log منتشر نشود. `Unavailable` موفقیت ساختگی نمی‌دهد؛ Development provider فقط برای Development/Testing است. رجیستری دستگاه به حساب مالک و چرخه logout/switch account وابسته است؛ حساب جدید نباید device فعال حساب قبلی را تصاحب کند.

وضعیت runtime هنوز `P1_PUSH_RUNTIME_PENDING` است. برای بستن این gate باید Web Push و FCM در محیط مجاز با credential و دستگاه واقعی، revoke/expiry، retry/recovery و اثبات دریافت آزمایش شوند. ثبت subscription، Sent، SignalR و provider acceptance جای این شاهد را نمی‌گیرند. SMS عمومی اعلان و gateway پرداخت واقعی همچنان unavailable‌اند؛ SMS ورود ملی‌پیامک مسیر جدا دارد.

Web Push مرورگر به Service Worker و secure context/HTTPS معتبر در محیط واقعی نیاز دارد. استثنای HTTP انتشار قبلی، این شرط یا gate دریافت دستگاه را رفع نمی‌کند. FCM روی iOS نیز پیکربندی بستر/APNs مربوط را می‌خواهد؛ داشتن credential سرور به‌تنهایی پیکربندی client را ثابت نمی‌کند. برای lifecycle دقیق به Handoff P1 رجوع شود.

### worker و چند instance

scheduled-message dispatcher و notification/outbox workerها به migration، ساعت UTC و دسترسی SQL درست نیاز دارند. intent Scheduled را Sent گزارش نکنید؛ ارسال واقعی پس از بازبینی دوباره permission، Block، Child Safety، attachment و topic اتفاق می‌افتد. reboot/recovery و رقابت worker باید در محیط مقصد smoke شوند؛ بازیابی notification از SQL/Delta است.

typing/presence در `InMemoryMessagingEphemeralState` تک‌instance‌اند. پیش‌فرض heartbeat ده ثانیه و lease چهل‌وپنج ثانیه است؛ idle/connection/proxy timeout محیط نباید این قرارداد را بی‌خبر قطع کند. reconnect باید subscription جدید بسازد. تنظیم چند worker دیتابیس به معنی وجود backplane و state مشترک Presence نیست؛ `PENDING_SCALE_INFRA` همچنان برقرار است. هیچ scale-out اثبات‌نشده‌ای از sticky session نتیجه نشود.

### gateهای رسانه و smokeهای لازم

`P3_S_INFRA_REQUIRED`، `LIVEKIT_REJOIN_SECURITY_GATE=NOT_TESTED` و `P3_PRODUCTION_MEDIA_APPROVAL=NOT_GRANTED` وضعیت فعلی‌اند. رسانهٔ صوتی/تصویری/Live محصول هنوز deployment پذیرفته‌شده ندارد. spec مصوب LiveKit/SFU/TURN را با runtime نصب‌شده اشتباه نگیرید؛ جزئیات Linux lab، DNS/TLS، TURN و دو client در [گزارش S](messaging/MESSENGER_P3_S_MEDIA_SECURITY_SPIKE_REPORT.md) است.

بعد از انتشار روی حساب/سازمان از پیش مجاز، علاوه بر core و Messenger، GET/PATCH پروفایل، upload/replace/remove/download مجاز عکس، Directory/roster، دعوت والد و consent، Draft/Published Lesson و سلب مجوز دانلود پس از پایان assignment/enrollment بررسی شوند. P3 و provider delivery واقعی gate جدا هستند. این به‌روزرسانی روی سرور اجرا نشده و تنظیمات خصوصی را عوض نمی‌کند.
