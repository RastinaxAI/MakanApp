# گزارش ارتقا به .NET 10 LTS

مبنای شروع: `69cdbf6fc1ff007bf6892e282233d771226019dd`، شاخهٔ `feature/product-v6-backend-alignment`. ارتقا به دستور صریح مالک محصول انجام می‌شود؛ محدودیت .NET 9 در اسناد قدیمی برای وضعیت جاری superseded است. SQL Server، Controller API، Onion و Modular Monolith تغییر نکرده‌اند.

## نسخه و دامنه

۱۱ پروژهٔ واقعی، شامل پروژه‌های بیرون Solution، `net10.0` دارند. SDK پایدار `10.0.404` در `global.json` با `latestPatch` و بدون Preview تعیین شده است. Runtime/ASP.NET Core و EF Core مرتبط `10.0.15` هستند؛ Test SDK برابر `18.12.0` و ابزار `dotnet-ef` برابر `10.0.15` است. وابستگی‌های نامرتبط بدون نیاز ارتقا پیدا نکرده‌اند.

روی رایانهٔ این اجرا SDK جدید side-by-side در artifact خصوصی قرار گرفت؛ SDK/Hosting Bundle قبلی سیستم حذف نشد. برای بازسازی از Clone، همان SDK یا Patch سازگار feature band نصب شود؛ مسیر artifact خصوصی پیش‌نیاز دائمی مخزن نیست. Visual Studio سازگار با .NET 10، یعنی Visual Studio 2026 مطابق ماتریس SDK/IDE، یا VS Code/C# Dev Kit به‌روز لازم است؛ VS 2022 به‌تنهایی شاهد پشتیبانی هدف جدید نیست.

.NET 10 از نوع LTS است و پایان پشتیبانی منتشرشده `2028-11-14` است. منبع: [سیاست رسمی پشتیبانی](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) و [متادیتای انتشار 10.0](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json).

## سازگاری‌های واقعی رفع‌شده

1. OpenAPI از مدل قدیمی به `Microsoft.OpenApi` جدید منتقل شد. Referenceهای read-only با wrapper مناسب و مجموعه‌های initialize‌شده ویرایش می‌شوند. نسخهٔ سند در خانوادهٔ 3.0 حفظ می‌شود. Enumها مطابق serializer رشته‌ای می‌مانند؛ numeric خروجی به خاطر تحمل ورودی string به union نامناسب تبدیل نمی‌شود. wrapper nullable enum پس از reference resolution در سطح Document اصلاح می‌شود؛ قرارداد HTTP داده تغییر نمی‌کند.
2. خواندن FK تغییرناپذیر `PersonalClassId` در `LockPersonalClassSourcesAsync` زیر Serializable، S lock را تا تبدیل U/X نگه می‌داشت و SQL1205 واقعی بازتولید شد. `READCOMMITTEDLOCK` فقط برای همان کشف FK اعمال شد؛ قفل Class سپس Conversation، تراکنش Serializable و بازبینی مجوز جاری حفظ شدند. NOLOCK، افزایش Timeout یا Retry جدید اضافه نشد. Query plan نسخهٔ قبلی اندازه‌گیری نشده و علت تفاوت EF9/EF10 به‌صورت حدسی اعلام نمی‌شود.
3. fixture تست پیش از آماده‌شدن Schema میزبان/Worker را اجرا می‌کرد. اکنون Schema ایزوله پیش از Host آماده و Host پیش از حذف دیتابیس تست متوقف می‌شود. ConnectionString fixture به نمونهٔ خودش pin است؛ تغییر Environment فرایند نمی‌تواند Host فرزند را به مقصد دیگری هدایت کند. Probe مستقل قبل/بعد و تست Host isolation این رفتار را بررسی می‌کنند. Startup محصول Migration خودکار ندارد.
4. .NET 10 diagnostics خطای handled توسط `IExceptionHandler` را پیش‌فرض suppress می‌کند. callback صریح فقط در Development رفتار تشخیصی قبلی را حفظ می‌کند؛ برای محیط‌های دیگر همان رفتار پیش‌فرض جدید و لاگ/metric امن موجود می‌ماند. Status، ErrorCode، ProblemDetails و خطای unhandled به success تبدیل نشده‌اند. [تغییر رسمی diagnostics](https://learn.microsoft.com/aspnet/core/breaking-changes/10/exception-handler-diagnostics-suppressed?view=aspnetcore-10.0).
5. Binder جدید null آرایه را حفظ می‌کند؛ تست CORS اکنون Origin مؤثر و مقدار صریح هر slot را می‌سنجد. Assertهای HTTP، Auth، Header، Method، Allow-Credentials و allowlist حذف نشده‌اند و منطق Production CORS تغییر نکرده است. [تغییر رسمی Binder](https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/10.0/configuration-null-values-preserved).
6. ابزار ضبط لاگِ تست، Scope زنده را نگه می‌داشت و می‌توانست مالک درخواست را پس از Dispose نگه دارد. اکنون مقادیر enumerable همان لحظه Snapshot می‌شوند؛ هیچ مقدار لاگ، exception یا متن از تست نشت فیلتر نشده است. Probe WeakReference قبل از اصلاح retained=true و بعد از آن false بود. این شواهد، علت دو Error قدیمی Smoke را اثبات نمی‌کنند.
7. مورد C# جدید در آزمون فایل با خواندن بایت پیش از عملیات Span-compatible اصلاح شد؛ مسیر ابزار Maintenance با target جدید هماهنگ شد. تست‌ها حذف، Skip یا برای PASS ضعیف نشده‌اند.

## Validation

Checkpoint واقعی Framework: Restore و Build موفق با صفر Warning/Error؛ ۱۵۵۰ Unit + ۲۳۳۱ Integration + ۱۶ Architecture = ۳۸۹۷ تست، صفر Failed و صفر Skipped. Native process و collector هر دو exit=0 و fingerprint سورس در تمام اجرای ۲۲۴۷ ثانیه‌ای ثابت بود. این ROUND_1 است؛ هنوز جای ROUND_2 و ROUND_3 یا Smoke بسته را نمی‌گیرد.

نتیجهٔ سه اجرای مستقل در `TEST_RESULTS.txt` و `RELEASE_MANIFEST.json` بسته ثبت می‌شود. اجراهای ناموفق قبلی حفظ شده‌اند؛ موفقیت focused، جای Full Regression گزارش نمی‌شود. دو تست زیرساختی تازه Host isolation و Scope retention به Baseline اضافه شده‌اند. هیچ Migration تازه صرفاً برای تغییر شمارهٔ نسخه ایجاد نشده است.

تست SQL از دیتابیس‌های موقت و ایزوله استفاده می‌کند. هیچ Migration روی `MakanApp`، `MakanApp_Test` یا مقصد سرور توسط این Task اجرا نمی‌شود. Full SQL شامل Migrationهای تاریخی است؛ وجود `RemovePlatformMfa` اگر هنوز در مقصد Pending باشد به Backup/بازبینی عملیاتی نیاز دارد و non-destructive بودن تغییر Framework به معنی بی‌خطر بودن تمام تاریخچهٔ قبلی نیست.

## استقرار و محدودیت

هر دو بسته Framework-dependent و از یک Commit نهایی خواهند بود. Windows Server مقصد باید Runtime/Hosting Bundle سازگار .NET 10 x64 و ANCM داشته باشد؛ صحت نصب مقصد از Build محلی نتیجه نمی‌شود. Bundle قدیمی را بدون بررسی سایر برنامه‌ها حذف نکنید. [ماتریس سیستم‌عامل .NET 10](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md) و [راهنمای IIS](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0) مرجع بررسی اپراتورند.

Full Regression، Smoke باینری Publish و پذیرش واقعی سرور سه شاهد متفاوت‌اند. این Task مجوز Deploy، تغییر IIS، SQL مقصد یا Merge به main ندارد. کانفیگ خصوصی موجود بدون چاپ Secret حفظ می‌شود. اعتبار قالب اتصال با `Microsoft.Data.SqlClient` واقعی بررسی شده؛ parser قدیمی System.Data و بارگذاری facade به جای runtime assembly شاهد معتبر قالب جدید نبودند و تلاش‌های ابزار خصوصی در evidence محفوظ‌اند.


## اصلاح‌های تأییدشدهٔ قرارداد و ابزار SQL پس از Checkpoint

مقایسهٔ واقعی OpenAPI نشان داد nullable یک property می‌توانست Schema مشترک enum اجباری را نیز nullable کند؛ Schema مشترک اکنون non-null و wrapper اختیاری مستقل است. یک تست HTTP اضافه، OrganizationRole اجباری و AccessContext.activeRole اختیاری را هم‌زمان بررسی می‌کند. هیچ serializer دادهٔ واقعی تغییر نکرد.

Kestrel واقعی، بدنهٔ بیش از سقف ۶۴ KiB را با 500 UNEXPECTED_ERROR پاسخ می‌داد. نگاشت محدود BadHttpRequestException با StatusCode=413 اکنون REQUEST_TOO_LARGE/413 و Warning امن با correlation/trace می‌دهد؛ متن exception و internals منتقل نمی‌شوند. دو تست Production/Staging و تست TCP واقعی این مسیر را بررسی کردند. این خطا علت دو Error قدیمی Smoke اعلام نشده است.

EF 10 چند transaction در SQL خام تولید می‌کند. ابزار فایل با --no-transactions از EF، یک transaction یگانهٔ متعلق به خود اسکریپت می‌سازد؛ guard نشست تازه، XACT_ABORT، deferred compilation، کنترل @@TRANCOUNT و Rollback کامل حفظ شدند. تست 207 به batch واقعی backfill متصل است، نه به فرضِ شکست هر BEGIN. تزریق خطا پیش از COMMIT نهایی، بازگشت history، DDL و پیام قدیمی را ثابت می‌کند؛ هیچ Migration تاریخی عوض نشده است. منبع رفتار transaction: [COMMIT در SQL Server](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/commit-transaction-transact-sql?view=sql-server-ver17). ابزار EF 10.0.15 گزینهٔ --no-transactions را در help محلی تأیید کرد.

ROUND_2 واقعی: ۱۵۹۶ Unit + ۲۴۰۳ Integration + ۱۶ Architecture = ۴۰۱۵ تست، صفر Failed/Skipped؛ Restore و Build بدون Warning/Error. ROUND_3 مستقل روی Commit نهایی و Smoke دو Publish در Manifest نهایی گزارش می‌شوند؛ این جمله به‌تنهایی ادعای اجرای آن‌ها نیست.
