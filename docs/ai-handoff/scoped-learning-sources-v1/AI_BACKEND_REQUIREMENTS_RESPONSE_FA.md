# پاسخ Backend به نیازمندی‌های Scoped Learning Sources v1

نسخهٔ بررسی ۲۰۲۶-۱۲-۱۲. هر ۱۲ صفحهٔ PDF نیازمندی و نسخهٔ متنی [مرجع مالک AI](../SCOPED_RUNTIME_INTEGRATION_FA.md.txt) کامل بررسی شدند. SHA256 متن دریافتی برابر `fcdd0877ae0b3dc87ec0abd20165aaae57a57de4b491bcfdc6d5e08d73de5b3f` است. مستند به runtime `b7475caeb462c2ce4d254b63aad4c6a2a8323d2b` در شاخهٔ feature/scoped-learning-sources-v1 مربوط است؛ SHA مستندات اعلامی `59e916f72158f23cd50618dde4a29dd64f5561e0` است. رفتار سمت AI از متن مالک استخراج شد. تست‌ها و شواهد مستقیم این مرحله متعلق به Backend هستند.

مبنای PDF در Backend برابر `c4738bab71e26a97f591163798738cb5502f3e24` است. HEAD محلی `90a32e8136a00af33a6769855bcc63be30bdd82b` به‌علاوه تغییرات قبلی STEP 4 در شاخهٔ feature/product-v6-backend-alignment بررسی شد. اثرانگشت سورس آزموده‌شده `d2003271f9d951c356b13af2ec883bd32ffb35772b7f0ebfff59e62a1ad21696` است. جدول مقایسه بر مبنای محتوای فایل با یکسان‌سازی پایان سطر است.

|مرجع|فایل جاری|تطبیق با SHA سند|نتیجهٔ خواندن|
|---|---|---|---|
|B01|[AiController.cs](../../../MakanApp.Api/Controllers/AiController.cs)|متفاوت|استخراج شناسه‌های کاربر و نشست از هویت تأییدشدهٔ میزبان|
|B02|[AiChatService.cs](../../../MakanApp.Application/Ai/AiChatService.cs)|متفاوت|هماهنگی Chat؛ ساخت context سازمانی و منابع در partialهای Preparation/History/Streaming نیز بررسی شد|
|B03|[AiChatContracts.cs](../../../MakanApp.Application/Ai/AiChatContracts.cs)|متفاوت|بدنهٔ عمومی و انتخاب منابع؛ فیلد مستقل ClassId در SendAiChatCommand وجود ندارد|
|B04|[AiSourceSelectionService.cs](../../../MakanApp.Application/Ai/AiSourceSelectionService.cs)|متفاوت|preflight و pin نسخه برای retry؛ محدودیت انتخاب Chat|
|B05|[EfEducationalSourceStore.cs](../../../MakanApp.Infrastructure/Knowledge/EfEducationalSourceStore.cs)|متفاوت|مالکیت Personal، مجوز نویسندهٔ کلاس و آمادگی منبع|
|B06|[EfSchoolReadStore.cs](../../../MakanApp.Infrastructure/Academic/EfSchoolReadStore.cs)|یکسان|مجوز مطالعه/مدیریت کلاس از ثبت‌نام، انتساب یا مدیریت در سازمان|
|B07|[GuardianAccessContextResolver.cs](../../../MakanApp.Application/Guardian/GuardianAccessContextResolver.cs)|یکسان|حل رابطهٔ جاری والد و فرزند؛ به‌تنهایی مجوز منبع نیست|
|B08|[AiSourceSelectionContracts.cs](../../../MakanApp.Application/Ai/AiSourceSelectionContracts.cs)|یکسان|manifest شامل scope و owner و revision؛ preflight محتوا تحویل نمی‌دهد|
|B09|[EfAiSourceAuthorizationService.cs](../../../MakanApp.Infrastructure/Ai/EfAiSourceAuthorizationService.cs)|یکسان|revision از دو rowversion و بررسی version pin و scope|
|B10|[EducationalSource.cs](../../../MakanApp.Domain/Knowledge/EducationalSource.cs)|یکسان|scope، مالک، وضعیت و pointer انتشار|
|B11|[EducationalSourceVersion.cs](../../../MakanApp.Domain/Knowledge/EducationalSourceVersion.cs)|متفاوت|version مرکب، ارتباط با FileAsset، انتشار و Safety|
|B12|[AiKnowledgeContracts.cs](../../../MakanApp.Application/Knowledge/AiKnowledgeContracts.cs)|یکسان|DTOهای دریافت وضعیت، محتوا و citation نسخه‌دار|
|B13|[KnowledgeIntegrationService.cs](../../../MakanApp.Application/Knowledge/KnowledgeIntegrationService.cs)|متفاوت|ingest/retrieve/RAG و reauthorization هنگام مصرف|
|B14|[GlobalExceptionHandler.cs](../../../MakanApp.Api/Errors/GlobalExceptionHandler.cs)|متفاوت|HTTP و ProblemDetails محدود به exception شناخته‌شده|
|B15|[HmacAiServiceCredentialProvider.cs](../../../MakanApp.Infrastructure/Ai/HmacAiServiceCredentialProvider.cs)|یکسان|اعتبارنامهٔ سرویس، فاقد هویت آموزشی؛ در سیاست جاری غیرفعال|
|B16|[EfEducationalSourceStore.Reads.cs](../../../MakanApp.Infrastructure/Knowledge/EfEducationalSourceStore.Reads.cs)|یکسان|pagination و metadata؛ فاقد تضمین snapshot چندصفحه‌ای|
|B17|[AI_SOURCE_SELECTION_AND_AUTHORIZATION_FA.md](../../../docs/ai-handoff/AI_SOURCE_SELECTION_AND_AUTHORIZATION_FA.md)|یکسان|معنای pin و محدودیت تجاری/مجوز جاری با لحاظ override رایگان|
|B18|[EfAiScopeStore.cs](../../../MakanApp.Infrastructure/Ai/EfAiScopeStore.cs)|متفاوت|نگاشت کلاس، شخص سازمانی، عضویت و انتساب|
 
پیکربندی EF در EducationalSourceConfiguration و AiSourceSelectionConfiguration و Migrationهای AddScopedEducationalSources و AddAiSourceSelectionPins نیز بررسی شدند. انتخاب دستیار با AssistantContextSelectionConfiguration و مسیر PUT context پیگیری شد. در wire خروجی از AiKnowledgeClient.Validation و AiKnowledgeOptions، و در API از OpenAPI استخراج‌شدهٔ همین fingerprint استفاده شد.

[ماتریس هشت شکاف](G01_G08_TRACEABILITY_MATRIX.csv) مسئول، تصمیم و شاهد هر ردیف را مشخص می‌کند. [قرارداد خواندن](SCOPED_LEARNING_SOURCES_CONTRACT_FA.md)، [پذیرش مشترک](JOINT_ACCEPTANCE_T01_T12_FA.md)، [تصمیم‌های باز](PRODUCT_DECISIONS_REQUIRED_FA.md) و [نتیجهٔ اجرایی](FINAL_EXECUTIVE_REPORT_FA.md) تحویل این مرحله‌اند. منشأ هر آزمون و تفاوت آزمون محلی Backend با اجرای واقعی Adapter ثبت شده است.

تیم Backend مرجع نشست، نقش، انتساب، ثبت‌نام، Guardian، مجوز جاری و metadata منبع است. تیم AI مسئول adapter، استخراج/OCR، chunk/index، retrieval، prompt، مدل و citation است. سیاست فعال بودن AI و Knowledge در Test و Production، خاموش بودن Service Auth، Commerce Enforcement خاموش، AI Unmetered، مدرسهٔ رایگان و پیام‌رسان سراسری محفوظ‌اند. تاریخ و هزینهٔ اجرای تغییرات پیشنهادی پس از تأیید محدوده با تیم مسئول تعیین می‌شود.
