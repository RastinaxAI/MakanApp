# فهرست Migrationهای Backend

دامنهٔ مقایسه از `90a32e8136a00af33a6769855bcc63be30bdd82b` تا سورس `81bcb684b92d831e008e2ecf85107e6db47f07da` در `MakanApp.Infrastructure/Persistence/Migrations` است. از ۷۹ Migration به ۸۱ رسیده‌ایم. تعداد واقعی اعمال‌شده روی SQL مقصد از این گزارش قابل استنتاج نیست.

|ترتیب|Migration و Commit|اثر Up|
|---|---|---|
|مبنا|20261201164953_AddAiConversationEducationalClassBindings|آخرین Migration قبل از این بازه|
|۱|20261212104349_AddOtpDispatchReservations در c720c8d|یک جدول جدید مستقل از رکوردهای کاربر برای رزرو پایدار پیش از ارسال|
|۲|20261212144014_RecordScopedLearningSourceOwnership در a7a5028|پنج ستون nullable روی دو جدول برای منشأ فایل و مالک آموزشی|

## رزرو ارسال OTP

جدول `identity.OtpDispatchReservations` کلید اصلی Id از نوع uniqueidentifier، کلید گیرندهٔ مشتق‌شده RecipientKey از نوع char(64) و دو زمان UTC از نوع datetime2 دارد. قید CK_OtpDispatchReservations_Window تضمین می‌کند ExpiresAtUtc از ReservedAtUtc بزرگ‌تر باشد. ایندکس ExpiresAtUtc برای تشخیص پایان پنجره و ایندکس مرکب RecipientKey و ReservedAtUtc برای شمارش رزروهای هر گیرنده است. نتیجهٔ نامعلوم در بازه شمرده می‌شود. Up هیچ رکورد کاربر را ویرایش یا کد خام را منتقل نمی‌کند.

## مالکیت و منشأ

* `storage.FileAssets.UploadedByRole` از نوع int اختیاری است. CK_FileAssets_UploadedByRole مقدار خالی یا نقش ۱ تا ۴ در حضور OrganizationId را می‌پذیرد. هیچ فایل یا بایتی جابه‌جا نمی‌شود.
* `knowledge.EducationalSources` چهار فیلد اختیاری PrivateKind از نوع int و PrivateOrganizationId، PrivateMembershipId و PrivateLearnerId از نوع uniqueidentifier می‌گیرد. CK_EducationalSources_PrivateLearningOwner حالت کاملاً خالی یا نوع صریح در Personal با سازمان و عضویت لازم را می‌پذیرد. نوع ۱ بدون شناسهٔ دانش‌آموز و نوع ۲ همراه آن است.
* دو ایندکس و FK مرکب از PrivateOrganizationId با هر یک از PrivateMembershipId و PrivateLearnerId به ترتیب به (OrganizationId, Id) در organization.Memberships و organization.OrganizationPersons با Restrict متصل‌اند. رابطهٔ بین‌سازمانی و حذف آبشاری جدید ایجاد نمی‌شود. مجوز جاری همچنان در Application و Infrastructure کنترل می‌شود.
* PKهای قبلی و rowversionها تغییری نکرده‌اند. رکوردهای پیشین با null معتبر می‌مانند. Up فاقد backfill، حذف ستون، حذف رکورد، تغییر احراز SQL و عملیات فایل است. Down ساختار افزوده و داده‌های تازهٔ آن را حذف می‌کند. بازگردانی عملیاتی نیازمند تصمیم و نسخهٔ پشتیبان مستقل است.

## اعتبار مدل

دو فایل Migration، دو Designer و یک MakanDbContextModelSnapshot.cs در این بازه تغییر کرده‌اند. بدنهٔ مدل آخرین Designer از اولین modelBuilder.Entity با حذف تفاوت فاصله‌ها با Snapshot منطبق است. هر دو تغییر OTP و مالکیت در مدل نهایی وجود دارند. رسید `ef-model` از STEP 6 با همان اثر انگشت و خروجی موفق، تغییر معوقی نشان نمی‌دهد. آزمون‌های قبلی روی SQL ایزوله بوده‌اند. در STEP 7 اجرای جدید EF، اتصال به SQL مقصد یا اعمال Migration انجام نشده است.
