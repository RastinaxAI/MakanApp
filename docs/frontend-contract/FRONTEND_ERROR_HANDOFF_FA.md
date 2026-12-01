# قرارداد خطای Frontend — Context، نمره و Messenger

این سند handoff است؛ کد Frontend و مرورگر در این Task تغییر/اجرا نشده‌اند. [ممیزی قبلی خطا](../../reports/api-error-audit/20261125-api-errors-ac9a239-01/FRONTEND_ERROR_HANDOFF_FA.md) و [مرجع API](../backend-api-reference.md) نیز معتبرند.

## ترتیب تفسیر پاسخ

۱. وضعیت شبکه/Abort/CORS را از HTTP جدا نگه دار؛ در نبود پاسخ، 500 ساختگی نساز.
۲. status، Content-Type و body قرارداد همان endpoint را بررسی کن. پاسخ HTML یا JSON نامعتبر با 200 موفقیت تجاری نیست.
۳. ProblemDetails را با `code`، `traceId` و `correlationId` بخوان. business code اختصاصی زیر generic status مخفی نشود.
۴. HEAD، فایل، Range و SSE را JSON عادی فرض نکن. Token، OTP، Authorization، payload خصوصی و محتوای Messenger وارد log نشوند.

| وضعیت | تفسیر / اقدام |
|---|---|
| 400 REQUEST_INVALID | خطای binder/JSON؛ از خطای نمرهٔ Domain جدا |
| 404 RESOURCE_NOT_FOUND | مسیر/منبع framework؛ با 404 concealment دامنه یکی فرض نشود |
| 405 METHOD_NOT_ALLOWED | Method اشتباه؛ business conflict نیست |
| 413 REQUEST_TOO_LARGE | اندازه؛ با PendingReview یا deadline اشتباه نشود |
| 415 UNSUPPORTED_MEDIA_TYPE | Content-Type؛ با عدم مجوز فایل متفاوت |
| 400 EXAM_MAX_SCORE_INVALID / EXAM_QUESTION_SCORE_INVALID | ورودی نمره؛ [قواعد](../product/EXAM_SCORING_FRONTEND_HANDOFF_FA.md) |
| 400 EXAM_SCORE_TOTAL_INVALID / EXAM_GRADE_SCORE_INVALID | مجموع یا نمرهٔ تصحیح؛ مقدار round/clamp نشود |
| 412 CONCURRENCY_CONFLICT | refetch و تصمیم کاربر؛ overwrite خودکار ممنوع |
| 409 AI_OPERATION_ALREADY_COMPLETED | عملیات موفق دوباره اجرا نشود؛ History مجاز خوانده شود |
| 403 AI_CONTEXT_NOT_ALLOWED | بافت/رابطهٔ جاری نامجاز؛ stop stream و انتخاب مجدد بافت مجاز |
| خطای AI_SOURCE_* | readiness، permission و evidence مستقل‌اند؛ SourcesOnly fallback پنهان ندارد |
| 429 / 503 AI یا Knowledge | Retry-After معتبر را رعایت کن؛ POST تنها با سیاست idempotency همان عملیات |
| PEOPLE_SEARCH_INVALID / PEOPLE_RESOLVE_INVALID | query/selector؛ @ و normalization جزو validation فعلی‌اند |
| IsDiscoverable=false یا 404 پنهان‌سازی | شماره/هویت مقصد را حدس نزن و enumeration نساز |
| PendingReview | Upload/Ready با Approved یکی نیست؛ گیرنده Download/Delivery ندارد |
| Rejected | retry کور یا Upload دوباره به معنی اجازهٔ عبور از Safety نیست |
| 409 SUBMISSION_DEADLINE_PASSED | مشکل Attach/Submit بعد از Upload است؛ [Policy تکلیف](../product/ASSIGNMENT_SUBMISSION_POLICY_FRONTEND_HANDOFF_FA.md) |

نام واقعی کد Context در [قرارداد AI](../ai-handoff/AI_CONTEXT_HYDRATION_HANDOFF_FA.md) و OpenAPI نهایی بررسی شود؛ کدها با alias UI جایگزین نشده‌اند. تغییر این مرحله، Error Code جدید یا حذف mapping قبلی ایجاد نکرده است.

## SSE و Realtime

SSE فقط با done معتبر موفق است. خطا قبل از start از ProblemDetails و پس از شروع از event:error می‌آید. EOF/قطع شبکه بدون done پاسخ کامل نیست؛ partial را completion موفق نشان نده. دادهٔ رسیده پیش از revoke ممکن است روی دستگاه باقی باشد؛ Backend فقط تحویل بعدی و ثبت completion نامعتبر را قطع می‌کند.

SignalR invalidation را از REST مجاز و durable delta/cursor دنبال کن. Event تکراری نباید پیام/گفتگو/unread تکراری بسازد. reconnect بدون catch-up کافی نیست؛ cursor با مالک/نشست/بافت اشتباه جابه‌جا نشود. تغییر Workspace به‌تنهایی History شخصی مجاز را پاک نمی‌کند.

403/404 واقعی Class/Workspace یا رخداد قدیمی deadline بدون Evidence مقصد root cause نهایی ندارند. این Task فقط قرارداد و آزمون ایزوله را اثبات می‌کند و اتصال SQL/IIS مقصد ندارد.
