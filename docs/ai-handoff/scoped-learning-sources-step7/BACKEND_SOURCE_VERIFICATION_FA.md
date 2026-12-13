# رسید تطبیق سورس Backend

## نتیجهٔ بررسی تاریخچه

روی شاخهٔ `feature/product-v6-backend-alignment` در آغاز، سه کامیت محلی بالای `90a32e8136a00af33a6769855bcc63be30bdd82b` وجود داشت. دامنهٔ هر سه با رسید STEP 6 تطبیق داده شد. در آن نقطه ثبت تمام تغییرات تأییدشده کامل نبود.

|کامیت|تعداد مسیر در همان کامیت|محتوا|
|---|---:|---|
|c720c8d|۱۳|پیش‌نیاز OTP از STEP 4، رزرو پایدار، تست و Migration|
|a198815|۲۲|تحویل اولیهٔ STEP 5، شواهد، قراردادها و نمونه‌ها|
|a7a5028|۴۲|پیاده‌سازی STEP 6، مالکیت، کنترل دسترسی، انتقال خاموش، Migration و تست و اسناد|
|bb781b8|۵|تست‌های STEP 1 برای جداسازی محیط Realtime و پایداری آزمون AI|
|b144d6a|۲۳|تأسیس رایگان، حفاظت پرداخت قدیمی، مستندات سیاست و تست‌های STEP 2|
|81bcb68|۲۶|باقی STEP 4 شامل دسترسی به تاریخچهٔ دستیار، چرخهٔ کلاس، فهرست‌ها، OpenAPI و تست‌ها|

STEP 3 بازبینی آمادگی بود و تغییر Runtime ثبت‌نشده‌ای برای آن شناسایی نشد. در تحویل STEP 7 فقط مستندات، فهرست قرارداد و هش‌ها افزوده می‌شوند. در دو سند STEP 5 به نام‌های AI_BACKEND_REQUIREMENTS_RESPONSE_FA.md و FINAL_REGRESSION_REPORT_FA.md هر کدام یک فاصله در خط خالی برای رفع خطای git diff --check حذف شده است. رسیدهای قبلی مربوط به نسخهٔ تاریخی همان زمان‌اند.

## منبع شواهد

هنگام اجرای تست‌ها HEAD هنوز روی مبنای قبلی بود. تطبیق براساس درخت واقعیِ شامل فایل‌های جدید انجام شد. پس از ثبت ۵۴ مسیر، آخرین کامیت شامل کد `81bcb684b92d831e008e2ecf85107e6db47f07da` است. این مقدار و شناسهٔ محتوای Git برای پرهیز از ارجاع حلقوی مستقل از کامیت نهایی اسناد هستند.

۱. مسیرهای ثبت‌شده و فایل‌های جدید خارج از ignore به ترتیب واژه‌نامه‌ای خوانده شدند. دامنهٔ STEP 6 شامل پیشوندهای `MakanApp.`، `tests/`، `tools/ai/`، `tools/organization/` و `Directory.` و پسوندهای cs، csproj، json، props، targets و config با نقطه است. از بایت دقیق هر فایل SHA256 گرفته شد. SHA256 روی UTF-8 حاصل از `json.dumps(files, sort_keys=True)` برای نگاشت مسیر با جداکنندهٔ / به هش محاسبه شد.

۲. اثر انگشت خام ۱۷۰۱ فایل برابر `538ac2de01658b290e496782f8caca255c3b4bdf1d05daed98bbc0cbf457da01` است. هش هر رسید با سند ثبت‌شدهٔ STEP 6، موفقیت فرایند، یکسان‌بودن سورس قبل و بعد و شمار رویدادهای هر مجموعه تطبیق داده شد. مجموعهٔ نام تست‌ها با احتساب تکرار در دو دور یکسان است.

۳. فهرست مسیرها با Git tree دقیقاً برابر است. شناسهٔ blob هر فایل با محتوای آن مقایسه شد. در ۱۶۷۳ مسیر تبدیل CRLF به LF برای تطبیق لازم بود. اثر انگشت **بایت‌های خود Git** برای کنترل روی سکوی دیگر `08b854c5e4f9b61523f79c749e59de86d1a84193c755e29816df50bd538994d1` است. این هش دوم جایگزین هش آزمایش‌های ویندوز نمی‌شود.

|شاهد STEP 6|Unit|Integration|Architecture|جمع|Failed|Skipped|
|---|---:|---:|---:|---:|---:|---:|
|full-1|۱۶۱۶|۲۴۴۰|۱۶|۴۰۷۲|۰|۰|
|full-2|۱۶۱۶|۲۴۴۰|۱۶|۴۰۷۲|۰|۰|

Restore و هر دو Build از نوع Release در شواهد قبلی موفق، با صفر خطا و هشدار بودند. ۲۷۹ آزمون Unit و ۲۴۹ آزمون Integration متمرکز در شمار کل دوباره منظور نشده‌اند. شواهد پیشین روی SQL ایزوله تولید شده‌اند. در STEP 7 به دلیل یکسانی سورس هیچ Restore، Build، تست .NET یا EF مجدد اجرا نشد. بررسی تازه شامل تطبیق بایت‌ها، اعتبارسنجی Schema و کنترل بسته است.

## ۵۵ ورودی آغاز کار

۳۲ Source، ۱۷ Tests و ۶ Documentation. در این ۵۵ ورودی Migration، Private Configuration، Generated Artifacts یا Unrelated Changes مستقل وجود نداشت. Migrationها قبلاً ثبت شده بودند. یک ورودی Documentation سند دریافتی تیم AI است. این ورودی صرفاً مرجع باقی ماند. ۵۴ مسیر دیگر با هش آغاز کار و دامنه‌های مراحل قبلی تطبیق دارند. چهار فایل تنظیمات مبنا، Development، Test و Production تغییر نکردند. دو فایل خصوصی محیطی ignored و خارج از index هستند.

|دسته|مرحله و وضعیت|مسیر|
|---|---|---|
|Tests|STEP1 · bb781b8|`tests/MakanApp.IntegrationTests/AiV1ControlledTransportTests.cs`|
|Tests|STEP1 · bb781b8|`tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs`|
|Tests|STEP1 · bb781b8|`tests/MakanApp.IntegrationTests/MessagingP1MultiDeviceAcceptanceTests.cs`|
|Tests|STEP1 · bb781b8|`tests/MakanApp.IntegrationTests/MessagingRealtimeAcceptanceIsolationTests.cs`|
|Tests|STEP1 · bb781b8|`tests/MakanApp.IntegrationTests/OfficialSpacesRealtimeTests.cs`|
|Documentation|STEP2 · b144d6a|`AGENTS.md`|
|Source|STEP2 · b144d6a|`MakanApp.Api/Controllers/SchoolApplicationsController.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Api/Errors/GlobalExceptionHandler.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Api/OpenApi/SchoolOperationTransformer.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Application/Organization/SchoolApplicationService.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Application/Platform/ISchoolProvisioningWorkHandler.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Domain/Platform/PlatformProvisioningRequest.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Infrastructure/Commerce/EfOrderPaymentStore.SchoolApplications.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Infrastructure/Commerce/EfOrderPaymentStore.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Infrastructure/Organization/EfSchoolApplicationStore.Recovery.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Infrastructure/Organization/EfSchoolApplicationStore.Workflow.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Infrastructure/Organization/EfSchoolApplicationStore.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Infrastructure/Platform/EfPlatformOperationsStore.SchoolProvisioning.cs`|
|Source|STEP2 · b144d6a|`MakanApp.Infrastructure/Platform/EfPlatformOperationsStore.cs`|
|Documentation|STEP2 · b144d6a|`docs/product-v6/CURRENT_RELEASE_SCOPE_FA.md`|
|Documentation|STEP2 · b144d6a|`docs/product-v6/SCHOOL_APPLICATION_ADMIN_HANDOFF_FA.md`|
|Documentation|STEP2 · b144d6a|`docs/product-v6/SCHOOL_APPLICATION_FRONTEND_HANDOFF_FA.md`|
|Documentation|STEP2 · b144d6a|`docs/product-v6/SCHOOL_PROVISIONING_API_CONTRACT_FA.md`|
|Tests|STEP2 · b144d6a|`tests/MakanApp.IntegrationTests/FreeAccessHistoricalUsageTests.cs`|
|Tests|STEP2 · b144d6a|`tests/MakanApp.IntegrationTests/FreeSchoolProvisioningTests.cs`|
|Tests|STEP2 · b144d6a|`tests/MakanApp.IntegrationTests/OfficialSpacesMaintenanceTests.cs`|
|Tests|STEP2 · b144d6a|`tests/MakanApp.IntegrationTests/SchoolInitialManagerProvisioningTests.cs`|
|Source|STEP2 · b144d6a|`tools/organization/MakanApp.OfficialSpacesMaintenance/Program.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Api/Controllers/AiController.Streaming.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Api/Controllers/ClassesController.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Api/Controllers/ScheduleController.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Api/OpenApi/AiInvocationOperationTransformer.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Api/OpenApi/ApiContractOperationTransformer.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Academic/AcademicAbstractions.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Academic/AcademicContracts.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Academic/AcademicService.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Academic/AcademicSessionAbstractions.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Academic/AcademicSessionService.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Ai/AiChatAbstractions.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Ai/AiChatService.History.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Ai/AiChatService.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Application/Ai/AiConversationContracts.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Infrastructure/Academic/EfAcademicSessionStore.Reads.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Infrastructure/Academic/EfAcademicStore.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Infrastructure/Ai/EfAiConversationStore.History.cs`|
|Source|STEP4 · 81bcb68|`MakanApp.Infrastructure/Ai/EfAiConversationStore.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.IntegrationTests/AcademicClassActivationTests.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.IntegrationTests/AcademicEndpointsTests.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.IntegrationTests/AdaptiveAiHistoryTests.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.IntegrationTests/AdaptiveAiOpenApiTests.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.IntegrationTests/AdaptiveAiSourcesTests.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.IntegrationTests/AssistantHistoryDiscoveryTests.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.IntegrationTests/SessionAttendanceEndpointsTests.cs`|
|Tests|STEP4 · 81bcb68|`tests/MakanApp.UnitTests/Ai/MemoryAiConversations.cs`|
|Documentation|سند مرجع ورودی، حفظ محلی بدون ثبت|`docs/ai-handoff/SCOPED_RUNTIME_INTEGRATION_FA.md.txt`|
