# تصمیم‌های لازم برای نسخهٔ نخست

|موضوع|رفتار فعلی و پیشنهاد محدود تا تصمیم|مرجع تصمیم|
|---|---|---|
|هویت و transport|Service JWT خاموش است. برای مسیر جدید، private Backend→AI همراه احراز متقابل، مجوز operation و binding درخواست تصویب شود|زیرساخت، امنیت و دو تیم|
|هویت Teacher و منابع خصوصی|TeacherMembershipId فقط کاندید کلید scoped است؛ provenance نقش تاریخی uploader موجود نیست. نگاشت‌های بدون شاهد بسته بمانند|Backend، AI و محصول|
|Parent→ClassShared|سیاست خواندن منبع امروز چنین راهی باز نمی‌کند. اگر تصویب شد فقط Guardian فعال، همان فرزند، همان enrollment و allowlist سطح context|مالک محصول/مجوز|
|Manager-created|actor مدیر حفظ شود؛ تا پذیرش مدل AI، موارد نیازمند TeacherOwner رد شوند|مالک مدل AI و محصول|
|انتخاب Chat|PUT assistant-context موجود با context نشست کفایت می‌کند. فیلد جدید ClassId لازم نیست|Backend، تأیید مصرف در AI|
|revision، expiry و تأثیر لغو|قرارداد reauthorization در هر درخواست؛ bound snapshot، مبنای UTC، skew، سقف اندازه و رفتار overflow/restart دقیق قبل از rollout توافق شود|هر دو تیم و امنیت|
|version/publication|برای v1 فقط دامنهٔ تک‌انتشارِ قابل‌اثبات پیشنهاد می‌شود. برای چند انتشار با لغو مستقل تصمیم مجزای Domain لازم است|مالک محصول و صاحبان مدل|
|متن، citation و تصویر|مالک index و محتوا AI، مالک اجازه و version Backend. روی schema ingest/retrieval قدیمی completeness فرض نشود؛ مرز آماده‌بودن و رفتار visual توافق شود|Knowledge و AI|
|زمان اجرا|موعد و فعال‌سازی پس از پذیرش قرارداد، تست مشترک و طرح امن داده تعیین می‌شود|مالک انتشار|

پاسخ‌های محدودکننده در این سند مجوز ساخت API، جدول، کلید یا سیاست دسترسی تازه نیستند. تصمیم‌های جاری Open Access، Unmetered و ACL فایل/آموزش برقرارند.
