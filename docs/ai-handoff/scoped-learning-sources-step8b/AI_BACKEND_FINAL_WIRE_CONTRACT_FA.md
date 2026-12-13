# نسخهٔ پیشنهادی نهایی Backend برای پذیرش دو تیم

این قرارداد برای `scoped-v1` ساخته شده و اجرای مشترک آن هنوز تأیید نشده است. در Backend فقط کلاینت مستقل `ScopedWireClient` و مدل‌های نسخه‌دار اجرا می‌شوند. در AI باید route جدید و کنترل‌های این سند پیاده شوند. `AiChatService.ChatAsync`، `StreamChatAsync` و `AiController.StreamChat` فعلاً همان مسیرهای قبلی‌اند. هیچ callback، دسترسی عمومی به source، انتقال فایل، مسیر اینترنتی تازه یا سیم‌کشی فعال در Chat ایجاد نشده است.

## تبادل

برای هر سطر جدول، Backend با mTLS اختصاصی و `Content-Type: application/json` روی HTTPS خصوصی فقط یک `POST /internal/scoped-learning-sources/v1/exchange` به AI انجام می‌دهد. مقصد ثابت همان محیط است. هدر قراردادی تازه نداریم. هیچ JWT، cookie، هویت خوداظهاری، SessionId، مشخصات اتصال یا Header کاربر در درخواست قرار نمی‌گیرد. [OpenAPI](AI_SCOPED_WIRE_OPENAPI.json) با نسخهٔ ۳٫۱ و [درخواست](AI_SCOPED_REQUEST_SCHEMA.json)، [پاسخ](AI_SCOPED_RESPONSE_SCHEMA.json) و [خطا](AI_SCOPED_ERROR_SCHEMA.json) با Draft 2020-12 تعریف شده‌اند. نبود servers در OpenAPI مجوز ارسال به میزبان نمایش‌دهنده نیست. فقط مقصد خصوصی تأییدشده مجاز است.

|operation|sequence و mode|محتوا و شرط اجرا|پاسخ ۲۰۰|
|---|---|---|---|
|prepare|۰، chat یا stream|پس از PrepareAsync، authority کامل، question=null و evidence خالی. بررسی مجوز، زنجیره، آمادگی، صحت و پوشش کامل ایندکس بدون تولید پاسخ، تماس مدل یا واگذاری متن به Provider|ready با text=null و فهرست شاهد غیرخالی برای تمام پین‌ها|
|consume|۱، همان mode|پس از تطبیق شاهد و RevalidateAsync، سؤال غیرسفید و همان فهرست مرتب. AI مجوز و ایندکس همان snapshot را مقایسه و تولید را حداکثر یک بار شروع می‌کند|در chat فقط done، در stream یکی از delta یا done با متن|
|next|۲ تا ۲۵۶، فقط stream|پس از delta و بازبینی جدید، question=null، همان فهرست. هر فراخوانی فقط یک قطعه از همان تولید را می‌گیرد|delta یا done با متن. در ۲۵۶ فقط done|

text در done فقط بخش پایانی است. تکرار متن قطعات قبل ممنوع است. مصرف‌کننده متن قطعات را به ترتیب متصل می‌کند. پاسخ بدون متن معتبر، JSON اضافه، فیلد تکراری، تغییر حتی یک شاهد، status ناسازگار، ترتیب اشتباه، تجاوز از حد یا قطع جریان، پایان موفق ندارد. در صورت نبود محتوا از خطای متناسب استفاده شود. نمونه‌های هر پنج تبادل و چهار رد در [examples](Fixtures/examples) هستند. در منفی‌های scope و revision مبنا `chat-consume-request.json` و برای expiry ساعت `2026-12-11T08:01:00Z` است. مثال‌ها هرکدام روی وضعیت جدا اجرا شوند.

## قرارداد نمایش و قیود در زمان اجرا

- JSON UTF-8 با نام snake_case حساس به حروف و بدون کلید اضافه. تمام کلیدها حتی nullable حاضرند. نام enumها و شناسه‌ها عین Schema هستند. Guid با حروف کوچک و خط تیره، زمان UTC با Z و حداکثر هفت رقم کسری، digest شصت‌وچهار رقم hex کوچک و عدد صحیح بدون تبدیل از رشته. مقایسهٔ اشیاء بر اساس مقدار است و ترتیب آرایه‌ها حفظ می‌شود. AI نیز قبل از تبدیل نوع مقادیر تکراری و نوع نادرست را رد کند.
- سقف هر جهت هر POST برابر ۱٬۰۴۸٬۵۷۶ بایت، مهلت HTTP هر تماس ۳۵ ثانیه و عمر کل authority حداکثر ۳۰۰ ثانیه است. تحویل بعد از انقضا مسدود است. پرسش تا ۴۰۰۰ و مجموع متن خروجی تا ۳۲۷۶۸ Unicode scalar مطابق `AiConversationTurn`. بین ۱ تا ۳۲ منبع یکتا، حداکثر ۲۵۶ نسخه در کل زنجیره‌ها و حداکثر ۲۵۶ شاهد. تجزیه یا کوتاه‌سازی پنهان ممنوع است.
- `binding` شامل نسخه، شناسهٔ همبستگی ثابت در هر اجرا، request_id یکتای هر تماس، mode، operation، sequence و سه revision است. پاسخ موفق باید دقیقاً همان binding را بازگرداند. در خطا version و شناسه‌ها و code اجباری‌اند. null در شناسه‌ها فقط برای envelope غیرقابل خواندن است و کلاینت آن را پاسخ معتبرِ قابل انتساب تلقی نمی‌کند. انتقال شناسه‌ها به مدل یا لاگ متن خام مجاز نیست.
- AI باید پیش از اثر، با عملیات اتمیک بین replicaها، ترکیب هویت peer و محیط و correlation_id را به همان authority، نخستین binding، mode، مرحله و شاهد قفل کند. request_id مصرف‌شده، شمارهٔ تکراری، مصرف دوم، next بدون delta، شناسهٔ ناشناخته در consume و هر درخواست پس از done رد می‌شود. در رقابت فقط یک برنده مجاز است. نشانگر مصرف تا انتهای اعتبار، حتی پس از قطع اتصال، نگه داشته شود. با فقدان state یا خطای ثبت، درخواست‌های وابسته مسدود شوند. بازپخش خودکار یا retry کاربردی وجود ندارد. این کنترل سمت AI نیازمند شواهد مستقل است.

## نگاشت خطاها

status چپ و code کوچک مربوط به قرارداد جدیدند. ستون آخر قرارداد موجود `GlobalExceptionHandler` پیش از شروع پاسخ را نشان می‌دهد. هیچ پیام داخلی، stack، مسیر فایل، دادهٔ کاربر یا بدنهٔ خام پاس داده نمی‌شود.

|Wire|کدها|Backend|
|---|---|---|
|شکست TLS یا transport|قطع بدون HTTP|503 AI_SERVICE_UNAVAILABLE|
|403|invalid_peer پس از handshake|503 AI_SERVICE_FORBIDDEN|
|400|invalid_contract|400 AI_SOURCE_REQUEST_INVALID|
|403|invalid_principal، unauthorized_scope، invalid_grant، revoked_authority|403 AI_SOURCE_NOT_ALLOWED|
|404|source_missing|404 AI_SOURCE_NOT_FOUND|
|409|expired_authority، revision_mismatch، snapshot_mismatch|409 AI_SOURCE_CONTEXT_MISMATCH|
|409|replay|409 AI_SOURCE_OPERATION_CONFLICT|
|409|source_not_ready، index_version_mismatch، invalid_provenance، incomplete_snapshot|409 AI_SOURCE_NOT_READY|
|۵۰۴ یا timeout کلاینت|timeout|504 AI_SERVICE_TIMEOUT|
|503|service_unavailable|503 AI_SERVICE_UNAVAILABLE|
|پاسخ ناشناخته یا دادهٔ ناسازگار|تطبیق ممکن نیست|502 AI_RESPONSE_INVALID|

رد دسترسی محلی ممکن است پیش از هر POST اتفاق بیفتد. Store برای زنجیرهٔ ناموجود یا خارج از ACL از AI_SOURCE_NOT_ALLOWED، برای نسخهٔ نامعتبر از AI_SOURCE_NOT_READY و برای تغییر اثرانگشت از AI_SOURCE_CONTEXT_MISMATCH استفاده می‌کند. درگاه غیرفعال AI_FEATURE_DISABLED می‌دهد. خطای رکورد تشخیص‌ناپذیر نباید وجود منبع را فاش کند. statusهای جدول از نگاشت نرم‌افزار استخراج شده‌اند و نتیجهٔ HTTP مشترک محسوب نمی‌شوند.

## مرز SSE

در قرارداد عمومی موجود اولین MoveNextAsync پیش از شروع پاسخ است. خطای اولیه ProblemDetails می‌شود. پس از شروع، کنترلر فقط AI_RESPONSE_INVALID، AI_SERVICE_TIMEOUT، AI_SERVICE_UNAVAILABLE، AI_RATE_LIMITED یا AI_CONTEXT_NOT_ALLOWED را مستقیماً عبور می‌دهد. سایر موارد از جمله رد ACL منبع به AI_STREAM_FAILED در رویداد خطا تبدیل می‌شوند. با قطع کاربر CancellationToken به لایه‌های پایین منتقل می‌شود. در اتصال آینده، پیش از اولین قطعه باید درگاه Scoped مجوز را دوباره بررسی کرده باشد. خطای بعدی اجازهٔ done، ثبت پاسخ کامل یا جایگزینی با پاسخ عمومی را نمی‌دهد. runner داخلی عملیات HTTP مرحله‌ای دارد و SSE عمومی جدید ایجاد نمی‌کند.
