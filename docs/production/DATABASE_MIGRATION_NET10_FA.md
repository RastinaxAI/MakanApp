# Migration و تفکیک SQL Runtime / Deployment

مدل جاری ۷۹ Migration دارد؛ آخرین شناسه `20261201164953_AddAiConversationEducationalClassBindings` است. این مرحله برای تغییر Framework/Direct/Discovery نیازمند Schema تازه نبود: MIGRATIONS_CREATED=0 و Pending Model از مقایسهٔ واقعی EF ثبت می‌شود. هیچ Migration تاریخی حذف/بازنویسی نشده و برنامه در Startup Migration اجرا نمی‌کند.

`database-idempotent.sql` خروجی ابزار export-migration-sql.ps1 است؛ عملیات schema با کامپایل مؤخر و guard تاریخچه اجرا می‌شود تا خطای تاریخی 207 در ستون‌های Visibility/GroupHistoryPolicy/MemberCapabilities تکرار نشود. XACT_ABORT، rollback معتبر و رد ambient transaction دارد. آن را با فایل خام EF یا نسخهٔ قدیمی جایگزین نکنید. SHA256 در Manifest و SHA256SUMS.txt است.

## پیش‌بررسی مقصد و اجرای دستی

1. با principal استقرار و انتخاب صریح MakanApp_Test یا MakanApp، sql-destination-preflight.sql را بخوانید/اجرا کنید. این فایل فقط version، compatibility، schema و مالک آن، history و permissions می‌خواند؛ دادهٔ کاربر یا secret را نمی‌خواند. نتیجهٔ سرور در این Task UNKNOWN باقی مانده است.
2. Backup سازگار DB/Storage/config/key ring و Restore drill مستقل لازم است. Migration تاریخی `20261024184613_RemovePlatformMfa` اگر Pending باشد destructive است؛ هیچ توصیه‌ای به اجرای کورکورانهٔ تمام تاریخچه وجود ندارد. تاریخچهٔ موجود را با فایل scripts و Manifest تطبیق دهید.
3. برنامهٔ قدیمی را متوقف و SQL بررسی‌شده را فقط با principal Migration همان محیط اجرا کنید؛ سپس history/آخرین شناسه/constraints و health را بررسی کنید. این دستورها مجوز اجرای خودکار توسط Codex نیستند و این Task روی مقصد اجرا نکرده است.
4. اجرای مجدد SQL idempotent همان schema را حفظ می‌کند؛ با دست‌کاری دستی history یا افزودن ستون برای پنهان‌کردن خطا ادامه ندهید. در خطا، transaction state و history را بخوانید و Root Cause واقعی را بررسی کنید.
5. database-incremental.sql ساخته نشده است، چون baseline واقعی مقصد مشخص نیست. جدیدترین Migration محلی را به جای تاریخچهٔ واقعی سرور فرض نکنید.

## چهار principal مستقل

نام‌های پیشنهادی غیرمحرمانه: makanapp_test_runtime، makanapp_test_migration، makanapp_production_runtime، makanapp_production_migration. هیچ Login یا Password واقعی روی مقصد ساخته نشده؛ DBA باید نگاشت امن Login/User را جدا انجام دهد. credential Migration وارد appsettings نمی‌شود.

- sql-migration-permissions.sql با DatabaseName و MigrationUser صریح، DDL/DML لازم فقط برای پنجرهٔ استقرار می‌دهد. بعد از پنجره، credential/Login استقرار محدود/غیرفعال شود؛ اگر مالک schema شده است، حذف fixed role به‌تنهایی تمام اختیار مالکیت را نمی‌گیرد و DBA باید SchemaOwner را بازبینی کند.
- sql-runtime-permissions.sql با DatabaseName و RuntimeUser صریح، CONNECT، DML چهارده schema واقعی و فقط SELECT تاریخچه EF می‌دهد؛ db_owner یا DDL نمی‌دهد. User باید از قبل وجود داشته باشد. نقش گسترده، مالکیت schema و تعارض نام نقش رد می‌شوند. مجوزهای قدیمی شخص خودکار حذف نمی‌شوند؛ Preflight با هویت Runtime همچنان لازم است.
- Runtime از runtime principal همان محیط استفاده کند؛ هیچ Password یا Connection String فرضی در این سند نیست. فایل‌های خصوصی فعلی عمداً با credential تازهٔ حدسی جایگزین نشده‌اند، بنابراین blocker حساب مدیریتی مقصد هنوز باز است.

نمونهٔ اجرای SQLCMD فقط با نام‌های غیرمحرمانه و اتصال امنِ ازقبل آماده، در shell اپراتور و بعد از Backup/بازبینی:

```powershell
sqlcmd -f 65001 -S '<SQL_SERVER>' -d MakanApp_Test -E -b -v DatabaseName=MakanApp_Test MigrationUser=makanapp_test_migration -i .\sql-migration-permissions.sql
sqlcmd -f 65001 -S '<SQL_SERVER>' -d MakanApp_Test -E -b -i .\database-idempotent.sql
sqlcmd -f 65001 -S '<SQL_SERVER>' -d MakanApp_Test -E -b -v DatabaseName=MakanApp_Test RuntimeUser=makanapp_test_runtime -i .\sql-runtime-permissions.sql
sqlcmd -f 65001 -S '<SQL_SERVER>' -d MakanApp_Test -E -b -i .\sql-destination-preflight.sql
```

`-E` فقط نمونهٔ Windows Authentication اپراتور است؛ روش واقعی DBA ممکن است متفاوت باشد. رمز را در command line، script، history یا Git نگذارید. Production با نام و principal مستقل خودش اجرا می‌شود و پس از پذیرش Test است.

## شاهد ایزوله

دو دیتابیس GUIDدار LocalDB، چهار User مصنوعی WITHOUT LOGIN، اعمال ۷۹ Migration و Replay، DML هر ۱۴ schema، SELECT history و رد CREATE/ALTER TABLE و تغییر history بررسی شده‌اند. preflight با Runtime نیز موفق بود. این آزمون، Login authentication یا مجوزهای واقعی سرور را اثبات نمی‌کند. تست مستقل SQL تازه/Upgrade/Replay/Rollback و SHA دقیقِ اسکریپت در Reports نهایی ثبت می‌شود؛ دیتابیس‌های عادی و سرور لمس نشده‌اند.
