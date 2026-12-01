# قرارداد Context آموزشی Generic Chat — ۲۰۲۶/۱۲/۰۱

این سند رفتار پیاده‌سازی فعلی را توضیح می‌دهد. مرجع هدف، `MakanApp_AI_Backend_Context_Access_Handoff_FA.pdf` است؛ PDF به‌تنهایی اثبات اجرا نیست. نتایج و ماتریس ردیابی در [پذیرش](AI_CONTEXT_ACCEPTANCE_REPORT_FA.md) ثبت می‌شوند.

## جریان واقعی و مرز لایه‌ها

`AiController → AiChatService.Prepare → AssistantContextResolver → AiGenericChatContextBuilder → role builders / IAiScopeStore / IDetailedReportReadService → EF / SQL Server → AiServiceClient → reauthorization → EfAiConversationStore → HTTP/SSE`.

Application داده را از portهای موجود می‌خواند؛ Infrastructure Query و SQL Server را اجرا می‌کند. Domain وابستگی HTTP/EF ندارد. AI فقط snapshot محدود می‌گیرد و به SQL یا Connection String دسترسی ندارد. Endpoint تخصصی حذف نشده است.

| بافت | دادهٔ ارسالی |
|---|---|
| Personal | پنج مجموعهٔ سازمانی خالی؛ Profile اختیاری و History شخصی مجاز محفوظ |
| Student | OrganizationPerson واقعی حساب، Enrollment و کلاس فعال؛ دادهٔ خود فرد |
| Parent | فقط فرزند صریحاً انتخاب‌شده با GuardianRelation جاری؛ انتخاب کلاس نیز Enrollment فعال همان فرزند را لازم دارد |
| Teacher / Organization | metadata کلاس‌های Assigned و aggregate محدود؛ بدون ردیف دانش‌آموز |
| Manager / Organization | metadata و aggregate همان سازمان؛ بدون ردیف دانش‌آموز |
| Teacher / Manager / OrganizationClass | فقط همان کلاس مجاز، تکلیف/آزمون منتشرشده، نمره/حضور محدود و aggregate موجود |

Parent برای انتخاب کلاس از `GetActiveLearnerClassAsync` پس از بررسی Guardian استفاده می‌کند؛ `CanStudyClassAsync` مدرسه و مجوز تدریس/مدیریت تغییر نکرده‌اند. PersonalClass وارد این قرارداد سازمانی نشده است. عضو معتبر بدون داده و بدون انتخاب کلاس، fact فرضی دریافت نمی‌کند؛ انتخاب کلاس نامجاز رد می‌شود.

## شکل داده

همان `context.subjects / grades / homeworks / exams / activity` استفاده می‌شود. Subjects شامل `classId/title/courseTitle` واقعی است. Homeworks شامل شناسه، عنوان، due، سقف و `status` تعریف تکلیف است؛ `submissionStatus` مستقل و اختیاری است. Exams شامل شناسه، عنوان، دو زمان، سقف و `status=Published` است؛ `attemptStatus` مستقل است. فهرست آزمون AI جدیدترین نسخهٔ منتشرشده را نشان می‌دهد؛ نسخه‌ها و نمرات تاریخی حذف نمی‌شوند.

Grades شامل `assessmentType/assessmentId/classId/title/score/maxScore/releasedAtUtc` است. Student و Parent فقط نمرهٔ Released می‌گیرند. برای Parent پنجرهٔ نمرهٔ اخیر مستقل از صفحهٔ تکلیف/آزمون است. دو گزارش Teacher یک فیلد nullable افزایشی `releasedAtUtc` دارند؛ تاریخ از release واقعی خوانده می‌شود. Feedback، یادداشت خصوصی و answer key وارد این snapshot نمی‌شوند.

Activity از حضور، جلسه و aggregate واقعی موجود ساخته می‌شود؛ `EducationalSummary` فقط محاسبهٔ Backend را حمل می‌کند. دادهٔ ناموجود و آمار جامع از نمونهٔ محدود حدس زده نمی‌شوند. مقیاس نمره از نسخه می‌آید و ۲۰ سراسری فرض نشده است.

| مجموعه | سقف |
|---|---:|
| Subjects / Homeworks / Exams / Grades | هرکدام ۱۰ |
| Activity | ۲۰ |
| ردیف مورد بررسی در Teacher builder موجود | ۳۰ |
| متن آزاد در قرارداد تخصصی موجود | ۲۰۰۰ |

عنوان‌ها تا ۲۰۰ نویسه محدودند. Query کلاس یک projection با TOP و AsNoTracking است. گزارش‌ها صفحه‌بندی موجود را reuse می‌کنند. پرچم server-side `ActiveClassesOnly` برای AI، گزارش تاریخی عمومی را تغییر نمی‌دهد. انتخاب upcoming/recent قبل از paging و با ترتیب پایدار انجام می‌شود؛ نمرات بر اساس انتشار اخیر انتخاب می‌شوند.

## مجوز جاری و History

قبل از Provider، بعد از پاسخ و قبل از تحویل هر event، نشست، انتخاب Assistant و مجوز snapshot دوباره بررسی می‌شود. `EducationalClassIds` در `AiConversation` مرجع امنیتی کلاس‌های موجود در snapshot آموزشیِ ساخته‌شده برای عملیات تکمیل‌شده است؛ حتی اگر متن پاسخ نام همهٔ آن‌ها را نیاورد یا پاسخ از مسیر RAG موجود تأمین شده باشد. این binding محافظه‌کارانه از snapshot ساخته می‌شود، نه از تحلیل متن LLM یا ادعای اینکه همهٔ factها حتماً در جواب استفاده شده‌اند؛ محتوای تازه‌ای از پاسخ AI در این ستون ذخیره نمی‌شود.

History با Owner و fingerprint بافت موجود بسته می‌ماند. لغو TeacherAssignment/Enrollment/Guardian/Membership، بازپخش fact قبلی را مجاز نمی‌کند. مرجع کلاس‌ها تجمعی و حداکثر ۶۰ شناسه است؛ عبور از ظرفیت، گفت‌وگوی تازه می‌خواهد. از دست‌رفتن کلاس pinned ممکن است حتی برای ادامهٔ همین History در حالت RAG، گفت‌وگوی تازه بخواهد؛ Source ACL/Version نیز همچنان مستقل بررسی می‌شود. History حذف خودکار نمی‌شود. مجوز کوتاهِ ثبت completion با HOLDLOCK هدفمند در transaction موجود تثبیت می‌شود؛ تماس شبکه بیرون transaction است و isolation عمومی connection تغییر نمی‌کند.

Migration افزایشی `20261201164953_AddAiConversationEducationalClassBindings` یک ستون JSON با default `[]` و CHECK معتبر بودن JSON اضافه می‌کند. Generic Chat قدیمی دادهٔ آموزشی Backend نداشت؛ برای ردیف قدیمی fact یا ارتباط حدسی backfill نمی‌شود. SourcePins قبلی مستقل حفظ‌اند. rollback با مرجع آموزشی غیرخالی رد می‌شود.

## Retry، Stream و RAG

شناسهٔ عملیات به intent کلاینت بسته است؛ تغییر snapshot سرور همان Retry را به درخواست جدید تبدیل نمی‌کند. عملیات موفق تکراری همان 409 `AI_OPERATION_ALREADY_COMPLETED` را می‌دهد و Provider دوباره فراخوانی نمی‌شود. Turn تازه Context تازه می‌خواند؛ History authority نیست.

Chat و Stream از Prepare مشترک استفاده می‌کنند. `start/delta/done/error` همان قرارداد قبلی است. HTTP 200 یا EOF بدون done موفقیت نیست. لغو مجوز، خروجی بعدی و completion نامعتبر را قطع می‌کند؛ داده‌ای که پیش از revoke رسیده پس گرفته نشده است.

General، Auto، SourcesOnly، SourceIntent، NotReady، Source ACL و SourceVersion binding محفوظ‌اند. دادهٔ آموزشی Citation فایل نیست. SourcesOnly fallback پنهان ندارد و Auto/SourceFocused منتظر منبع آماده می‌ماند.

در payload/log/report هیچ OTP، token، شماره، Credential، Connection String، Messenger خصوصی، مدرک Moderation، پرداخت، سؤال خصوصی یا draft آموزشی درج نمی‌شود. Timeout فعلی ۳۵ ثانیه و Service Authentication غیرفعال باقی مانده‌اند؛ Retry/Provider/Model/Knowledge تغییر نکرده‌اند.
