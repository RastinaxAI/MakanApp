# تحویل Admin — Context، نمره و Messenger

این مرحله پنل Admin یا Frontend جدید ندارد. [قرارداد Backoffice موجود](BACKOFFICE_FRONTEND_HANDOFF.md)، [مرجع API](../backend-api-reference.md) و permission جاری سرور مرجع عملیات‌اند.

## مرزهای دسترسی

- Platform permission، نقش مدرسه و عضویت کلاس مستقل‌اند. نقش یا شناسهٔ ورودی، اثبات دسترسی به داده نیست.
- این تغییر مجوز عمومی مرور History خصوصی AI یا Direct خصوصی نمی‌دهد. History AI به Owner و بافت و مرجع کلاس‌های مجاز بسته است. School Manager نیز private Direct browsing ندارد.
- Parent فقط دادهٔ فرزند انتخاب‌شده با GuardianRelation جاری را در AI می‌بیند؛ انتخاب کلاس، Enrollment فعال همان فرزند را نیز لازم دارد و مجوز Study ایجاد نمی‌کند.
- Teacher بدون کلاس انتخابی، دادهٔ تک‌تک دانش‌آموزان در Generic Chat دریافت نمی‌کند. Manager فقط دادهٔ سازمان جاری و در صورت انتخاب، همان کلاس را می‌بیند.
- Grant آموزشی PersonalClass و feature flagهای آن تغییر نکرده‌اند. Open Access، permission یا ویژگی آموزشی خاموش را خودکار فعال نمی‌کند.

## نمرهٔ آزمون

سقف نسخهٔ جدید ۱ تا ۱۰۰ و وزن سؤال از ۰٫۰۱ تا سقف همان نسخه است؛ مجموع دقیق هنگام انتشار کنترل می‌شود. تصحیح صفر را می‌پذیرد. نمرات، رسیدها و نسخه‌های تاریخی دست‌نخورده‌اند و مقیاس Legacy حدس زده نمی‌شود. [جزئیات و خطاها](../product/EXAM_SCORING_FRONTEND_HANDOFF_FA.md).

نمرهٔ Released از مسیر اصلاح موجود مدیریت می‌شود؛ UI نباید Published Version یا رسید قبلی را درجا بازنویسی کند. RowVersion کهنه، refetch و تصمیم کاربر می‌خواهد. تاریخ اختیاری `releasedAtUtc` گزارش Teacher از release واقعی آمده است.

## بازبینی رسانه

فرآیند Manual موجود reuse شده است؛ این مرحله workflow تازهٔ Human Review ایجاد نکرده است. Claim، Evidence، permissionهای Review/Enforce، version و تصمیم صریح MediaApproved/MediaRejected همان قرارداد فعلی را دارند. بستن اداری پرونده، Approval نیست؛ self-approval یا نسخهٔ کهنه مجاز نیست.

Ready بودن FileAsset، Approved بودن Safety نیست. PendingReview و Rejected به گیرنده تحویل/دانلود ندارند. Approval مجوز عبور از Block، عضویت پایان‌یافته، مالکیت فایل یا Caption نامجاز ایجاد نمی‌کند و خود Approval پیام نمی‌فرستد. [قرارداد رسانه](../messaging/MEDIA_SAFETY_REVIEW_FRONTEND_HANDOFF_FA.md).

## شواهد و عملیات

گزارش فقط status/code/correlation و metadata امن لازم دارد؛ Token، OTP، تلفن، محتوای پیام، پاسخ خصوصی AI و مدرک Moderation در log یا گزارش عمومی کپی نشوند. [قرارداد خطا](../frontend-contract/FRONTEND_ERROR_HANDOFF_FA.md)، [پذیرش Messenger](../messaging/MESSAGING_COMPREHENSIVE_ACCEPTANCE_FA.md)، [پذیرش AI](../ai-handoff/AI_CONTEXT_ACCEPTANCE_REPORT_FA.md).

Migration جدید فقط مرجع مجوز History آموزشی را اضافه می‌کند؛ روی SQL مقصد اجرا نشده است. Backup و rollout/rollback مقصد باید توسط مالک انجام شوند. پس از ثبت History آموزشی، rollback کور به binary قدیمی که این مرجع را نمی‌شناسد امن نیست؛ forward fix یا بازیابی سازگار طبق runbook لازم است.

فایل‌های خصوصی Test/Production در Clone موجود نیستند و مالک نبود Backup را اعلام کرده است. Publish هر دو محیط `BLOCKED_CONFIGURATION` است؛ تنظیم فرضی یا Secret جدید تولید نمی‌شود. MeliPayamak، تنظیم Authentication و Provider/Model/Knowledge تغییری نکرده‌اند. اتصال مدیریتی سرور، IIS Deploy و Migration مقصد انجام نشده است.