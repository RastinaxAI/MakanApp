# ماتریس مجوز منبع

ستون‌ها scope هدف AI هستند. «مالک» فقط به معنی مالک حسابِ منبع شخصی است. ایجادکننده، آخرین ویرایشگر، پرداخت‌کننده و مدیریت Platform دلیل مالکیت نیستند.

|Actor جاری|TeacherPrivate|ClassShared|StudentPersonal|
|---|---|---|---|
|Teacher|فقط مالک؛ تشخیص category خصوصی هنوز مبهم است|انتساب تدریس مؤثر همان کلاس و سازمان و نسخهٔ قابل خواندن|رد|
|Student|رد|Enrollment فعال همان کلاس برای OrganizationPerson جاری و منبع منتشرشده|فقط مالک؛ همان محدودیت تشخیص category|
|Manager|رد برای منابع خصوصی دیگران|مدیریت معتبر همان سازمان و کلاس؛ مالک واقعی اثر حفظ می‌شود|رد برای منابع خصوصی دیگران|
|Parent|رد|در جریان منبع فعلی بسته؛ انتخاب زمینهٔ فرزند برای کاربردهای تأییدشده جای مجوز ClassShared را نمی‌گیرد|رد حتی برای فرزند خودش|
|Personal یا نقش خارج از context|رد در Runtime سه‌قابلیتی|رد|رد در Runtime سه‌قابلیتی|

Backend امروز در scope شخصی مالک را با شناسهٔ حساب می‌سنجد؛ مدلش teacher-private و student-personal جدا ندارد. به role فعلی uploader تکیه نکنید. دسترسی مدیریت draft از مسیر نویسنده دلیل آماده‌بودن snapshot مطالعه نیست. ارسال برای Knowledge علاوه بر مجوز خواندن، وضعیت منبع/نسخه، ایمنی و قابلیت دریافت فایل را بررسی می‌کند.

برای Parent در صورت تصویب بعدی: از همان نشست → فرزند انتخابی → GuardianRelation فعال → enrollment فعلی همان فرزند → همان class/org → allowlist در سطح context فقط برای همان فرزند. اشتراک جزئی منابع بین دو فرزند یا معرفی Publication فقط در child_grants نباید مجوز context ایجاد کند. طبق PDF مصرف فعلی AI این allowlist فرعی را جای کنترل سطح context به‌کار نمی‌برد. تا تصویب مشترک، نتیجهٔ Parent→ClassShared بسته است.

ClassShared ساخته‌شده توسط Manager نباید به Teacher جعلی نسبت داده شود. اگر adapter فقط مالک Teacher را معتبر می‌داند، تا پشتیبانی از provenance واقعی آن نمونه حذف/رد شود. Organization و Library به سه scope جدید تبدیل نمی‌شوند. رایگان بودن، AI بدون سهمیه و Direct سراسری هیچ‌یک ACL منبع آموزشی را تغییر نمی‌دهند.

شاهد [قواعد نوشتن/خواندن](../../../MakanApp.Infrastructure/Knowledge/EfEducationalSourceStore.cs)، [انتخاب کاربرد](../../../MakanApp.Application/Ai/AiSourceSelectionService.cs) و [کلاس](../../../MakanApp.Infrastructure/Academic/EfSchoolReadStore.cs).
