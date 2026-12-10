# ماکان‌اپ — MakanApp Backend

> تنظیم جاری انتشار 2026-12-07: AI/Knowledge در Test و Production روشن، Service Authentication هر دو خاموش، Swagger هر دو روشن، Test با Mock OTP و Production با OTP واقعی است. [قرارداد کامل محیط‌ها](docs/production/ENVIRONMENT_CONFIGURATION_FA.md)؛ secretهای خصوصی از Git مستقل می‌مانند.

> Snapshot قرارداد 2026-12-04: ۴۹۹ عملیات و ۴۴۳ مسیر؛ ۷۶۴ Schema، ۱۵۳ جدول و ۷۹ Migration. هیچ عملیات قبلی حذف نشده است؛ کاهش Schema از ادغام نام‌های تکراری/nullable در Framework جدید می‌آید. Hash سورس نهایی و سه Regression در Manifest همان Release ثبت می‌شوند؛ تاریخ/اعداد داخل گزارش‌های پیشین متعلق به همان بازبینی‌اند.

> تصمیم جاری 2026-12-04: Direct تازه فقط Personal سراسری است، مستقل از Workspace/نقش/مدرسه/سازمان/کلاس/اشتراک/مخاطب/آنلاین‌بودن گیرنده؛ تاریخچهٔ Direct سازمانی قبلی و ACL جاری آن تبدیل یا عمومی نمی‌شوند. Discovery شماره فقط exact و تابع Privacy صریح و Block است؛ در نبود تنظیم صریح، پیش‌فرض Discovery برابر Everyone است، نه نمایش شماره یا Presence. Batch خواندنی دارای رضایت همان دستگاه از `/api/v1/people/resolve-batch`، بدون ذخیرهٔ شماره‌های نامنطبق، دفترچهٔ موازی یا رابطهٔ آموزشی جدید است. [قواعد Direct سراسری](docs/messaging/GLOBAL_MESSAGING_BUSINESS_RULES_FA.md)، [موبایل](docs/messaging/MOBILE_CONTACTS_INTEGRATION_FA.md) و [وب](docs/messaging/WEB_MESSAGING_INTEGRATION_FA.md) قرارداد جدید را مشخص می‌کنند. این تصمیم، ACL سایر ماژول‌ها، Media Review یا Deferredهای جاری را تغییر نمی‌دهد.

بازبینی جاری `2026-12-04` با Baseline `69cdbf6fc1ff007bf6892e282233d771226019dd` روی شاخهٔ `feature/product-v6-backend-alignment`؛ SHA نهایی و نتایج Release از Manifest همان بسته خوانده شوند.

**499 عملیات HTTP، 443 مسیر، 91 Controller، 764 schema، 153 جدول و 79 Migration**؛ snapshot محلی OpenAPI/ApiExplorer و مدل طراحی EF، نه تأیید schema یا نسخهٔ سرور. آخرین Migration `20261201164953_AddAiConversationEducationalClassBindings` است.

این مخزن Backend ماکان است: .NET 10 LTS، ASP.NET Core Controllers، EF Core 10، SQL Server و Onion Architecture داخل Modular Monolith. Frontend workspace مستقلی دارد.

## تحویل تثبیت جاری

[Context آموزشی AI](docs/ai-handoff/AI_CONTEXT_HYDRATION_HANDOFF_FA.md) و [پذیرش AI18/اجرای واقعی](docs/ai-handoff/AI_CONTEXT_ACCEPTANCE_REPORT_FA.md)؛ [نمرهٔ آزمون](docs/product/EXAM_SCORING_FRONTEND_HANDOFF_FA.md)؛ [Directory و پذیرش D18/M60](docs/messaging/MESSAGING_COMPREHENSIVE_ACCEPTANCE_FA.md)؛ [گزارش آموزشی](docs/dev/DEVELOPER_LEARNING_REPORT_FA.md).

کانفیگ خصوصی Test/Production بازیابی و در مسیر Git-ignored، بدون تغییر credentialهای موجود، اعتبارسنجی شده است. این به معنی پذیرش سرور یا مجوز Production نیست؛ حساب Runtime مدیریتی SQL و دو Error قدیمی Smoke همچنان gate مستقل‌اند. وضعیت بستهٔ نهایی، سه Regression و SHAها در Manifest همان Release ثبت می‌شوند.

## راهنمای استفاده و تغییرات جاری

[وضعیت جاری و مسیر مطالعه](docs/CURRENT_PROJECT_STATUS.md) → [راهنمای بک‌اند](docs/backend-api-guide.md) → [مرجع کامل API](docs/backend-api-reference.md) → [قرارداد فرانت](docs/frontend-contract/README.md) → [دیتابیس](docs/database-current-structure.md) → [استقرار](docs/deployment-windows-linux-docker.md). HTML/PDF دو کتاب اصلی و قرارداد فرانت کنار Markdown به‌روز می‌شوند.

| حوزه | رفتار جاری و مرجع |
|---|---|
| هویت و بافت | OTP، نشست opaque، Refresh چرخشی، Bio/DOB/Avatar و تغییر شماره؛ Assistant context از School Workspace مستقل است؛ [v6](docs/product-v6/BACKEND_V6_FRONTEND_HANDOFF_FA.md) |
| دسترسی محصول | `Commerce:EnforcementEnabled=false`؛ سن شرط عمومی قابلیت نیست؛ ACL، Privacy، Block، ظرفیت واقعی آموزشی و Safety پابرجا هستند؛ [Open Access](docs/product/OPEN_ACCESS_FILE_DELIVERY_FA.md) |
| آموزش | سازمان، مدیریت نقش با محافظ آخرین مدیر، کلاس، Lesson، حضور، Assignment/Exam و گزارش؛ تکلیف Published فقط Policy مهلت/Late را با دو RowVersion تغییر می‌دهد؛ [Policy](docs/product/ASSIGNMENT_SUBMISSION_POLICY_FRONTEND_HANDOFF_FA.md) |
| کلاس مستقل | درخواست/تأیید، عضویت، نقش محلی و انتقال مسئولیت موجود؛ engine آموزشی در Source هست ولی دو Feature flag تکلیف/آزمون فعلاً false؛ [v6](docs/product-v6/BACKEND_V6_FRONTEND_HANDOFF_FA.md) |
| Messenger | Home حساب و History پایدار با ACL جاری، Official Spaces، دفترچهٔ خصوصی، P0/P1/P2 و Replay؛ [History](docs/product-v6/MESSENGER_HISTORY_FRONTEND_HANDOFF_FA.md) |
| فایل پیام | Upload→Ready→Send/Review→تصمیم صریح کارشناس→ارسال مجدد مجاز؛ تأیید به اثرانگشت فایل متصل است؛ [رسانه](docs/messaging/MEDIA_SAFETY_REVIEW_FRONTEND_HANDOFF_FA.md) |
| AI و Knowledge | Chat، Profile اختیاری، History مستقل و SSE واقعی؛ SourceVersion و RAG مجاز؛ AI نامحدود و Library عمومی/AI بسته؛ [Adaptive AI](docs/product-v6/ADAPTIVE_AI_FRONTEND_HANDOFF_FA.md) |
| Notification / Privacy | Outbox و Deep Link با مجوز مقصد فعلی؛ workflow حذف حساب checkpoint/recovery دارد و اجرای آن پیش‌فرض خاموش است؛ [اعلان](docs/product-v6/NOTIFICATION_FRONTEND_HANDOFF_FA.md)، [حذف](docs/product-v6/ACCOUNT_DELETION_FRONTEND_HANDOFF_FA.md) |
| پرداخت و انتشار | کد Zibal/Verify/Recovery محفوظ؛ Runtime پرداخت، Paid Provisioning و Push بیرونی برای نسخهٔ جاری Deferred؛ [Scope](docs/product-v6/CURRENT_RELEASE_SCOPE_FA.md) |

هیچ UserId، OrganizationId، Role یا FileAssetId مجوز نیست. School Manager ادمین Platform نیست و رابطهٔ Guardian حق خواندن چت خصوصی کودک نمی‌دهد. گزارش‌های مرحله‌ای، اعداد تست و وضعیت استقرار همان مرحله را ثبت می‌کنند؛ [وضعیت جاری](docs/CURRENT_PROJECT_STATUS.md) نقطهٔ شروع یکپارچه است.

## مسیرها

~~~text
Workspace:      D:\Project\MakanApp
Solution:       D:\Project\MakanApp\MakanApp.sln
API project:    D:\Project\MakanApp\MakanApp.Api\MakanApp.Api.csproj
Domain project: D:\Project\MakanApp\MakanApp.Domain\MakanApp.Domain.csproj
~~~

بازیابی Workspace در `2026-12-01`: مسیرهای بالا معتبرند. نتیجهٔ SDK/LocalDB، Regression و تنظیمات بازیابی‌نشده در [گزارش PHASE 00](docs/dev/WORKSPACE_RECOVERY_20261201_FA.md) است؛ خروجی‌های قدیمی انتشار و مسیرهای تاریخی، شاهد محیط فعلی نیستند.

## ساختار Onion

~~~text
MakanApp.sln
MakanApp.Domain/
  Common/DomainAssembly.cs
MakanApp.Application/
  Common/ApplicationAssembly.cs
MakanApp.Infrastructure/
  Persistence/MakanDbContext.cs
  DependencyInjection.cs
MakanApp.Api/
  Controllers/
  Errors/GlobalExceptionHandler.cs
  Properties/launchSettings.json
  Program.cs
  appsettings.json
  appsettings.Development.json
  MakanApp.Api.http
tests/
  MakanApp.UnitTests/
  MakanApp.IntegrationTests/
  MakanApp.ArchitectureTests/
docs/project-context/
~~~

مسئولیت لایه‌ها:

- `MakanApp.Domain`: قوانین و مدل خالص دامنه؛ بدون وابستگی به framework یا لایه‌های بیرونی.
- `MakanApp.Application`: use caseها، DTOها و portهای موردنیاز؛ وابسته فقط به Domain.
- `MakanApp.Infrastructure`: EF Core، SQL Server و adapterهای بیرونی؛ وابسته به Application و Domain.
- `MakanApp.Api`: HTTP host، Controllerها، ProblemDetails، OpenAPI و composition root؛ وابسته به Application و Infrastructure.

جهت مجاز وابستگی:

~~~text
Api -> Infrastructure -> Application -> Domain
Api --------------------> Application
Infrastructure ----------------------> Domain
~~~

وابستگی معکوس مجاز نیست. Controllerها فقط در `MakanApp.Api/Controllers` قرار می‌گیرند و EF Core فقط در Infrastructure استفاده می‌شود.

## پیش‌نیازها

- Windows و Visual Studio 2026 سازگار با SDK .NET 10 یا VS Code با C# Dev Kit به‌روز
- .NET SDK 10.0.404 یا Patch سازگار با global.json؛ بدون Preview
- Microsoft SQL Server
- دسترسی به NuGet برای نخستین restore

تمام ۱۱ پروژهٔ واقعی `net10.0` را هدف می‌گیرند. `global.json` نسخهٔ پایدار SDK و `latestPatch` را مشخص می‌کند. [گزارش ارتقای Framework](docs/production/FRAMEWORK_UPGRADE_REPORT_FA.md) تفاوت Build محلی با نصب Hosting Bundle مقصد را توضیح می‌دهد.

## SQL Server و EF Core

`MakanDbContext` در `MakanApp.Infrastructure/Persistence` قرار دارد و با `Microsoft.EntityFrameworkCore.SqlServer` در DI ثبت می‌شود. کلید اتصال:

~~~text
ConnectionStrings:MakanDatabase
~~~

`appsettings.Development.json` یک نمونه credential-free برای SQL Server محلی با Windows Authentication دارد. برای جایگزینی امن مقدار در توسعه:

~~~powershell
dotnet user-secrets set "ConnectionStrings:MakanDatabase" "Server=YOUR_SQL_SERVER;Database=YOUR_DATABASE;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=False" --project MakanApp.Api/MakanApp.Api.csproj
~~~

در محیط‌های دیگر مقدار از secret store، environment یا فایل خصوصی دارای ACL تأمین می‌شود. ۷۹ Migration نسخه‌بندی‌شده داریم؛ آخرین شناسه `20261201164953_AddAiConversationEducationalClassBindings` است. `Database.EnsureCreated` در برنامه استفاده نمی‌شود و migration هنگام startup اجرا نمی‌شود؛ اعمال آن عملیات کنترل‌شده و جداگانه است. [ساختار جاری دیتابیس](docs/database-current-structure.md) و ابزار SQL بررسی‌شده در [runbook IIS](docs/production/DEPLOYMENT_IIS.md) را ببینید؛ این تغییر مستندات Migration تازه نمی‌خواهد.

زیرساخت Order/Payment اکنون Adapter زیبال، Callback GET، Verify/Inquiry، بازیابی مجاز و رسید تاریخی دارد. مقدار پیش‌فرض commit‌شده `Payments:Provider=Unavailable` حفظ شده؛ فعال‌سازی Zibal به Merchant خصوصی، Callback و Return allowlisted معتبر نیاز دارد و کانفیگ ناقص fail-fast است. Test رسمی فقط Merchant عمومی `zibal` در Test/Testing را می‌پذیرد و Production آن را رد می‌کند. تست‌های خودکار فقط از gateway/HTTP handler کنترل‌شده و SQL اختصاصی استفاده می‌کنند؛ پذیرش مالی واقعی و استقرار مستقل‌اند. [معماری](docs/architecture/STEP_13B_ORDER_AND_PAYMENT.md)، [قرارداد کلاینت](docs/commerce/ZIBAL_FRONTEND_HANDOFF_FA.md) و [عملیات/تنظیمات](docs/commerce/ZIBAL_OPERATIONS_FA.md).

## API Foundation

- ASP.NET Core Controllers
- OpenAPI و Swagger UI در Development/Test/Testing؛ در Production/Staging پیش‌فرض خاموش
- CORS فقط با `Cors:AllowAnyOrigin` بین حالت باز و allowlist جابه‌جا می‌شود؛ بدون cookie credentials و با همان Bearer authentication؛ [راهنمای تنظیم](docs/production/CORS_CONFIGURATION_FA.md)
- ProblemDetails و exception handling متمرکز
- HTTPS redirection مطابق `Hosting:RequireHttps`؛ غیرفعال‌سازی در Production فقط با استثنای صریح تأییدشده
- health checks
- DI composition در `MakanApp.Api/Program.cs`

| مسیر | محیط | کاربرد |
|---|---|---|
| `GET /health` و `/health/live` | همه محیط‌ها | فقط liveness |
| `GET /health/ready` | همه محیط‌ها | config معتبر، Data Protection key ring، SQL و write/delete probe در Storage |
| `GET /openapi/v1.json` | Development/Test/Testing یا فعال‌سازی صریح Production/Staging | سند OpenAPI |
| `/swagger` | Development/Test/Testing یا فعال‌سازی صریح Production/Staging | Swagger UI؛ 404 در Production پیش‌فرض طبیعی است |

## Identity، OTP و پروفایل

مدل‌های `User`، `Person`، `UserCredential`، `OtpChallenge` و `UserSession` در schema با نام `identity` نگهداری می‌شوند. هویت User از شماره تلفن جدا است و نقش سازمانی در ثبت‌نام یا claim نشست قرار نمی‌گیرد.

| متد | مسیر | نیاز به ورود |
|---|---|---|
| `POST` | `/api/v1/auth/otp/challenges` | خیر |
| `POST` | `/api/v1/auth/otp/verify` | خیر |
| `POST` | `/api/v1/auth/logout` | بله |
| `GET` | `/api/v1/me` | بله |
| `PATCH` | `/api/v1/me/profile` | بله |

کد OTP از `IOtpDeliveryProvider` دریافت و بلافاصله با HMAC و salt محافظت می‌شود؛ plaintext آن در SQL Server ذخیره نمی‌شود. کد منقضی، یک‌بارمصرف و دارای محدودیت تلاش و ارسال مجدد است. هنگام verify باید `challengeId` همان درخواست همراه همان شماره ارسال شود؛ درخواست challenge جدید، challenge قبلی را supersede می‌کند. طول کد با `Identity:Otp:MinimumCodeLength` و `Identity:Otp:MaximumCodeLength` کنترل می‌شود و ارقام انگلیسی، فارسی یا عربی پیش از hash به ارقام ASCII تبدیل می‌شوند. نشست با Bearer token تصادفی کار می‌کند و فقط HMAC توکن در `identity.UserSessions` ذخیره می‌شود؛ logout همان نشست را revoke می‌کند.

انتخاب provider با کلید `Sms:Provider` انجام می‌شود. مقدار `Development` فقط در محیط‌های `Development` و `Testing` مجاز است؛ `DevelopmentOtpProvider` یک کد شش‌رقمی محلی می‌سازد، آن را در response یا log منتشر نمی‌کند و نگهداری موقت in-memory آن صرفاً برای توسعه و تست خودکار است. مقدار `Unavailable` درخواست را با خطای کنترل‌شده رد می‌کند. تست‌های خودکار هیچ پیامک پولی ارسال نمی‌کنند.

### کاربران تست و OTP توسعه

`Otp:Enabled` تنها کلید انتخاب OTP واقعی/Mock است. مقدار فایل‌های base، Development و Test
`false` است؛ Production و الگوی آن مقدار `true/false` دارند. Mock علاوه بر خاموش‌بودن Enabled به `Otp:AllowMockAuthentication=true` و محیط Development/Test/Testing نیاز دارد.
در Mock کد یا challenge واقعی ساخته نمی‌شود و Verify با هر مقدار کدِ دارای فرمت معتبر از مسیر session/refresh معمول عبور می‌کند؛ طول پیش‌فرض ۴ تا ۶۴ کاراکتر و بدون control character است. ترکیب `true/true` در تمام محیط‌ها رد می‌شود.
Production/Staging با OTP خاموش یا مجوز Mock، در startup رد می‌شوند؛ برای انتشار `Enabled=true` و
`AllowMockAuthentication=false` لازم است. `Identity:Otp:Mode=DevelopmentBypass` و فلگ‌های قدیمی فعال رد می‌شوند.
[تنظیمات، قرارداد، تست‌ها و گزارش آموزشی](docs/dev/CONFIGURABLE_OTP_FA.md).
برای سرور صرفاً آزمایشی از پروفایل `TestIis` و محیط `Test` طبق [راهنمای انتشار Mock OTP](docs/dev/SERVER_MOCK_OTP_FA.md) استفاده کنید؛ فایل Production در این محیط بارگذاری نمی‌شود و کانفیگ خصوصی اتصال/کلیدها باید در محیط مقصد تأمین شود.

برای Production از پروفایل `ProductionIis` استفاده کنید تا کانفیگ Mock وارد بسته نشود.
ساختار فایل‌های Test و Production باید دوطرفه برابر بماند؛ مقادیر محیطی، خصوصاً OTP، یکسان نیستند.
[گزارش و راهنمای اعتبارسنجی انتشار دو محیط](docs/production/BACKEND_RELEASE_READINESS_FA.md).

### سرویس OTP مدیریت‌شده MeliPayamak

`MeliPayamakOtpProvider` قرارداد OTP مدیریت‌شده را فراخوانی می‌کند:

```text
POST https://console.melipayamak.com/api/send/otp/{service-token}
Content-Type: application/json

{"to":"09121234567"}
```

در این قرارداد MeliPayamak کد را تولید و پیامک می‌کند و پاسخ JSON شامل `code` و `status` را به backend می‌دهد. MakanApp کد را به‌صورت string opaque دریافت، اعتبارسنجی و فوراً hash می‌کند؛ کد provider هرگز به frontend یا log نمی‌رود. شماره canonical مانند `+989121234567` فقط در adapter به `09121234567` تبدیل می‌شود. درخواست retry خودکار ندارد و timeout محدود است، زیرا timeout پس از side effect می‌تواند به معنی ارسال‌شدن پیامک و گم‌شدن response باشد. TTL مستندی از provider در دست نیست؛ بنابراین lifetime پنج‌دقیقه‌ای فعلی Makan حفظ شده است.

تنظیمات غیرمحرمانه commit‌شده:

```json
{
  "Sms": {
    "Provider": "MeliPayamakOtp",
    "MeliPayamakOtp": {
      "BaseUrl": "https://console.melipayamak.com",
      "TimeoutSeconds": 10
    }
  }
}
```

مقادیر محرمانه را برای `MakanApp.Api` با User Secrets ثبت کنید:

```powershell
$keyBytes = New-Object byte[] 48
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($keyBytes)
$identityKey = [Convert]::ToBase64String($keyBytes)
dotnet user-secrets set "Identity:SecurityKey" $identityKey --project .\MakanApp.Api\MakanApp.Api.csproj | Out-Null
[Array]::Clear($keyBytes, 0, $keyBytes.Length)
$rng.Dispose()
Remove-Variable identityKey
dotnet user-secrets set "Sms:Provider" "MeliPayamakOtp" --project .\MakanApp.Api\MakanApp.Api.csproj
dotnet user-secrets set "Sms:MeliPayamakOtp:ServiceToken" "<SERVICE_TOKEN>" --project .\MakanApp.Api\MakanApp.Api.csproj
```

یا در محیط استقرار از متغیرهای زیر استفاده کنید:

```text
Identity__SecurityKey=<stable-secret-at-least-32-UTF8-bytes>
Sms__Provider=MeliPayamakOtp
Sms__MeliPayamakOtp__BaseUrl=https://console.melipayamak.com
Sms__MeliPayamakOtp__ServiceToken=<secret>
Sms__MeliPayamakOtp__TimeoutSeconds=10
```

`ServiceToken` و `Identity:SecurityKey` پایدار هنگام انتخاب `MeliPayamakOtp` در startup اجباری‌اند. کد برگشتی provider با `Identity:SecurityKey` به‌صورت HMAC محافظت می‌شود؛ تغییر یا تصادفی‌شدن این کلید بین request و verify باعث نامعتبرشدن challenge می‌شود. `ServiceToken` بخشی محرمانه از path درخواست است. logging پیش‌فرض typed `HttpClient` برای این client حذف شده و adapter نیز URI، token، کد برگشتی، body خام یا شماره کامل را log نمی‌کند. تنظیمات قدیمی `Username`، `Credential`، `From` و endpoint `rest.payamak-panel.com` دیگر برای OTP استفاده نمی‌شوند و حذف شده‌اند.

برای نگه‌داشتن provider محلی:

```text
Sms:Provider=Development
```

Smoke test زنده خودکار نیست و در `dotnet test` اجرا نمی‌شود. بعد از تنظیم secretها، اجرای API و تعیین صریح شماره آزمایشی، می‌توان آن را به‌صورت opt-in اجرا کرد:

```powershell
$env:MELIPAYAMAK_OTP_LIVE_TEST = "true"
$env:MELIPAYAMAK_OTP_LIVE_TEST_PHONE = "<explicit-test-phone>"
if ($env:MELIPAYAMAK_OTP_LIVE_TEST -ne "true" -or [string]::IsNullOrWhiteSpace($env:MELIPAYAMAK_OTP_LIVE_TEST_PHONE)) { throw "Live OTP test is not explicitly enabled." }
$body = @{ phoneNumber = $env:MELIPAYAMAK_OTP_LIVE_TEST_PHONE } | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "https://localhost:7063/api/v1/auth/otp/challenges" -ContentType "application/json" -Body $body
```

این عملیات ممکن است هزینه پیامک داشته باشد. شماره آزمایشی، credential یا فایل `.env` حاوی secret را commit نکنید.

کلید `Identity:SecurityKey` باید خارج از Development/Testing و نیز هنگام استفاده از `MeliPayamakOtp` در هر محیط، از secret store تأمین شود و حداقل ۳۲ بایت UTF-8 داشته باشد. فقط provider محلی Development/Testing می‌تواند بدون این تنظیم از کلید تصادفی process استفاده کند؛ در آن حالت نشست‌ها و challengeهای OTP بعد از restart معتبر نمی‌مانند.

درخواست OTP علاوه بر محدودیت پایدار مبتنی بر شماره تلفن، policy داخلی ASP.NET Core مبتنی بر IP دارد. policy مبتنی بر IP در این مرحله in-memory و تک-instance است؛ استقرار چند-instance در آینده به rate limiter توزیع‌شده نیاز دارد.

## سازمان، عضویت، دعوت و فضای کاری

مدل‌های `Organization`، `OrganizationPerson`، `Membership`، `RoleAssignment` و `Invitation` در schema با نام `organization` نگهداری می‌شوند. `OrganizationPerson` رکورد سازمانی یک `identity.Person` است، `UserId` ندارد و اجازه می‌دهد شخص بدون حساب کاربری در یک یا چند سازمان رکورد مستقل داشته باشد. نقش سازمانی به عضویت تعلق دارد و از چهار مقدار پایدار `Student`، `Teacher`، `Parent` و `Manager` استفاده می‌کند؛ هیچ نقش سراسری روی User ذخیره نمی‌شود.

| متد | مسیر | نیاز به ورود |
|---|---|---|
| `GET` | `/api/v1/workspaces/me` | بله |
| `POST` | `/api/v1/workspaces/select` | بله |
| `GET` | `/api/v1/workspaces/current` | بله |
| `GET` | `/api/v1/invitations` | بله |
| `POST` | `/api/v1/invitations/{invitationId}/accept` | بله |
| `POST` | `/api/v1/invitations/{invitationId}/decline` | بله |

فضای شخصی مستقل از عضویت سازمانی همیشه در دسترس است. فضای سازمانی فقط از عضویت فعال، سازمان فعال و نقش فعال ساخته می‌شود. انتخاب فضا در همان `UserSession` ثبت می‌شود و در هر resolve مجدداً سمت سرور اعتبارسنجی می‌شود؛ شناسه سازمان یا نقش ارسالی Client به‌تنهایی مجوز نیست.

پذیرش دعوت در transaction با isolation سطح `Serializable` و lockهای SQL Server انجام می‌شود و تکرار پذیرش همان اثر قبلی را برمی‌گرداند. filtered unique indexها از عضویت فعال و نقش فعال تکراری جلوگیری می‌کنند و `rowversion` روی رکوردهای قابل تغییر تعارض stale write را آشکار می‌کند.

## سرپرست و بافت والد/فرزند

`GuardianRelation` در schema با نام `guardian` کاربر سرپرست را در محدوده همان سازمان به `OrganizationPerson` فراگیر متصل می‌کند. فقط رابطه `Active`، فضای سازمانی معتبر و نقش فعال `Parent` دسترسی می‌دهند؛ بنابراین نقش والد به‌تنهایی مجوز مشاهده همه فراگیران سازمان نیست. انتخاب فرزند در `UserSession.SelectedSubjectOrganizationPersonId` ذخیره می‌شود و در هر resolve دوباره رابطه، سازمان و وضعیت فراگیر بررسی می‌شوند.

| متد | مسیر | نیاز به ورود |
|---|---|---|
| `GET` | `/api/v1/guardian/children` | بله؛ فضای سازمانی با نقش Parent |
| `POST` | `/api/v1/guardian/children/{organizationPersonId}/select` | بله؛ رابطه فعال هم‌سازمانی |
| `GET` | `/api/v1/guardian/relations/{organizationPersonId}` | بله؛ رابطه فعال هم‌سازمانی |

در این مرحله endpoint عمومی برای ساخت یا مدیریت `GuardianRelation` وجود ندارد. migration با نام `AddGuardianRelations` جدول `guardian.GuardianRelations`، FK ترکیبی هم‌سازمانی، filtered unique index رابطه فعال و `rowversion` را ایجاد می‌کند. مجوزهای جزئی مشاهده نمره، حضور و غیاب، گزارش و ارتباطات به مرحله‌های بعدی مدل‌های آموزشی موکول شده‌اند.

## زیرساخت آموزشی

مدل‌های `AcademicPeriod`، `Course`، `Class`، `Enrollment` و `TeacherAssignment` در schema با نام `academic` نگهداری می‌شوند. ثبت‌نام به `OrganizationPerson` متصل است تا فراگیر بدون حساب کاربری نیز قابل مدیریت باشد؛ انتساب معلم به `Membership` فعال دارای نقش `Teacher` متصل است. FKهای ترکیبی، هم‌سازمانی بودن منابع را در خود SQL Server enforce می‌کنند و filtered unique indexها از ثبت‌نام فعال یا انتساب فعال تکراری جلوگیری می‌کنند.

عملیات نوشتن این مرحله به فضای سازمانی فعال با نقش `Manager` نیاز دارند. ظرفیت کلاس داخل transaction کوتاه `Serializable` و با lockهای `UPDLOCK, HOLDLOCK` کنترل می‌شود؛ بنابراین درخواست‌های هم‌زمان نمی‌توانند از آخرین صندلی عبور کنند. پایان ثبت‌نام یا انتساب، رکورد تاریخی را حذف یا بازنویسی نمی‌کند.

| متد | مسیر | مجوز |
|---|---|---|
| `POST` | `/api/v1/academic/periods` | Manager سازمان فعلی |
| `POST` | `/api/v1/academic/courses` | Manager سازمان فعلی |
| `POST` | `/api/v1/academic/classes` | Manager سازمان فعلی |
| `GET` | `/api/v1/academic/classes` | Manager: سازمان فعلی؛ Teacher: کلاس‌های منتسب؛ Student: کلاس‌های ثبت‌نام‌شده |
| `POST` | `/api/v1/academic/classes/{classId}/enrollments` | Manager سازمان فعلی |
| `POST` | `/api/v1/academic/classes/{classId}/enrollments/{enrollmentId}/end` | Manager سازمان فعلی |
| `POST` | `/api/v1/academic/classes/{classId}/teachers` | Manager سازمان فعلی |
| `POST` | `/api/v1/academic/classes/{classId}/teachers/{teacherAssignmentId}/end` | Manager سازمان فعلی |

خواندن کلاس‌های فرزند برای نقش `Parent` عمداً در این مرحله ارائه نشده است و تا اضافه‌شدن read model امن مبتنی بر Guardian context با خطای کنترل‌شده رد می‌شود.

## ارزیابی و انتشار نمره تکلیف

هر `AssignmentVersion` سقف نمره مستقل و اجباری `MaxScore decimal(9,2)` دارد. این مقدار هنگام ساخت/ویرایش Draft صریحاً دریافت می‌شود، SQL Default ندارد و پس از انتشار نسخه قابل تغییر درجا نیست. فقط `SubmissionAttempt` با وضعیت `Submitted` قابل ارزیابی است.

`EvaluationRevision` پیش‌نویس ارزیابی را از `GradeRelease` جدا نگه می‌دارد. ذخیره نمره یا بازخورد به معنی انتشار نیست. اصلاح نتیجه منتشرشده یک revision تازه با دلیل اصلاح می‌سازد؛ revision قبلی حذف یا بازنویسی نمی‌شود. `rowversion` و تراکنش کوتاه `Serializable` جلوی overwrite خاموش و انتشار هم‌زمان تکراری را می‌گیرند.

| متد | مسیر | مجوز/کاربرد |
|---|---|---|
| `GET` | `/api/v1/academic/evaluations/queue` | Manager سازمان یا Teacher دارای `TeacherAssignment` فعال |
| `GET` | `/api/v1/academic/submission-attempts/{attemptId}/evaluation/submission` | مشاهده پاسخ نهایی برای ارزیاب مجاز |
| `GET` | `/api/v1/academic/submission-attempts/{attemptId}/evaluation` | مشاهده revision فعلی توسط ارزیاب مجاز |
| `PUT` | `/api/v1/academic/submission-attempts/{attemptId}/evaluation` | ساخت یا ذخیره Draft ارزیابی با `rowversion` |
| `POST` | `/api/v1/academic/submission-attempts/{attemptId}/evaluation/release` | انتشار صریح و idempotent نتیجه |
| `POST` | `/api/v1/academic/submission-attempts/{attemptId}/evaluation/corrections` | ساخت Draft اصلاحی با دلیل اجباری |
| `GET` | `/api/v1/academic/submission-attempts/{attemptId}/result` | نتیجه منتشرشده برای Student مالک attempt |
| `GET` | `/api/v1/academic/submission-attempts/{attemptId}/guardian-result` | نتیجه منتشرشده والد در Guardian context معتبر |

سه داده `LearnerFeedback`، `GuardianVisibleFeedback` و `TeacherPrivateNote` قراردادهای جدا دارند. DTO دانش‌آموز فقط بازخورد دانش‌آموز و DTO والد فقط بازخورد مجاز والد را دارد؛ `TeacherPrivateNote` در هیچ‌کدام serialize نمی‌شود.

## پیام‌رسانی مستقیم

ماژول `Messaging` زیرساخت پایدار گفت‌وگوی مستقیم دو `User` را در Scope شخصی یا سازمانی فراهم می‌کند. زوج کاربران به شکل canonical ذخیره می‌شود؛ بنابراین A+B و B+A در Scope یکسان یک Conversation هستند. Scope سازمانی فقط از `AccessContext` معتبر نشست تعیین می‌شود و Client نمی‌تواند `OrganizationId` را به‌عنوان مجوز تحمیل کند.

Direct جدید طبق تصمیم 2026-12-04 همیشه سراسریِ همان دو حساب است، حتی با انتخاب Workspace/Scope سازمانی؛ نقش، مدرسه، کلاس، رابطهٔ آموزشی، اشتراک، مخاطب یا آنلاین‌بودن مقصد شرط نیست. Profile، Privacy انتخابی، Block و Safety معتبر لازم‌اند. Direct سازمانی قدیمی، گروه/کانال و منبع رسمی ACL جاری خود را حفظ می‌کنند؛ Guardian حق مرور خصوصی ندارد. [قرارداد جاری پیام‌رسان](docs/product/MESSAGING_POLICY_20261101_FRONTEND_HANDOFF_FA.md).

| متد | مسیر | کاربرد |
|---|---|---|
| `POST` | `/api/v1/conversations/direct` | ساخت یا resolve گفت‌وگوی مستقیم |
| `GET` | `/api/v1/conversations` | فهرست گفت‌وگوهای مجاز User |
| `GET` | `/api/v1/conversations/{conversationId}/messages` | تاریخچه پایدار بر اساس Sequence |
| `POST` | `/api/v1/conversations/{conversationId}/messages` | ارسال پایدار و retry-safe پیام متن |

`ClientMessageId` همراه با Conversation و Sender کلید idempotency است. retry با محتوای یکسان همان receipt را برمی‌گرداند و استفاده از همان شناسه برای متن متفاوت رد می‌شود. `Sequence` و `SentAtUtc` سمت سرور و داخل transaction SQL Server تخصیص می‌یابند. `Sent` فقط commit موفق در SQL Server است؛ `Delivered` با ACK صریح کلاینت و `Read` با cursor خواندن participant ثبت می‌شوند. SignalR فقط اعلان سبک می‌فرستد و بازیابی قطعی از Delta API انجام می‌شود.

برای اعمال migration روی database مجاز و ایزوله:

~~~powershell
dotnet tool restore
dotnet tool run dotnet-ef database update --project MakanApp.Infrastructure/MakanApp.Infrastructure.csproj --startup-project MakanApp.Infrastructure/MakanApp.Infrastructure.csproj
~~~

این فرمان را روی Production یا database عادی توسعه بدون فرایند migration مصوب اجرا نکنید.

## Restore، build و test

از ریشه workspace اجرا کنید:

~~~powershell
dotnet restore MakanApp.sln
dotnet build MakanApp.sln --configuration Debug --nologo
dotnet test MakanApp.sln --configuration Debug --nologo
~~~

- Unit Tests علاوه بر قواعد Identity و Organization، lifecycle رکوردهای `OrganizationPerson` و `GuardianRelation`، مدل‌های Academic/Assessment/Commerce و قواعد Domain و eligibility در Messaging را بررسی می‌کنند.
- Integration Tests migration واقعی، endpointهای Identity/Profile/Organization/Guardian/Academic/Assessment/Messaging/Commerce، Outbox، SignalR، Delta Sync، حریم خصوصی، tenant isolation، idempotency و concurrency را روی LocalDBهای اختصاصی با نام GUIDدار و guard صریحِ اتصال بررسی می‌کنند؛ Schema پیش از Host آماده و Host پیش از پاک‌سازی دیتابیس موقت متوقف می‌شود؛ EF Core InMemory استفاده نمی‌شود.
- Architecture Tests جهت وابستگی Onion و نبود EF Core/ASP.NET Core در لایه‌های داخلی را enforce می‌کنند.

## اجرا

~~~powershell
dotnet run --project MakanApp.Api/MakanApp.Api.csproj --configuration Debug --launch-profile https
~~~

~~~text
https://localhost:7063/health
https://localhost:7063/swagger
https://localhost:7063/openapi/v1.json
~~~

## گروه و کانال پیام‌رسانی — STEP 7B

Group و Channel نوع‌های فعال `Conversation` هستند. ساخت آن‌ها با `ClientOperationId` retry-safe است و نقش‌های `Owner`، `Admin` و `Member`، خروج/حذف عضو، انتقال مالکیت با پذیرش مقصد و archive را پشتیبانی می‌کنند. همه اعضای فعال Group می‌توانند پیام بفرستند؛ در Channel فقط Owner/Admin منتشر می‌کنند.

مسیرهای مدیریت زیر به API اضافه شده‌اند:

- `POST /api/v1/conversations/groups`
- `POST /api/v1/conversations/channels`
- `GET /api/v1/conversations/{conversationId}`
- `POST /api/v1/conversations/{conversationId}/members`
- `DELETE /api/v1/conversations/{conversationId}/members/{userId}`
- `POST /api/v1/conversations/{conversationId}/leave`
- `PATCH /api/v1/conversations/{conversationId}/members/{userId}/role`
- `POST /api/v1/conversations/{conversationId}/ownership-transfers`
- `POST /api/v1/conversations/{conversationId}/ownership-transfers/{transferId}/accept`
- `POST /api/v1/conversations/{conversationId}/ownership-transfers/{transferId}/decline`
- `POST /api/v1/conversations/{conversationId}/archive`

جزئیات تصمیم‌های امنیتی، integrity دیتابیس و محدودیت‌های این مرحله در `docs/architecture/STEP_7B_GROUP_CHANNEL_MANAGEMENT.md` ثبت شده است. هر عبارت قدیمی مبنی بر پیاده‌سازی‌نشدن Group/Channel با این بخش منسوخ است. provisioning خودکار `SystemManagedAcademic` و قابلیت‌های realtime همچنان خارج از محدوده STEP 7B هستند. دیتابیس integration test فعلی `MakanApp_AdvancedMessaging_IntegrationTests_Step7C` است.

## پیام‌رسانی پیشرفته — STEP 7C

پیام‌های `Text`، `Image`، `Video`، `Voice` و `File` روی مدل واحد `Message` اجرا می‌شوند. ویرایش با `rowversion` و جدول `MessageRevisions` تاریخچه را حفظ می‌کند؛ حذف نیز به‌جای پاک‌کردن ردیف، tombstone امن می‌سازد. Reply، Forward محدود به Scope مجاز، واکنش محدود، منشن Participant فعال، سنجاق نقش‌محور و مرور رسانه‌های مجاز پشتیبانی می‌شوند.

پیوست‌ها از زیرساخت مشترک `FileAsset` استفاده می‌کنند. binding پیام فایل را retained می‌کند و دانلود دریافت‌کننده علاوه بر وضعیت فایل، دسترسی جاری به Message/Conversation را بررسی می‌کند. جزئیات مدل، endpointها، constraintها و محدودیت‌های مرحله در `docs/architecture/STEP_7C_ADVANCED_MESSAGING.md` ثبت شده است.

## همگام‌سازی و realtime پیام‌رسانی — STEP 7D

هر Conversation دو جریان مستقل دارد: `MessageSequence` ترتیب تاریخچه پیام را نگه می‌دارد و `ChangeSequence` تغییرات قابل بازیابی مانند ساخت، ویرایش و حذف پیام، واکنش، سنجاق و عضویت را مرتب می‌کند. mutation، `ChangeEvent` و پیام `RealtimeOutbox` در یک transaction ثبت می‌شوند. Dispatcher فقط بعد از commit یک invalidation سبک SignalR می‌فرستد؛ بنابراین SQL Server مرجع حقیقت باقی می‌ماند و event ازدست‌رفته با Delta قابل بازیابی است.

- `GET /api/v1/conversations/{conversationId}/changes`
- `POST /api/v1/conversations/{conversationId}/read`
- `POST /api/v1/conversations/{conversationId}/delivered`
- Hub: `/hubs/messaging`

cursorهای Delivered و Read به‌صورت monotonic و participant-level ذخیره می‌شوند و summary گفت‌وگو `UnreadCount` را از پیام‌های خوانده‌نشده دیگران محاسبه می‌کند. هر Delta request و Hub subscription دسترسی جاری و session را دوباره بررسی می‌کند. جزئیات transaction، Outbox، reconnect، retention و محدودیت scale-out در `docs/architecture/STEP_7D_MESSAGING_REALTIME_SYNC.md` ثبت شده است. Migration جاری Messaging برابر `AddMessagingRealtimeAndSync` و دیتابیس integration test ایزوله برابر `MakanApp_MessagingSync_IntegrationTests_Step7D` است.

Search، Block و Report پس از STEP 7D اضافه شده‌اند و در راهنمای API توضیح داده شده‌اند. Moderation، Push provider و صف mutation سمت کلاینت همچنان خارج از محدوده‌اند.

## Visual Studio

1. `MakanApp.sln` را باز کنید.
2. `MakanApp.Api` را Startup Project قرار دهید.
3. پیکربندی `Debug / Any CPU` و پروفایل `https` را انتخاب کنید.
4. Solution را build و اجرا کنید.
5. `/health` یا Swagger UI را بررسی کنید.

## محدودیت‌ها و مرز شواهد

پرداخت Runtime، Paid Provisioning، Store Billing و Push بیرونی در این انتشار Deferred هستند؛ آموزش PersonalClass با Feature flag مستقل خاموش است. Library برای دانلود/AI عمومی بسته می‌ماند. اجرای حذف حساب و terminal cleanup به تنظیم صریح مصوب نیاز دارند. Approval انسانی رسانه موجود است؛ اسکن خودکار جامع AV/CDR ادعا نمی‌شود.

AI/Knowledge و Source lifecycle پیاده شده‌اند؛ Chat عمومی، RAG مجاز، History و SSE عمومی قراردادهای جدا دارند. RAG Streaming پشتیبانی رسمی upstream ندارد. محدودیت چند replica/backplane، Load/SLO، TLS/Restore و پذیرش مقصد از تست محلی قابل نتیجه‌گیری نیست. [وضعیت جاری](docs/CURRENT_PROJECT_STATUS.md) و [آمادگی](docs/production/PRODUCTION_READINESS.md) را بخوانید.
