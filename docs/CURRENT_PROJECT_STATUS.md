# وضعیت جاری پروژه و مسیر مطالعه اسناد

بازبینی `2026-12-01` از `source@097136f8ee69281909b6bf4f7728ae657f98548d` روی شاخهٔ `feature/product-v6-backend-alignment`.

**498 عملیات HTTP، 442 مسیر، 91 Controller، 796 schema، 153 جدول و 79 Migration**؛ snapshot محلی OpenAPI/ApiExplorer و مدل طراحی EF، نه تأیید schema یا نسخهٔ سرور. آخرین Migration `20261201164953_AddAiConversationEducationalClassBindings` است.

## تثبیت Backend در این مرحله

- Generic Chat و Stream با Context آموزشی تازه و محدود نقش/کلاس/فرزند اجرا می‌شوند؛ Personal سازمانی خالی می‌ماند؛ [قرارداد](ai-handoff/AI_CONTEXT_HYDRATION_HANDOFF_FA.md) و [AI18 + پذیرش واقعی](ai-handoff/AI_CONTEXT_ACCEPTANCE_REPORT_FA.md).
- نمرهٔ نسخه جدید آزمون ۱ تا ۱۰۰ و وزن سؤال وابسته به نسخه است؛ مقیاس تاریخی clamp نمی‌شود؛ [Handoff نمره](product/EXAM_SCORING_FRONTEND_HANDOFF_FA.md).
- Search فارسی، نام مستقل از DisplayName و @ اصلاح شد؛ [Root Cause محلی](messaging/MESSAGING_DISCOVERY_ROOT_CAUSE_FA.md) و [D18/M60/شش flow](messaging/MESSAGING_COMPREHENSIVE_ACCEPTANCE_FA.md). علت Runtime بیرونی بدون Evidence UNKNOWN است.
- مرورگر/IIS/SQL مقصد اجرا نشدند. private Test/Production config در Clone نیست و مالک backup ندارد؛ `PUBLISH=BLOCKED_CONFIGURATION` و Ready for manual deploy=NO. Secret یا ZIP آمادهٔ ساختگی تولید نشده است.

## تغییرات مهم نسبت به کتاب‌های قبلی

| حوزه | قرارداد جاری و مسیر مطالعه |
|---|---|
| دسترسی | Commerce:EnforcementEnabled=false و AI Unmetered؛ سن gate عمومی نیست، ACL/Privacy/Block/Safety محفوظ؛ [Open Access](product/OPEN_ACCESS_FILE_DELIVERY_FA.md) |
| AI | Chat/Profile اختیاری، History مستقل Owner/Context و SSE واقعی؛ RAG غیرجریانی، SourceVersion/citations و Retry پایدار؛ [Adaptive](product-v6/ADAPTIVE_AI_FRONTEND_HANDOFF_FA.md) |
| فایل پیام | Ready≠Approval؛ ManualMediaReview، تصمیم کارشناس اثرانگشت‌دار، Send مجدد صریح و Download با ACL؛ [رسانه](messaging/MEDIA_SAFETY_REVIEW_FRONTEND_HANDOFF_FA.md) |
| تکلیف | PATCH Published submission-policy با چهار فیلد اجباری و دو RowVersion؛ deadline metadata، حفظ Draft و isLate تاریخی؛ [قرارداد](product/ASSIGNMENT_SUBMISSION_POLICY_FRONTEND_HANDOFF_FA.md) |
| HTTP | code پایدار خطاهای400/404/405/413/415، حفظ کد دامنه و Retry-After معتبر AI/Knowledge روی429/503؛ [ممیزی](../reports/api-error-audit/20261125-api-errors-ac9a239-01/FRONTEND_ERROR_HANDOFF_FA.md) |
| حساب و مدرسه | Bio/DOB/Avatar، تغییر شماره، مدیریت نقش و آخرین مدیر، School application و مدیر اولیهٔ صریح؛ [v6](product-v6/BACKEND_V6_FRONTEND_HANDOFF_FA.md) |
| PersonalClass | درخواست/تأیید، نقش محلی، عضویت، انتقال مسئولیت و Official Spaces؛ آموزش مستقل با Feature flag خاموش |
| Messenger | Home حساب و History SQL مستقل از سوییچ Workspace، Replay صندوق و scoped جدا، Safety/Privacy جاری؛ [History](product-v6/MESSENGER_HISTORY_FRONTEND_HANDOFF_FA.md) |
| Source / Library | چرخهٔ منبع/نسخه/Knowledge و ACL جاری؛ Library عمومی/AI بسته؛ [قرارداد](product-v6/FILES_LIBRARY_FRONTEND_HANDOFF_FA.md) |
| Notification / Privacy | target با مجوز فعلی؛ حذف حساب پایدار با checkpoint/recovery و execution پیش‌فرض خاموش؛ [اعلان](product-v6/NOTIFICATION_FRONTEND_HANDOFF_FA.md)، [حذف](product-v6/ACCOUNT_DELETION_FRONTEND_HANDOFF_FA.md) |

## مرز انتشار و عملیات

پرداخت Runtime شامل Zibal، Paid Provisioning، Store Billing و Push بیرونی Deferred هستند؛ کد و تست‌هایشان حفظ‌اند. PersonalClass AssignmentsEnabled/ExamsEnabled=false و Library برای دانلود/AI عمومی بسته‌اند. Open Access این gateها را روشن نمی‌کند. [Scope](product-v6/CURRENT_RELEASE_SCOPE_FA.md) و [آمادگی](production/PRODUCTION_READINESS.md).

Enabled و URLهای واقعی AI/Knowledge از config هر محیط می‌آید؛ Service Auth دو سرویس طبق سیاست جاری false است. پذیرش‌های Test محلی تاریخ‌دار در [Runbook Test](operations/TEST_RUNTIME_READINESS_FA.md) هستند. این به‌روزرسانی Deploy/Publish، فعال‌سازی Provider، SQL عادی/سرور یا تغییر Frontend انجام نداده است.

DB و Blob و SourceVersion و Evidence رسانه و AI History باید سازگار backup شوند. حذف حساب و terminal cleanup دو workflow مستقل و نیازمند config مصوب‌اند؛ terminal cleanup مجوز purge SQL نیست. Data Protection استاندارد برای Replay cursor از Identity key جداست؛ استمرار ring، backplane، Load/SLO، TLS/Restore/alert مقصد مستقل پذیرفته شوند.

## مسیر مطالعه و خروجی‌ها

[راهنمای بک‌اند](backend-api-guide.md) جریان و معماری را توضیح می‌دهد؛ [مرجع API](backend-api-reference.md) Method/Route/DTO را کامل فهرست می‌کند. سپس [قرارداد فرانت](frontend-contract/README.md)، Handoff تخصصی جدول بالا، [فرهنگ دیتابیس](database-current-structure.md) و [استقرار](deployment-windows-linux-docker.md) را بخوانید. HTML/PDF دو کتاب و قرارداد فرانت از متن‌های همین بازبینی بازسازی می‌شوند؛ HTML/PDF دیتابیس طبق ignore قبلی محلی می‌مانند.

## Validation این بازبینی

Restore و Build Release موفق با صفر Warning/Error؛ هر دو دور نهایی کامل 3895 تست (1550 Unit، 2329 Integration، 16 Architecture) بدون Failed/Skipped و با fingerprint یکسان اجرا شدند. AI واقعی ۱۱ تماس semantic، D18/M60 محلی و SQL fresh/upgrade/replay PASS هستند. نتیجهٔ ابزار مستندسازی و PDF/HTML در Manifest نهایی است. [گزارش آموزشی](dev/DEVELOPER_LEARNING_REPORT_FA.md) و [فهرست اسناد](documentation-inventory.csv). نتایج تاریخ‌دار گزارش‌های قدیمی، اجرای امروز نیستند.
