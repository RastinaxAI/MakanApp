# نصب دستی IIS — .NET 10 LTS

> تصمیم قطعی محیط‌ها در 2026-12-07: AI و Knowledge در **Test و Production روشن**، Service Authentication هر دو خاموش، Test با Mock OTP و Production با OTP واقعی است. [جدول و قرارداد کانفیگ جاری](ENVIRONMENT_CONFIGURATION_FA.md) بر snapshotهای تاریخی این سند مقدم است؛ پذیرش واقعی سرور از کانفیگ نتیجه نمی‌شود.

این راهنما عملیات اپراتور است؛ در این Task هیچ اتصال مدیریتی، Deploy، تغییر IIS، SQL مقصد یا Merge به main انجام نشده است. هر دو ZIP از Source نهایی درج‌شده در RELEASE_MANIFEST.json ساخته می‌شوند. Production فقط Candidate است و تا پذیرش Test و بسته‌شدن gateهای عملیاتی مجوز نصب نهایی ندارد.

## پیش‌نیاز و Backup

- سیستم‌عامل واقعی مقصد را با ماتریس پشتیبانی .NET 10 تطبیق دهید: https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md . Windows Server x64 پشتیبانی‌شده و به‌روز لازم است؛ تست محلی گواه نسخهٔ OS یا IIS سرور نیست.
- .NET 10 Hosting Bundle x64 / ASP.NET Core Runtime سازگار با بسته و ANCM نصب یا Repair شود. Runtime این Release 10.0.15 است؛ https://learn.microsoft.com/aspnet/core/host-and-deploy/iis/ مرجع رسمی است. Hosting Bundle قبلی را بدون بررسی سایر برنامه‌ها حذف نکنید. برای ساخت از سورس، SDK سازگار global.json لازم است؛ Runtime تنها برای Build کافی نیست.
- App Pool مستقل هر محیط، No Managed Code و x64؛ حساب سرویس کم‌اختیار و دسترسی خواندن/اجرا روی Publish، نوشتن فقط روی Storage همان محیط و محل لازم key ring. Startup برنامه Migration اجرا نمی‌کند.
- پیش از توقف، Backup سازگار SQL، Storage، کانفیگ خصوصی و Data Protection key ring تهیه و امکان Restore را مستقل بررسی کنید. Identity.SecurityKey در deploy عادی عوض نشود. key ring استاندارد Data Protection برای Cursor با آن کلید یکسان نیست؛ آن را با پوشهٔ موقت Publish حذف نکنید.
- hash ZIP و SQL را با SHA256SUMS.txt تطبیق دهید. ZIPها حاوی credential موجود محیط هستند؛ فقط انتقال خصوصی، بدون ارسال در Git، تیکت یا فضای عمومی.

## ترتیب نصب

1. sql-destination-preflight.sql را خود اپراتور با اتصال صریح همان دیتابیس اجرا کند؛ یک بار با principal استقرار و بار دیگر با Runtime واقعی. خروجی امنِ نسخه، schema، تاریخچه و مجوزها را بررسی کنید. Connection String یا secret به گزارش اضافه نشود.
2. راهنمای DATABASE_MIGRATION_FA.md را بخوانید؛ full SQL بدون شناخت baseline کورکورانه اجرا نشود. مخصوصاً Migration تاریخی RemovePlatformMfa اگر Pending باشد، داده حذف می‌کند و Backup/بازبینی مستقل می‌خواهد. SQL افزایشی برای مقصد نامشخص تولید نشده است.
3. نسخهٔ قبلی را drain/stop و بستهٔ محیط درست را در پوشهٔ تازه Extract کنید؛ روی پوشهٔ در حال سرویس کپی ناقص انجام ندهید. فایل آپلود، Backup، key ring یا کانفیگ شخصی را حذف نکنید.
4. web.config خروجی باید هر دو ASPNETCORE_ENVIRONMENT و DOTNET_ENVIRONMENT را برای Test برابر Test و برای Production برابر Production داشته باشد. متغیر ماشین/App Pool متعارض را بررسی کنید. Application DLL و نام محیط را با Manifest تطبیق دهید؛ محیط Production را برای دورزدن Mock guard تغییر ندهید.
5. کانفیگ خصوصی همان محیط را حفظ کنید؛ فایل محیط دیگر، Development، PDB و source وارد بستهٔ سرور نشده‌اند. مقدارهای مؤثر حاصل environment override را بدون چاپ secret بررسی کنید. Test: Mock OTP، AI/Knowledge روشن و Service Authentication هر دو خاموش. Production: OTP واقعی، Mock خاموش، AI/Knowledge طبق تصمیم 2026-12-07 روشن و Service Authentication هر دو خاموش. Swagger هر دو روشن است ولی API مجوزهای قبلی را دارد.
6. Storageها کاملاً جدا بمانند: Test=`C:\MakanAppData\Test\Storage` و Production=`C:\MakanAppData\Production\Storage`. مسیر مشترک و پاک‌سازی محیط مقابل مجاز نیست. تغییراتی که Smoke محلی برای SQL/Storage موقت داشته، وارد فایل بسته نشده‌اند.
7. برنامه را Start کنید؛ /health/live و /health/ready و /swagger/index.html و /openapi/v1.json را بررسی کنید. readiness فقط وابستگی‌های اصلی config/SQL/Storage است؛ اثبات AI، Push، SMS، Data Protection persistence یا پذیرش مالی نیست.
8. روی Test فقط با حساب‌های مجاز: Login Mock، Profile، شمارهٔ exact، Consent دستگاه، Batch، ذخیره/ویرایش/حذف مخاطب، Direct بین نقش‌ها و سازمان‌ها، اولین پیام بدون refresh، چند نشست، قطع/وصل و Replay، Block، فایل Pending و Approved، و ACL آموزشی/Knowledge را بررسی کنید. UI و پکیج واقعی Expo در این Task تست نشده‌اند.
9. پذیرش OTP واقعی Production باید توسط اپراتور با شمارهٔ مجاز و بودجهٔ پیامک مصوب انجام شود؛ Smoke محلی Production فقط پیکربندی و guard را بررسی کرده و پیامک نفرستاده است.

## HTTPS و Realtime

استثناهای HTTP/TrustServerCertificate موجود، بدون مجوز تازه روشن/خاموش نشده‌اند. وجود آن‌ها توصیه به نبود TLS نیست. Batch دفترچهٔ گوشی صریحاً HTTPS-only است؛ HTTP مستقیم 403 AUTH_FORBIDDEN می‌گیرد. TLS معتبر یا reverse proxy معتبر با Forwarded Headers و KnownProxies واقعی نیاز است؛ Proxy دلخواه/هدر ادعایی Client مجوز نیست. TLS خارجی AI/Knowledge غیرفعال نشده است.

Hub واقعی /hubs/messaging با Bearer header است. نمونهٔ مرورگر LongPolling و withCredentials=false است؛ query-token یا WebSocket/SSE مرورگر تأیید نشده‌اند. پس از Reconnect، Replay معتبر و Snapshot لازم است؛ event می‌تواند تکرار شود. تک‌instance مبنای فعلی است و backplane/Load/Restart persistence gate مستقل‌اند.

## gate Production

دو Error اولیهٔ Smoke نسخهٔ قبلی، به علت فقدان category/type/stack اصلی، UNRESOLVED هستند؛ Smoke سبز بعدی جای Root Cause آن‌ها نیست. private Runtime SQL موجود مدیریتی است؛ طراحی principal کم‌اختیار فقط در LocalDB ایزوله پذیرفته شده و روی مقصد اعمال نشده است. تاریخچه و مجوز مقصد، پذیرش Test و HTTPS/Hosting Bundle واقعی باید جدا بسته شوند. فایل Production یک Candidate معتبر برای بررسی است، نه اعلام Production release approval.
