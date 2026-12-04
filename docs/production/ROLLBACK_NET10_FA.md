# بازگشت کنترل‌شدهٔ Release

هیچ rollback یا deployment روی سرور در این Task انجام نشده است. نسخهٔ قبلی، private config، Storage، DB و key ring را حفظ کنید؛ از پاک‌سازی blanket استفاده نکنید.

این مرحله Migration تازه ندارد و تغییر Direct جدید اطلاعات قدیمی را تبدیل/حذف نکرده است. Direct سازمانی با ACL خودش باقی است. Schema مشترک همان تاریخچهٔ نسخهٔ فعلی است؛ downgrade دیتابیس یا حذف پیام/مخاطب، روش rollback نیست.

اگر نصب Test یا Candidate مشکل داشت: ترافیک را متوقف، خطا و correlation امن را ثبت، process را drain/stop و binding IIS را به پوشهٔ کامل قبلی برگردانید. Binary و config سازگار همان نسخه را با هم انتخاب کنید. Environment، SQL و Storage محیط مقابل را کپی نکنید. Identity key و Data Protection ring حفظ شوند؛ بازیابی cursor بعد از restart را جدا تست کنید.

برای rollback باینری .NET 9، Hosting Bundle/Runtime سازگار قبلی باید همچنان نصب باشد؛ Bundle قبلی را به دلیل ارتقای این برنامه حذف نکنید. دو نسخه را بدون بررسی سازگاری هم‌زمان اجرا نکنید. نسخهٔ قدیمی ممکن است دوباره Direct سازمانی بسازد یا Discovery پیش‌فرض قبلی را اعمال کند؛ rollback، برگشت رفتار محصول نیز هست و باید مصوب/موقت باشد.

اگر migrationهای تاریخی Pending در همین پنجره اجرا شده‌اند، مخصوصاً RemovePlatformMfa، بازگشت باینری به‌تنهایی بازیابی دادهٔ حذف‌شده نیست. Restore از Backup تأییدشده باید با Storage/config/key ring سازگار و با تصمیم DBA انجام شود؛ SQL rollback تخمینی یا history rewrite نکنید. پذیرش جدید health، Login، Messaging، فایل مجاز، ACL و Realtime پس از بازگشت الزامی است. ریشهٔ خطاهای قدیمی UNKNOWN با موفقیت rollback بسته‌شده فرض نمی‌شود.
