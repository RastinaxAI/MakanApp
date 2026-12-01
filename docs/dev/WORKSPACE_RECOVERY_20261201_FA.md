# بازیابی Workspace و آمادگی توسعه — PHASE 00

تاریخ: `2026-12-01`؛ سورس مبنا: `80ecab57fcf302948c37b07b1ecea0ff7ff60bbc`.
این گزارش بررسی رایانهٔ توسعه است؛ پذیرش Runtime سرور یا تکمیل قابلیت‌های سند AI نیست.

## ۱. خلاصهٔ مرحله

پس از Clone تازه، مسیر معتبر پروژه `D:\Project\MakanApp` است. مخزن ابتدا روی `main@c4738bab71e26a97f591163798738cb5502f3e24` و پاک بود؛ پس از Fetch و مقایسه، به شاخهٔ موجود `feature/product-v6-backend-alignment` با upstream متناظر منتقل شد. Local و Remote دقیقاً روی Commit مورد انتظار بودند؛ Merge، Reset یا بازنویسی تاریخچه لازم نشد.

Solution، ابزارها، SDK، LocalDB و اسناد بازیابی شدند. تنظیمات خصوصی دو محیط و خروجی‌های قدیمی انتشار بازیابی نشدند؛ مقدار خصوصی ساخته یا از محیط دیگر کپی نشده است.

## ۲. معماری و ساختار واقعی

چهار پروژهٔ `MakanApp.Domain`، `MakanApp.Application`، `MakanApp.Infrastructure` و `MakanApp.Api` مستقیماً کنار `MakanApp.sln` هستند. سه پروژهٔ تست در `tests/` و پروژهٔ `tools/organization/MakanApp.OfficialSpacesMaintenance` هم عضو Solution هستند. دو Probe AI/Knowledge و ابزار DocumentationSnapshot بیرون Solution و نسخه‌بندی‌شده‌اند. همهٔ ۱۱ پروژهٔ کشف‌شده `net9.0` هستند.

Onion، Modular Monolith، Controller، EF Core 9.0.5 و SQL Server تغییر نکردند. Domain ← Application ← Infrastructure و وابستگی‌های مجاز Api با تست Architecture بررسی شدند؛ هیچ لایه یا dependency جدید به محصول اضافه نشده است.

## ۳. فایل‌های مهم ایجادشده

- همین گزارش: وضعیت قابل تکرار Clone تازه و محدودیت‌های بازیابی.
- `docs/ai-handoff/MakanApp_AI_Backend_Context_Access_Handoff_FA.pdf`: کپی بایت‌به‌بایت سند مرجع ۲۰صفحه‌ای مورخ ۳۰ نوامبر؛ از Downloads محلی خوانده شد. SHA-256: `18cc2d66db02076d1909df8e001023844bcdaabfc12969d2b0c0ca6e454a7e40`. سند هدف رفتار است؛ اثبات پیاده‌سازی نیست.
- `docs/database-current-structure.html` و `.pdf`: خروجی‌های محلی و ignored از Markdown موجود؛ با ابزار رسمی بازتولید شدند و وارد Commit نمی‌شوند. PDF شامل ۲۴۳ صفحه است؛ لینک‌ها، bookmarkها، متن بیرون صفحه و تطابق SHA منبع کنترل شدند.

شواهد و ابزار بررسی موقت فقط در `.artifacts/phase00-recovery-20261201-80ecab5` و ignored هستند؛ مقدار Secret یا بدنهٔ خصوصی AI در آن‌ها ذخیره نشده است. پشتیبان‌گیری و نگهداری این خروجی‌های خصوصی جای Git نیست.

## ۴. فایل‌های مهم تغییرکرده

`AGENTS.md` و بخش مسیرهای `README.md` فقط برای Root/Solution واقعی اصلاح شدند؛ تمام قواعد موجود محفوظ‌اند. لینک این گزارش به README اضافه شد. فهرست `docs/documentation-inventory.csv` فقط برای دو سند جدید تکمیل شد. کد، تنظیمات Runtime، Solution، وابستگی‌ها و Migrationها تغییر نکردند.

اسکریپت‌های اجرایی از مسیر نسبی یا `PSScriptRoot` استفاده می‌کنند و وابستگی اجرایی به Root قدیمی ندارند. مسیرها و نتایج موجود در گزارش‌های تاریخی به‌عنوان شاهد همان تاریخ حفظ شدند؛ آن مسیرها دستور اجرای Workspace امروز نیستند.

## ۵. جریان واقعی بررسی

`git fetch/status` → مقایسهٔ شاخه‌ها و SHA → SHA-256 تمام ۲۴۶۳ فایل tracked → Restore/Build → Factory تست و LocalDB ایزوله → Unit/Integration/Architecture → بررسی metadata با `DocumentationSnapshot` → اعتبارسنجی اسناد → بازبینی و Git.

بررسی Configuration با `ConfigurationBuilder` و Validatorهای موجود `OtpAuthenticationOptions`، `MeliPayamakOtpOptions` و `ProductionConfigurationValidator` انجام شد؛ میزبان واقعی اجرا نشد، اتصال SQL عادی باز نشد و پیامک ارسال نشد. هیچ HTTP business flow جدیدی در این مرحله پیاده‌سازی نشده است.

## ۶. دیتابیس

مدل طراحی ۱۵۳ جدول و ۷۸ Migration دارد؛ آخرین مورد `20261122085930_AddMessagingMediaReviews` است. `HasPendingModelChanges()` بدون اتصال SQL برابر false بود. Migration جدید، تغییر PK/FK/Index/Constraint یا RowVersion نداریم.

LocalDB `MSSQLLocalDB` موجود و قابل شروع بود. فقط fixtureهای ایزولهٔ Integration، Migrationهای خودکار و lifecycle ساخت/حذف دیتابیس موقت خودشان را اجرا کردند. وجود `MakanApp` در فهرست master همان LocalDB مشاهده شد؛ داده و schema آن بررسی یا تغییر نکرد. وضعیت دیتابیس‌های دیگر یا سرور از این مشاهده نتیجه نمی‌شود. پاک‌سازی عمومی دیتابیس‌های قدیمی انجام نشد.

## ۷. Endpointها و مرز شبکه

API جدیدی اضافه یا تغییر نکرد. فقط روی Origin عمومی مصوب اسناد، TCP443 و `GET /api/v1/health` و `GET /api/v1/ready` بررسی شدند: TCP موفق و هر دو HTTP200. بدنه‌ها ذخیره نشدند؛ JWT، inference و آزمون Auth اجرا نشد. این شاهد، پذیرش Context Hydration یا AI E2E نیست.

URL باقی‌ماندهٔ AI در User Secrets، Loopback است و AI/Knowledge توسعه غیرفعال‌اند. مقدار موجود دست‌نخورده ماند؛ سلامت Origin عمومی با کانفیگ مؤثر Runtime یکی فرض نشده است.

## ۸. مفاهیم فنی استفاده‌شده

SDK 9.0.300 و Runtime9 موجودند؛ SDK پیش‌فرض نصب‌شده 10.0.401 است و TargetFrameworkها همچنان net9.0 هستند. EF سراسری8.0.28 حفظ شد؛ `dotnet tool restore` از manifest موجود، EF محلی9.0.5 را بازیابی کرد. وابستگی‌های نسخه‌ثابت ابزار اسناد فقط داخل `.artifacts` نصب شدند.

User Secrets پروژه باقی مانده و در Development قابل Load است؛ fingerprint فایل برای کنترل عدم تغییر، فقط در manifest خصوصی ثبت شد. Test/Production به‌صورت پیش‌فرض User Secrets توسعه را نمی‌خوانند. Clone، فایل‌های ignored یا دیتابیس‌ها را بازیابی نمی‌کند.

## ۹. تصمیم‌های این مرحله

Development از منابع امن موجود استفاده می‌کند. فایل Test/Production از روی template یا دادهٔ تاریخی چت قابل اجرا ساخته نشد؛ هویت پایدار، شمارهٔ واقعی و credential حدس زده نشد. Storage توسعه موجود است؛ مسیر Test موجود و مسیر Production مصوب در این رایانه موجود نیست. هیچ داده‌ای به مسیر مشترک یا محیط مقابل منتقل نشد.

سیاست‌های جاری حفظ شدند: Age-based product gating خاموش؛ Enforcement تجاری و Quota خاموش؛ AI Unmetered؛ Service Auth هر دو سرویس false؛ MediaReview دستی؛ ACL، Privacy، Block، Moderation و Child Safety برقرار. Payment/Push Deferred باقی ماندند.

## ۱۰. تست‌ها

تست جدیدی برای تغییر صرفاً مستنداتی ساخته نشد. مجموعه‌های واقعی موجود از HEAD فعلی اجرا شدند؛ Providerها و ورودی‌ها fixture هستند و SMS واقعی ارسال نشد. Unit قواعد خالص، Integration رفتار HTTP/SQL/مجوز/هم‌زمانی و Architecture جهت وابستگی‌ها را می‌سنجد.

| مجموعه | Passed | Failed | Skipped |
|---|---:|---:|---:|
| Unit | 1499 | 0 | 0 |
| Integration | 2274 | 0 | 0 |
| Architecture | 16 | 0 | 0 |
| مجموع xUnit | 3789 | 0 | 0 |

۱۴ آزمون Python ابزار اسناد نیز موفق شدند. Validation اسناد ابتدا به‌دلیل HTML محلیِ مفقود متوقف شد؛ پس از بازتولید HTML/PDF از منبع tracked، با صفر لینک شکسته و صفر اختلاف Enum و تطابق هر چهار کتاب PDF/HTML موفق شد. هیچ تستی حذف یا غیرفعال نشد.

## ۱۱. Validation

Restore و Build اولیه/نهایی Release موفق؛ در هر دو Build، Warning=0 و Error=0. هر دو دور کامل شامل 3789 تست xUnit موفق با صفر Failed/Skipped بودند (1499 Unit، 2274 Integration، 16 Architecture). شمارش دور نهایی هم از رویدادهای هر تست و هم از Total/Passed مستقل VSTest تطبیق داده شد. هر دو Probe موجود فقط Build شدند و هر دو صفر Warning/Error داشتند. EF محلی9.0.5 اجرا و تطابق مدل/۷۸ Migration بدون SQL تأیید شد. نتیجهٔ Commit/Push و SHA نهایی پس از تکمیل Git در گزارش نهایی اعلام می‌شوند.

قابلیت Load تنظیمات Development تأیید شد؛ این نتیجه، اجرای میزبان روی دیتابیس عادی یا صحت credential ملی‌پیامک را اثبات نمی‌کند. تست زندهٔ مدل، SQL مقصد و Deployment انجام نشده‌اند.

## ۱۲. Git

Snapshot خصوصی پیش از تغییر برای ۲۴۶۳ فایل tracked و وضعیت پاک Git ثبت شد. User Secrets و سورس چهار لایه با Hash کنترل شدند. فقط اسناد کامل همین بازیابی وارد Commit می‌شوند؛ هیچ خروجی bin/obj، .artifacts، کانفیگ خصوصی یا تغییر ناتمام AI stage نمی‌شود. SHA نهایی، پیام Commit و نتیجهٔ Push/Remote verification در گزارش نهایی این مرحله اعلام می‌شوند.

## ۱۳. محدودیت‌های فعلی و موارد بازیابی‌نشده

- `MakanApp.Api/appsettings.Test.json` و `appsettings.Production.json` موجود نیستند. منابع امن محلی بررسی‌شده نسخه‌ای برای بازیابی نداشتند؛ User Secrets توسعه به آن‌ها کپی نشد.
- تنظیم‌های ضروریِ هر محیط: `ConnectionStrings:MakanDatabase`، `Identity:SecurityKey`، `Storage:RootPath`. Production علاوه بر آن، OTP واقعی، provider و `Sms:MeliPayamakOtp:ServiceToken` معتبر خودش و Hosting/CORS/ReverseProxy مصوب می‌خواهد. کلیدهای AI/Knowledge `Enabled` و `BaseUrl` فقط مطابق تصمیم فعال‌سازی همان محیط تعیین شوند؛ Service JWT با سیاست جاری لازم نیست. Merchant و credential Push برای قابلیت‌های Deferred مانع این نسخه نیستند.
- ابزارهای محلی `provider_diagnostic.py`، `run_exact_ai.py` و `test_provider_diagnostic.py` بازیابی نشدند؛ نسخه‌ای از رفتار ناتمام آن‌ها حدس زده نشد.
- `.artifacts` قدیمی، گزارش‌های untracked و بسته‌های Publish قدیمی پیدا نشدند؛ `.artifacts` فعلی فقط شواهد جدید این اجراست.
- سند جدید AI کامل خوانده و با `AiChatService.Preparation.cs` و تست `ChatAsync_UsesServerResolvedRoleAndOrganization` تطبیق داده شد: Context سازمانی هنوز Empty است و assertion موجود همین رفتار را تثبیت می‌کند. Context Builderهای نقش‌ها در سورس وجود دارند. این Gap در PHASE00 اصلاح نشده است.
- متن تفصیلی «پرامپت اصلی توسعه» برای تغییرات نمرهٔ آزمون، جست‌وجوی افراد و ممیزی Messenger در پیوست این مرحله نیست. رفتار/خطای مطلوب از عنوان‌ها حدس زده نمی‌شود.
- Publish آمادهٔ استقرار دو محیط، بدون تنظیمات خصوصی تأییدشده قابل تحویل نیست. هیچ بستهٔ ناقص، Ready اعلام نشده است.

## ۱۴. نکات آموزشی

1. شاخه و upstream را پیش از ادامهٔ یک Clone تازه بررسی کنید؛ برابری نام پوشه یا README شاهد HEAD نیست.
2. SDK، TargetFramework و Runtime سه مفهوم مستقل‌اند؛ ابزار EF محلی مانع وابستگی به نسخهٔ سراسری نامناسب می‌شود.
3. فایل ignored را Git برنمی‌گرداند؛ Secret هر محیط باید با مالکیت و منبع مشخص جدا بازیابی شود.
4. عبور Regression می‌تواند رفتار ناقص قدیمی را هم تثبیت کند؛ تست Empty Context شاهد تکمیل قابلیت نیست.
5. Snapshot مدل EF بدون SQL، تطابق مدل/مهاجرت را می‌سنجد؛ applied schema مقصد را ثابت نمی‌کند.
6. Health200 فقط همان probe را ثابت می‌کند؛ از آن موفقیت مدل، JWT یا E2E نتیجه نگیرید.
7. برای حذف وابستگی به دیسک قدیمی، ابزارها را از Root واقعی و مسیرهای نسبی اجرا کنید؛ شاهد تاریخی را بازنویسی نکنید.

## ۱۵. مسیر پیشنهادی مطالعه

`README.md` → `AGENTS.md` → `docs/project-context/00_CODEX_START_HERE.md` → `.config/dotnet-tools.json` → `MakanApp.Api/Properties/PublishProfiles` → `tests/MakanApp.IntegrationTests/MakanAppWebApplicationFactory.cs` → `tools/docs/MakanApp.DocumentationSnapshot/DocumentationSnapshot.cs` → PDF جدید Context Access → `MakanApp.Application/Ai/AiChatService.Preparation.cs` → `AiRoleContextBuilders.cs` و `AiContextProjection.cs` → `MakanApp.Infrastructure/Ai/EfAiScopeStore.cs` → تست‌های AI موجود.

## ۱۶. مرحلهٔ بعد

متن اصلی توسعه و معیارهای پذیرش دریافت شود؛ سپس Context Hydration با قرارداد فعلی، دادهٔ مجاز و bounded و هم‌رفتاری Chat/Stream پیاده شود. تنظیمات خصوصی دو محیط جداگانه از backup امنِ مورد تأیید مالک بازیابی شوند؛ فقدان آن‌ها مانع توسعه و fixtureهای ایزوله نیست، ولی مانع اعلام آمادگی Publish است.

```text
SERVER_CONNECTION=NOT_RUN
SERVER_MIGRATION_APPLY=NOT_RUN
IIS_DEPLOYMENT=NOT_RUN
TEST_DEPLOYMENT=NOT_RUN
PRODUCTION_DEPLOYMENT=NOT_RUN
MERGE_TO_MAIN=NOT_RUN
```
