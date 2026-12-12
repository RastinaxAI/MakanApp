# خطا، قطع ارتباط و Retry

HTTP زیر مربوط به Client→Backend و exceptionهای شناخته‌شده است. ProblemDetails شامل status، code در ریشه و traceId/correlationId در مسیر شناخته‌شده است. challenge pipeline، route ناشناخته، قطع TCP و خطا بعد از شروع SSE الزاماً همین JSON را ندارند. برای تشخیص، operation، جهت، شروع پاسخ و code را کنار هم ثبت کنید.

|نتیجهٔ معنایی|نمونهٔ موجود و رفتار|
|---|---|
|هویت نامعتبر|401 AUTH_REQUIRED برای خطای دامنهٔ شناخته‌شده؛ عدم احراز در middleware نیز می‌تواند 401 دهد. هویت از header خوداظهاری تکمیل نمی‌شود|
|منع context/منبع|403 AI_CONTEXT_NOT_ALLOWED، AI_SOURCE_NOT_ALLOWED یا SOURCE_NOT_ALLOWED. برای concealment مسیر مربوط می‌تواند 404 AI_SOURCE_NOT_FOUND یا SOURCE_NOT_FOUND بدهد|
|نبود نتیجهٔ مجاز|retrieval معتبر: Ok با آیتم‌های مجاز یا Empty با results خالی؛ منبع ناموجود در API منبع می‌تواند 404 باشد. 404 تنها، ACL را اثبات نمی‌کند|
|request یا schema نادرست|400 AI_SOURCE_REQUEST_INVALID یا AI_INVALID_REQUEST؛ Knowledge برای AI_KNOWLEDGE_INVALID_REQUEST / AI_RAG_CONTEXT_TOO_LARGE از 422 استفاده می‌کند. validation خود MVC contract مسیر جدا دارد|
|دادهٔ منتشرنشده، آماده‌نبودن یا نسخهٔ متعارض|409 AI_SOURCE_NOT_READY، AI_SOURCE_CONTEXT_MISMATCH، AI_SOURCE_NOT_INGESTED، AI_SOURCE_PROCESSING، AI_SOURCE_PROCESSING_FAILED یا AI_SOURCE_VERSION_CONFLICT با توجه به منشأ|
|لغو یا انقضای authority، revision ناسازگار، snapshot ناقص|ACL جاری deny/conceal می‌کند. برای سه مفهوم اختصاصی Scoped هنوز HTTP/code مصوبی وجود ندارد. adapter کل نتیجه را غیرقابل‌مصرف علامت بزند؛ نبود شاهد معتبر با Empty موفق عوض نشود|
|پاسخ provider نامعتبر|502 AI_KNOWLEDGE_RESPONSE_INVALID یا AI_RAG_RESPONSE_INVALID؛ envelope یا citation مردود به مدل/کاربر تحویل نشود|
|timeout / outage|504 AI_KNOWLEDGE_TIMEOUT یا AI_KNOWLEDGE_POLLING_TIMEOUT؛ 503 AI_KNOWLEDGE_UNAVAILABLE، AI_VECTOR_UNAVAILABLE، AI_EMBEDDING_UNAVAILABLE یا AI_RAG_GENERATION_UNAVAILABLE؛ Chat نیز AI_SERVICE_TIMEOUT و AI_SERVICE_UNAVAILABLE دارد|
|محدودیت موقت|429 AI_KNOWLEDGE_RATE_LIMITED برای rate limit؛ محدودیت فنی با سهمیهٔ تجاری فرق دارد|

AiKnowledgeOptions پیش‌فرض timeout تماس ۳۵ ثانیه و polling وضعیت ۲۰ تلاش، فاصله ۵۰۰ms، سقف کل ۶۰ ثانیه دارد. اینها defaults قابل‌پیکربندی‌اند. برای عملیات خواندنی جدید retry خودکار مصوب نیست؛ retry تنها در زمان و scope جاری و پس از بازاعتبارسنجی. replay پاسخ نامعلوم یا mutation جدید با idempotency نامشخص مجاز نیست. در timeout یا outage هیچ مجوز یا منبع جایگزین وسیع‌تری باز نشود.

پیش از شروع پاسخ، خطاهای Backend به HTTP و ProblemDetails نگاشت می‌شوند. پس از شروع SSE کد HTTP قابل تغییر نیست؛ event خطای terminal یا قطع stream پایان ناموفق است. فقط completion معتبر موفقیت محسوب می‌شود. grounded streaming در مسیرهایی که backend پشتیبانی نمی‌کند به حالت موفق شبیه‌سازی نمی‌شود. در مدل AI طبق PDF، استثنای غیرمنتظرهٔ آماده‌سازی قبل از StreamingResponse به JSON پالایش‌شدهٔ 503 AI_MODEL_UNAVAILABLE نگاشت می‌شود و نبود عادی chunk بدون فراخوانی مدل مسیر پاسخ عادی خود را دارد. این رفتار گزارش AI از اجرای مشترک متمایز است. SourcesOnly ↔ منبع ناکافی مجوز fallback عمومی ایجاد نمی‌کند.

[نگاشت HTTP](../../../MakanApp.Api/Errors/GlobalExceptionHandler.cs) و [ثابت‌های Knowledge](../../../MakanApp.Application/Knowledge/AiKnowledgeContracts.cs).


در مرجع AI، ACCESS_REJECTED، CLARIFICATION_REQUIRED، SOURCE_NOT_FOUND، FOUND و VISUAL_CONTEXT_REQUIRED خروجی‌های داخلی هستند. برای outcome بدون قطعهٔ مجاز پاسخ عمومی Chat HTTP 200 و در Stream توالی start/delta/done برای پیام عمومی گزارش شده است؛ اینها موفقیت ارسال محتوای خصوصی نیستند. خطای غیرمنتظره در مرحلهٔ prepare قبل از SSE به 503 می‌رسد. در VISUAL_CONTEXT_REQUIRED با قطعهٔ واقعاً مجاز، مدل می‌تواند فقط همان شاهد با علامت محدودیت را ببیند؛ پاسخِ بدون قطعه provider را فرا نمی‌خواند. در نسخهٔ فعلی AI تنها evidence سریال‌شده وارد prompt منبع‌محور می‌شود؛ history، context عمومی، seal و شناسه‌های مالک نباید وارد prompt شوند.
