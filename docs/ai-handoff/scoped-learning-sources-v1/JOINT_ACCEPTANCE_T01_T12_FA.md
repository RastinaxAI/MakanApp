# پذیرش آفلاین T01–T12

قرارداد تحویل `scoped-learning-sources-review/1`، مرجع Backend `90a32e8136a00af33a6769855bcc63be30bdd82b` با fingerprint `d2003271f9d951c356b13af2ec883bd32ffb35772b7f0ebfff59e62a1ad21696`. مرجع Runtime طرف AI `b7475caeb462c2ce4d254b63aad4c6a2a8323d2b` است. این مقادیر برای هر ردیف جدول زیر مشترک‌اند. [ورودی ۱۲ سناریو و ۶۲ حالت](fixtures/joint-scenarios.json)، [نمونهٔ داخلی AI](fixtures/ai-model-example.json)، [نمونه‌های API فعلی](fixtures/existing-contract.json) و [نمونهٔ تماس Backend با upstream](fixtures/existing-upstream.json) فاقد هویت و محتوای واقعی‌اند.

ردیف‌ها سه سطح شاهد دارند: اعتبار ساختاری fixture، اجرای واقعی تست Backend و اجرای مشترک Adapter. نتیجهٔ تست محلی برای یک رفتار جاری، پذیرش قرارداد آینده را اثبات نمی‌کند. در موارد منع دسترسی، معیار مشترک شامل صفر بایت متن غیرمجاز در evidence و صفر فراخوانی Provider برای پیام رد است. برای T07 در صورت تغییر پس از یک تماس مجاز، تضمین قابل‌سنجش جلوگیری از تحویل/مصرف *بعدی* است، نه انکار همان تماس قبلی. در T11 قطعهٔ بصری مجاز می‌تواند همراه محدودیت روشن وارد مدل شود.

رسید آزمون مبنای این جدول: `full.json`، SHA256 `44f1ce9ecc85ae531395ba168cb9e8e591979170e7d18dc7631ac0d31ba0e499`. آزمون متمرکز مستقل `focused.json` شامل 126 مورد است.

## T01 — Feature Disabled / Enabled

- شناسهٔ fixture: `SLS-T01` (2 حالت).
- انتظار: آزمودن هر دو جهت flag؛ در حالت فعال فقط همان نسخهٔ مجاز وارد evidence شود
- نتیجه: شاهد محلی برای زیرمجموعهٔ فعلی موجود است؛ اجرای دوطرفهٔ همین سناریو معلق است.
- مسئولیت Backend: آزمون خاموشی AI و مسیر authorized RAG فعلی
- مسئولیت AI: شمارندهٔ متدهای adapter در حالت خاموش و marker یکتای نسخه در حالت روشن

شاهد اجرایی:

- `MakanApp.IntegrationTests.AiChatEndpointsTests.DisabledAiNeverReserves` — 1 Passed در اجرای کامل STEP 5
- `MakanApp.IntegrationTests.MessagingEndpointsTests.AdaptiveSourcesOnlyUsesExactAuthorizedRagAndHistoryCannotOutliveSourceAcl` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed

## T02 — Actor and Scope Forgery

- شناسهٔ fixture: `SLS-T02` (6 حالت).
- انتظار: سازمان، نقش، class یا child خوداظهاری اعتبار ایجاد نکند؛ پیش از snapshot و provider رد شود
- نتیجه: شاهد محلی برای زیرمجموعهٔ فعلی موجود است؛ اجرای دوطرفهٔ همین سناریو معلق است.
- مسئولیت Backend: نشست معتبر و selectorهای غیرمجاز، عدم تماس برای منبع خارجی
- مسئولیت AI: برابری actor/selection با claims مورد اعتماد، شمارندهٔ provider صفر

شاهد اجرایی:

- `MakanApp.IntegrationTests.CommercialSubscriptionEndpointsTests.ProductV6AssistantSelectionCannotGrantForeignRoleOrSilentlyMutateSchoolWorkspace` — 1 Passed در اجرای کامل STEP 5
- `MakanApp.IntegrationTests.MessagingEndpointsTests.KnowledgeForeignSourceIsConcealedBeforeHttpPinAndQuota` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed

## T03 — Class and Child Selection Isolation

- شناسهٔ fixture: `SLS-T03` (7 حالت).
- انتظار: کلاس دیگری حتی با عضویت معتبر انتخاب فعلی نیست؛ والد نباید union منابع دو فرزند بگیرد
- نتیجه: شاهد محلی برای زیرمجموعهٔ فعلی موجود است؛ اجرای دوطرفهٔ همین سناریو معلق است.
- مسئولیت Backend: انتخاب کلاس جاری؛ مجوز Parent→ClassShared در Backend جاری بسته
- مسئولیت AI: تطبیق selected child با child grant و allowlist سطح context، عدم نشت برادر/خواهر

شاهد اجرایی:

- `MakanApp.IntegrationTests.CommercialSubscriptionEndpointsTests.ProductV6AssistantClassSelectionRejectsOtherClassEvenWhenManagerCanAccessBoth` — 1 Passed در اجرای کامل STEP 5

## T04 — Private Source Ownership

- شناسهٔ fixture: `SLS-T04` (7 حالت).
- انتظار: Teacher/Student مالک مجاز فقط با تطابق حساب و شناسهٔ نقش؛ Parent، Manager و مالک دیگر مردود
- نتیجه: شاهد محلی برای زیرمجموعهٔ فعلی موجود است؛ اجرای دوطرفهٔ همین سناریو معلق است.
- مسئولیت Backend: کنترل واقعی مالک Personal و دسترسی بیگانه
- مسئولیت AI: اثبات هم‌زمان owner account/domain و عدم افشای متن در رد

شاهد اجرایی:

- `MakanApp.IntegrationTests.MessagingEndpointsTests.EducationalSourcesPersonalReplayIsPrivateAndPublishedClassReplayRechecksEnrollment` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed
- `MakanApp.IntegrationTests.MessagingEndpointsTests.KnowledgeForeignSourceIsConcealedBeforeHttpPinAndQuota` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed

## T05 — Relationship Revocation

- شناسهٔ fixture: `SLS-T05` (5 حالت).
- انتظار: درخواست بعدی پس از لغو رابطه، انتساب یا enrollment با همان history و نسخه رد شود
- نتیجه: شاهد محلی برای زیرمجموعهٔ فعلی موجود است؛ اجرای دوطرفهٔ همین سناریو معلق است.
- مسئولیت Backend: بازخوانی ACL؛ وجود فایل قدیمی یا history به‌تنهایی مجوز نیست. در Backend جاری دسترسی Parent به ClassShared حتی پیش از لغو بسته است.
- مسئولیت AI: capsule و revision جدید، توقف مصرف مجوز پیشین در درخواست بعد

شاهد اجرایی:

- `MakanApp.IntegrationTests.MessagingEndpointsTests.KnowledgeEnrollmentRevocationBlocksSamePinnedVersionWithoutDeletingRemoteBytes` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed
- `MakanApp.IntegrationTests.MessagingEndpointsTests.KnowledgeCrossOrganizationAndEndedTeacherAssignmentNeverExpandScope` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed
- `MakanApp.IntegrationTests.MessagingEndpointsTests.AdaptiveRoleStreamsUseCurrentScopeAndRevocationCutsFutureHistory` — 4 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 4 Passed

## T06 — Expiry and Authorization Revision

- شناسهٔ fixture: `SLS-T06` (9 حالت).
- انتظار: expiry برابر now، claims قدیمی، revision متفاوت یا offset غیرصفر → رد قبل از خواندن/مصرف
- نتیجه: مسدود برای اجرای دوطرفه؛ قرارداد زمان و revision جدید هنوز صادر نمی‌شود.
- مسئولیت Backend: پروتکل زمانی/epoch جدید صادر نشده؛ fixture مرزی تحویل شده
- مسئولیت AI: ساعت inject‌شدنی، اندازه‌گیری تماس snapshot/provider و آزمون equality

آزمون متناظر با **قرارداد مشترک** هنوز وجود ندارد. بردارهای این ردیف فقط ورودی و انتظار اجرای بعدی هستند.

## T07 — Snapshot Consistency

- شناسهٔ fixture: `SLS-T07` (4 حالت).
- انتظار: تغییر child/class، ACL یا publication بین readها یا قبل از تحویل، کل نتیجه را بی‌اعتبار کند
- نتیجه: بازاعتبارسنجی فعلی آزموده شد؛ snapshot سازگار میان سرویس‌ها هنوز پذیرفته نشده است.
- مسئولیت Backend: revocation در حال retrieval و قبل از تحویل در مسیر موجود
- مسئولیت AI: کنترل race پیش از search و handoff؛ هیچ chunk کهنه به provider نرسد

شاهد اجرایی:

- `MakanApp.IntegrationTests.MessagingEndpointsTests.KnowledgeRevocationDuringRetrievalConcealsReturnedPrivateEvidence` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed
- `MakanApp.IntegrationTests.MessagingEndpointsTests.PersonalKnowledgeContextChangeDuringRetrievalReleasesWithoutPublishingEvidenceOrGenerating` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed

## T08 — Publication Revocation

- شناسهٔ fixture: `SLS-T08` (1 حالت).
- انتظار: در مدل دارای دو انتشار فقط انتشار باقی‌مانده مجاز باشد؛ در Backend فعلی نگاشت مبهم رد شود
- نتیجه: مسدود برای اجرای دوطرفه؛ دو انتشار مستقل و لغو جدا در مدل Backend معادل ندارند.
- مسئولیت Backend: لغو مستقل دو publication در مدل Backend وجود ندارد
- مسئولیت AI: fixture دو انتشار یک asset روی نسخه‌های متفاوت؛ منع ارتقای خودکار به آخرین نسخه

آزمون متناظر با **قرارداد مشترک** هنوز وجود ندارد. بردارهای این ردیف فقط ورودی و انتظار اجرای بعدی هستند.

## T09 — Invalid Schema, Versions and Citations

- شناسهٔ fixture: `SLS-T09` (6 حالت).
- انتظار: schema ناقص، ancestor مفقود، duplicate، hash یا citation اشتباه نباید evidence شوند
- نتیجه: ۶ تغییر مخرب در دادهٔ مصنوعی به‌وسیلهٔ کنترل آفلاین سازگاری fixture رد شدند. اجرای مدل‌های Python در این مرحله انجام نشده است.
- مسئولیت Backend: اعتبارسنج واقعی پاسخ Knowledge و زوج نسخه/ارجاع
- مسئولیت AI: بررسی chain، حساب و scope، هش و یکتایی تمام مدل‌های داخلی قبل از evidence

شاهد اجرایی:

- `MakanApp.UnitTests.Knowledge.AiKnowledgeClientTests.RetrievalRejectsForgedSourceVersionCitationAndEnvelope` — 6 Passed در اجرای کامل STEP 5

## T10 — Pagination Completeness

- شناسهٔ fixture: `SLS-T10` (5 حالت).
- انتظار: صفحهٔ مفقود/تکراری، سقف حجم یا more=true → incomplete؛ complete empty نتیجه‌ای مجزا است
- نتیجه: فقط pagination جاری آزموده شد؛ Snapshot چندصفحه‌ای مشترک هنوز وجود ندارد.
- مسئولیت Backend: صفحه‌بندی server-side جاری؛ تضمین atomic catalog جدید ندارد
- مسئولیت AI: بررسی envelope کامل برای همان revision و اعمال سقف مصوب

شاهد اجرایی:

- `MakanApp.IntegrationTests.MessagingEndpointsTests.EducationalSourcesCatalogSearchAndPaginationAreServerSideStableAndDoNotGrantClassBWrite` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed

## T11 — Missing Text and Visual Content

- شناسهٔ fixture: `SLS-T11` (3 حالت).
- انتظار: بدون متن/قطعهٔ مجاز provider فراخوانی نشود؛ با متن محدود معتبر، محدودیت تصویر همراه evidence بماند
- نتیجه: شاهد محلی برای زیرمجموعهٔ فعلی موجود است؛ اجرای دوطرفهٔ همین سناریو معلق است.
- مسئولیت Backend: نبود شواهد و منع citation ساختگی؛ OCR/visual در سمت Backend اثبات نشده
- مسئولیت AI: visual/partial/native در fixture، تفکیک absence/insufficient و عدم ادعای OCR واقعی

شاهد اجرایی:

- `MakanApp.IntegrationTests.MessagingEndpointsTests.AdaptiveInsufficientEvidenceNeverInventsCitationOrHiddenSourcesOnlyFallback` — 3 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 3 Passed

## T12 — Error Handling in Chat and Stream

- شناسهٔ fixture: `SLS-T12` (7 حالت).
- انتظار: deny/missing/invalid/outage جدا؛ پیش از پاسخ خطا پالایش و پس از شروع stream شکست terminal
- نتیجه: شاهد محلی برای زیرمجموعهٔ فعلی موجود است؛ اجرای دوطرفهٔ همین سناریو معلق است.
- مسئولیت Backend: خطا/timeout/cancel/status در مسیر فعلی و منع stream ساختگی
- مسئولیت AI: اثبات رفتار یکسان مجوز Chat/Stream، no provider در رد و 503 JSON در exception قبل از SSE

شاهد اجرایی:

- `MakanApp.UnitTests.Ai.AiServiceClientTests.PartialProviderErrorIsTerminalFailureAndSanitized` — 1 Passed در اجرای کامل STEP 5
- `MakanApp.UnitTests.Knowledge.AiKnowledgeClientTests.CallerCancellationAndTimeoutRemainDistinct` — 1 Passed در اجرای کامل STEP 5
- `MakanApp.IntegrationTests.MessagingEndpointsTests.AdaptiveGroundedStreamingRequiresNonStreamAndDoesNotGenerateOrFakeDeltas` — 1 Passed در اجرای کامل STEP 5؛ اجرای متمرکز STEP 5 1 Passed

### گیت مشترک

صحت ساختاری ۱۴ DTO مثبت، رد ۱۴ نمونهٔ فاقد کلید الزامی، تطبیق هش فایل‌های UTF-8 با هر دو نسخه و رد شش ناسازگاری در fixture زنجیره/ارجاع بررسی شد. هر دو تیم باید پس از توافق G01/G04/G05 روی همان داده، زمان کنترل‌شده و شناسهٔ نسخه، نتایج واقعی گیت مشترک را ثبت کنند. در مرجع مالک AI برای نمونهٔ Parent روی ClassShared نتیجهٔ مثبت آفلاین وجود دارد؛ سیاست Backend فعلی همین دسترسی را باز نمی‌کند. تست زنده، OCR واقعی و acceptance مشترک انجام نشده است.
