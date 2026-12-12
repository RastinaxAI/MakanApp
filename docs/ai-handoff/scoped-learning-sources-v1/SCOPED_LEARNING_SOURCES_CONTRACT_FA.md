# قرارداد خواندن منابع آموزشی | وضعیت برای بازبینی مشترک

نسخهٔ تحویل مستندات `scoped-learning-sources-review/1` است. این شناسه نسخهٔ یک پروتکل عملیاتی نیست. ارسال دادهٔ خصوصی به Adapter جدید تا تصویب هویت همتا و پذیرش مشترک بسته است.

|مسیر و جهت|ورودی معتبر|خروجی و حدود تضمین|
|---|---|---|
|Client → Backend، `GET/PUT /api/v1/ai/assistant-context`|نشست معتبر؛ در PUT انتخاب نوع context، شناسهٔ عملیات و selectorهای مرتبط|انتخاب جاریِ محدود به نشست با اعتبارسنجی روابط؛ انتخاب تازه نسخهٔ context را تغییر می‌دهد|
|Client → Backend، `POST /api/v1/ai/sources/preflight`|عملیات و منابع درخواستی|پاسخ عمومی شامل Authorized، RetrievalAvailable، SelectedCount، ErrorCode، CommercialStatus و Versions است. Manifest داخلی به Client صادر نمی‌شود|
|Client → Backend، `POST /api/v1/ai/chat` و `/stream`|پیام، ارجاع مکالمه و انتخاب منابع؛ class از انتخاب معتبر نشست می‌آید|پاسخ Chat یا رویدادهای SSE؛ محدودیت مستقلی برای grounded streaming وجود دارد|
|Backend → AI، قرارداد `v1`|requestId، correlationId، actor و scope ساخته‌شده در Backend همراه payload همان use case|DTO پاسخ همان عملیات؛ جزئیات authority، مجوز فرزند، نسخهٔ ACL و snapshot کامل در این wire نیست|
|Client → Backend، `POST /api/v1/ai/knowledge/retrieve` و `/rag/answer`|KnowledgeQueryCommand شامل query و زوج‌های sourceId/version پیشنهادی|Backend مجوز را دوباره می‌خواند، پاسخ داده‌سنجی می‌شود|
|Backend → Knowledge، `knowledge-v1`|در ingest بایت و metadata همان نسخه؛ در retrieve مجموعهٔ مجاز و محدودیت نتایج؛ در RAG شواهد خوانده‌شده مبنای اعتبارسنجی‌اند|status یا شواهد دارای متن و citation یا پاسخ مقید به شواهد؛ index فهرست مجوز نیست|

برای شکل دقیق درخواست و پاسخ **API عمومی جاری** از [OpenAPI](contracts/existing-backend.openapi.json) و [JSON Schema](contracts/existing-dtos.schema.json) استفاده کنید. در جهت خروجی، [DTOهای Knowledge](../../../MakanApp.Application/Knowledge/AiKnowledgeContracts.cs) و [آماده‌سازی Chat](../../../MakanApp.Application/Ai/AiChatService.Preparation.cs) مرجع‌اند. نام مشابه مسیرها به معنی قابلیت فراخوانی در جهت عکس نیست.

### طرح پیشنهادی جهت تصویب

یک عملیات خواندنی Backend→AI، با مجوز حداقلی همتای مشخص روی کانال خصوصی با TLS و هویت متقابل، از افزودن سه endpoint عمومی جلوگیری می‌کند. مالک زیرساخت و دو تیم باید هویت مجاز peer، محدودیت عملیات، اعتبار زنجیرهٔ گواهی، چرخش و رفتار قطع ارتباط را تصویب کنند. Service Auth موجود خاموش می‌ماند. گواهی سرور به‌تنهایی، IP مبدأ، header نقش، JWT کاربر و correlationId اثبات اختیار مصرف‌کننده نیستند.

۱. Backend نشست و context جاری را مجدداً می‌خواند و مجموعهٔ دقیق نسخه‌های مجاز را محدود می‌کند. نتیجهٔ `resolve_authority` فقط برای همان عملیات، نقش، مدرسه، کلاس یا فرزند به‌کار می‌رود.
۲. `current_authorization_revision` به کل مجموعهٔ روابط مؤثر متصل می‌شود. `read_snapshot` همان principal و revision را با دادهٔ کامل و زمان‌های معتبر تطبیق می‌دهد. این سه نام مسئولیت‌های Python هستند.
۳. در طرح یک‌طرفه، اثبات جاری بودن مجوز تا لحظهٔ ساخت/ارسال bundle با Backend است. تضمین اعتبار در لحظهٔ مصرفِ دیرتر، به پروتکل بازاعتبارسنجی مورد توافق یا کنارگذاشتن نتیجه نیاز دارد. آزاد کردن محتوا برای Provider پیش از این کنترل مجاز نیست.
۴. درخواست پیشنهادی از نظر معنایی شامل نسخهٔ قرارداد، هویت و context مقید، زمان‌ها، revision مجوز/داده و سقف‌های مورد توافق است. پاسخ معنایی، نتیجهٔ خواندن کامل، نبود شواهد مجاز، یا شکست نوع‌دار است. تا تأیید تیم‌ها و محدودهٔ transport، نام JSON، route، header و schema شبکه برای آن تعیین نشده است.

برای سازگاری، قراردادهای فعلی و version headerهایشان حفظ می‌شوند. تغییر معنای owner، واحد version، semantics لغو، یا فیلد الزامی authorization نیازمند نسخه و پذیرش مستقل است. adapter نسخهٔ ناشناخته یا دادهٔ ناقص را مصرف نکند. نمونه‌های پوشهٔ fixtures شبکه یا اعتبارنامهٔ واقعی نیستند.


### استخراج قابل‌بررسی دو جهت شبکه

[Schema خروجی Backend](contracts/existing-upstream.schema.json) از هشت DTO در assembly واقعی Release با JsonSchemaExporter و گزینه‌های JsonSerializer متناظر با AiServiceClient و AiKnowledgeClient استخراج شده است. [نمونه‌های همان DTOها](fixtures/existing-upstream.json) با Draft 2020-12 اعتبارسنجی شده‌اند. schema فقط شکل serialization را توصیف می‌کند. کنترل‌های اختصاصی نسخه، محتوا، وضعیت HTTP و مجوز با کد و آزمون‌های مربوط برقرار می‌شوند. در Knowledge خطای property ناشناخته رد می‌شود. در ingest، metadata با application/json و بایت‌ها در part جداگانهٔ content به multipart افزوده می‌شوند. در این نمونه‌ها credential وجود ندارد. اعتبارسنج JSON جای کنترل‌های ValidateRetrieval، ValidateAnswer، reauthorization و محدودیت خواندن stream را نمی‌گیرد.

OpenAPI انتخاب‌شدهٔ Backend یازده path جاری دارد؛ GET فهرست منابع حفظ شده و operationهای نوشتن نامرتبط در این برش نیامده‌اند. `servers` محلی در برش انتشار داده نمی‌شود. مرجع سمت AI در تحویل مالک نسخهٔ متنی با پسوند فایل `.md.txt` است. در حالت معمول get_backend_source_adapter مقدار None دارد؛ SCOPED_LEARNING_SOURCES_ENABLED پیش‌فرض false است و فعال بودن سرویس عمومی AI جای تزریق adapter را نمی‌گیرد.


در KnowledgeAuthorizationService.ResolveCoreAsync برای یک درخواست، تکرار خود SourceId حتی با دو شمارهٔ نسخه رد می‌شود. در نتیجه از query دو نسخهٔ یک Source، زنجیرهٔ ancestor یا دو Publication موازی قابل دریافت نیست. ResolveForChatAsync می‌تواند pending را در مرحلهٔ تشخیص بپذیرد تا وضعیت آماده‌نبودن بازگردد. مسیر خواندن واقعی قواعد Published، Active، FileValidated، FileReady و CanDownload را جداگانه اعمال می‌کند و Library را کنار می‌گذارد.

**مسیر مطالعه در کد:** [AssistantContextController](../../../MakanApp.Api/Controllers/AssistantContextController.cs) → [AssistantContextResolver](../../../MakanApp.Application/Ai/AssistantContextResolver.cs) → [AiChatService.Preparation](../../../MakanApp.Application/Ai/AiChatService.Preparation.cs) → [KnowledgeAuthorizationService](../../../MakanApp.Application/Knowledge/KnowledgeAuthorizationService.cs) → [خواندن و تطبیق نسخه با SQL](../../../MakanApp.Infrastructure/Knowledge/EfEducationalSourceStore.Reads.cs) → [AiKnowledgeClient](../../../MakanApp.Infrastructure/Knowledge/AiKnowledgeClient.cs) → [اعتبارسنج پاسخ](../../../MakanApp.Infrastructure/Knowledge/AiKnowledgeClient.Validation.cs).
