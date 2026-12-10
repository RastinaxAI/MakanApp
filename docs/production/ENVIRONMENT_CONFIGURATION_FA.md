# قرارداد نهایی کانفیگ Test و Production

تصمیم قطعی مالک در 2026-12-07، مبنا `7ffc5cb135dae807eeda08303cab72ce2c6e31d1`. این سند سیاست مطلوب و روش بررسی است؛ نتیجهٔ واقعی Build/Test/Smoke/اتصال upstream در Reports و Manifest تاریخ‌دار Release ثبت می‌شود. Snapshotهای قدیمی با Production AI خاموش، تاریخچه‌اند.

| کلید | Test | Production |
|---|---|---|
| Environment | Test | Production |
| AiService:Enabled | true | true |
| AiKnowledge:Enabled | true | true |
| AiService:UseServiceAuthentication | false | false |
| AiKnowledge:UseServiceAuthentication | false | false |
| Otp:Enabled | false | true |
| Otp:AllowMockAuthentication | true | false |
| Swagger:Enabled | true | true |
| Commerce:EnforcementEnabled | false | false |
| AiUsage:Mode | Unmetered | Unmetered |
| Payments:Provider | Unavailable؛ Deferred | Unavailable؛ Deferred |
| Push واقعی WebPush/FCM | Deferred | Deferred |
| Storage:RootPath | `C:\MakanAppData\Test\Storage` | `C:\MakanAppData\Production\Storage` |

## مقادیر خصوصی و محدودهٔ تغییر

BaseUrl واقعی AI/Knowledge، Connection String و روش SQL authentication همان محیط، Identity.SecurityKey، MeliPayamak و سایر مقادیر خصوصی موجود حفظ می‌شوند؛ هیچ مقدار فرضی/Secret تازه یا SQL user تازه ساخته نمی‌شود. Service JWT فعال نیست؛ وجود تنظیم اختیاری Authentication در فایل خصوصی، آن را فعال نمی‌کند. فایل‌های خصوصی ignored هستند؛ ZIP همان محیط کامل و خصوصی است و نباید عمومی یا وارد Git شود. نمونه‌های عمومی با AI خاموش و Secret خالی، قالب امن برای تهیهٔ تنظیمات‌اند و جای فایل معتبر استقرار نیستند.

## تنظیم مؤثر و تقدم منابع

میزبان از `appsettings.json`، سپس `appsettings.{Environment}.json`، سپس Environment Variables و در صورت وجود فرمان CLI استفاده می‌کند. در Test/Production، User Secrets استاندارد Development بارگذاری نمی‌شود. هر دو نام ASPNETCORE_ENVIRONMENT و DOTNET_ENVIRONMENT در web.config بسته باید محیط درست و یکسان باشند؛ در WebApplicationBuilder، DOTNET_ENVIRONMENT بر ASPNETCORE_ENVIRONMENT مقدم است.

هر کلید را همراه provider نهایی بررسی کنید؛ مقدار خصوصی چاپ نشود. Environment Variable مانند `AiService__Enabled=false` می‌تواند فایل صحیح را خنثی کند؛ برنامه یا کانفیگ ماشین را بی‌اجازه تغییر ندهید. متغیرهای Process واقعی رایانهٔ Build جدا از Machine/User بالقوه بررسی شوند؛ IIS مقصد فقط با بررسی روی همان سرور قابل اثبات است. کانفیگ Smoke فقط SQL/Storage موقت و key ring ایزوله دارد و فایل نهایی بسته را تغییر نمی‌دهد.

## قابلیت‌های مستقل و دلیل خاموشی

- AI عمومی/سازمانی، History، SSE عمومی و Knowledge/RAG با ACL جاری فعال‌اند. RAG Streaming قرارداد upstream ندارد؛ General SSE جای آن نیست. Unmetered، مجوز منبع، حساب، نشست، Safety، Retry/Unknown و محدودیت فنی واقعی upstream را حذف نمی‌کند.
- Payments/Zibal/Store Billing/Paid Provisioning و دریافت واقعی Push طبق Scope فعلی Deferred هستند؛ نبود credential آن‌ها مانع AI یا پیام‌رسان عمومی نیست و با فعال‌سازی AI روشن نمی‌شوند.
- PersonalClass Assignment/Exam، دانلود عمومی Library و Library AI مطابق تصمیم‌های مستقل فعلی بسته‌اند. Account Deletion execution و Terminal Cleanup بدون retention/تأیید جدا روشن نمی‌شوند؛ API درخواست و workflow موجود حذف نمی‌شوند.
- Media Safety در حالت Manual Review فعلی می‌ماند؛ Pending/Rejected تحویل یا دانلود گیرنده ندارد. هیچ اسکن یا مجوزی bypass نمی‌شود.
- Production فقط OTP واقعی دارد و guard Mock موجود حفظ می‌شود. Test Mock مالکیت شماره را اثبات نمی‌کند؛ شماره/حساب مصنوعی فقط در محیط مجاز استفاده شود.

## TLS و دفترچهٔ گوشی

TLS validation سرویس AI/Knowledge فعال می‌ماند؛ handler با AllowAutoRedirect=false، بدون callback پذیرش گواهی نامعتبر است. خطای TLS/شبکه، خاموش‌کردن validation یا تغییر BaseUrl را توجیه نمی‌کند. اتصال read-only از ماشین توسعه، اثبات دسترسی شبکهٔ IIS مقصد یا پذیرش تولید پاسخ/RAG نیست.

Batch Discovery صریحاً HTTPS-only است: `POST /api/v1/people/resolve-batch` روی HTTP برابر403 AUTH_FORBIDDEN است. TLS معتبر و Proxy معتبر با KnownProxies/Forwarded Headers لازم است. استثنای HTTP کلی میزبان این قاعده را حذف نمی‌کند. راهنماهای [وب](../messaging/WEB_MESSAGING_INTEGRATION_FA.md) و [موبایل](../messaging/MOBILE_CONTACTS_INTEGRATION_FA.md) قرارداد Client هستند.

## تحویل و پذیرش

Restore → Release Build → Full Regression → Final Build/Test → Review/Commit/Push → دو Publish از همان SHA → دو Smoke واقعی خروجی با SQL/Storage موقت → ZIP Integrity/Extract/SHA256. Server Deploy/Migration و Merge به main انجام نمی‌شوند. جدول مؤثر، Feature Flagها، provider نهایی، وضعیت upstream و محدودیت‌های واقعی در گزارش تاریخ‌دار تحویل داده می‌شود؛ سلامت config به معنی Production acceptance نیست.
