# گزارش آموزشی توسعه‌دهنده — Context AI، نمره آزمون و تثبیت پیام‌رسان

## ۱. خلاصه مرحله

پیش از این مرحله Generic Chat سازمانی actor/scope داشت اما پنج مجموعهٔ آموزشی خالی می‌فرستاد. اکنون Context آموزشی مجاز و محدود از SQL فعلی ساخته می‌شود؛ Personal خالی می‌ماند. سقف نسخهٔ جدید آزمون ۱ تا ۱۰۰ و وزن سؤال متناسب با همان نسخه اعتبارسنجی می‌شود. نقص اثبات‌شدهٔ جست‌وجوی @ و نام فارسی مستقل از DisplayName اصلاح و جریان‌های چندمرحله‌ای پیام‌رسان به HTTP/SQL/SignalR واقعی متصل شدند.

این نتیجه با آمادگی انتشار متفاوت است: مالک نبود backup فایل‌های خصوصی Test/Production را تأیید کرده؛ Publish هر دو BLOCKED_CONFIGURATION است و ZIP آماده ادعا نشده است. هیچ UI، IIS یا SQL مقصد تغییر نکرده است.

## ۲. معماری و dependency flow

Domain قواعد نمره و metadata امنیتی History را نگه می‌دارد. Application صاحب use case، hydration، normalization و portهای مجاز است. Infrastructure query محدود، SQL، تاریخچه، EF و migration را پیاده می‌کند. Api فقط HTTP/OpenAPI را نگه می‌دارد؛ شرط پراکندهٔ نقش/EF به Controller اضافه نشده است.

`Api → Application → Domain`؛ `Infrastructure → Application/Domain` و ثبت پیاده‌سازی‌ها از Composition Root موجود انجام می‌شود. .NET 9، EF Core 9، SQL Server، Controller-based API و Onion داخل Modular Monolith تغییر نکردند. MediatR، Generic Repository یا سرویس موازی ساخته نشد.

## ۳. فایل‌های مهم ایجادشده

| مسیر | مسئولیت و دلیل | نکته آموزشی |
|---|---|---|
| `MakanApp.Application/Ai/AiGenericChatContextAbstractions.cs` | قرارداد builder و دادهٔ port محدود | Application قرارداد را تعریف می‌کند و EF را نمی‌شناسد |
| `MakanApp.Application/Ai/AiGenericChatContextBuilder.cs` | hydration مشترک نقش/کلاس و reauthorization snapshot/history | انتخاب context مجوز نیست؛ دادهٔ مجاز باید server-side resolve شود |
| `MakanApp.Infrastructure/Ai/EfAiScopeStore.ChatContext.cs` | projection فعال/مجاز و ترتیب قبل Take | ابتدا فیلتر و مرتب‌سازی قطعی، سپس paging |
| `MakanApp.Infrastructure/Ai/EfAiScopeStore.ChatAuthorization.cs` | قفل خواندن هدفمند فقط در transaction کوتاه History | جلوگیری از race بدون HTTP داخل transaction و بدون isolation عمومی connection |
| `MakanApp.Application/Messaging/MessagingPeopleSearch.cs` | normalization مرکزی ورودی @/ی/ک/فاصله | normalize ورودی مجوز و phone discovery ایجاد نمی‌کند |
| `MakanApp.Infrastructure/Persistence/Migrations/20261201164953_AddAiConversationEducationalClassBindings.cs` | ستون مرجع کلاس‌های استفاده‌شده در History | تغییر افزایشی برای security metadata؛ نه بازنویسی متن/نمره |
| `tools/ai/MakanApp.AiIntegrationProbe/LiveAiScenario.GenericContext.cs` | سناریوی پنج نقش/دو حالت با AI واقعی و فکت مصنوعی | 200 به‌تنهایی کافی نیست؛ semantic match و done لازم است |

Designer همان Migration و snapshot EF مدل تولیدشده‌اند؛ محل مطالعهٔ تصمیم، configuration و migration کوچک است. فایل‌های جدید تست در بخش ۱۰ معرفی شده‌اند؛ artifactهای خصوصی، source قابل اشتراک نیستند.

## ۴. فایل‌های مهم تغییرکرده

- `MakanApp.Application/Ai/AiChatService.Preparation.cs` و `AiChatService.cs`: Empty سازمانی با builder جایگزین و reauthorization پیش/پس Provider، هر event و History تکمیل شد. fingerprint intent دادهٔ پویای snapshot را hash نمی‌کند؛ retry همان OperationId باعث مصرف دوباره نمی‌شود.
- `AiRoleContextBuilders.cs` و `AiContextProjection.cs`: reuse گزارش‌ها، فیلتر کلاس، Released grade، عنوان/تاریخ و تفاوت status تعریف با submission/attempt؛ Parent grade window مستقل از صفحه تکلیف است.
- `AssistantContextResolver.cs`: Parent فقط با Guardian جاری و Enrollment فرزند کلاس انتخاب می‌کند؛ CanStudyClass مدرسه برای Parent گسترش نیافت.
- `MakanApp.Domain/Intelligence/AiConversation.cs`، `EfAiConversationStore.cs` و configuration: مرجع تجمعی حداکثر ۶۰ کلاس، ownership و locking موجود؛ API متن History ثابت ماند.
- `MakanApp.Infrastructure/Reports/Detailed/EfDetailedReportReadService.StudentParent.cs`: ActiveClassesOnly داخلی و upcoming/recent قبل paging؛ گزارش تاریخی عمومی پیش‌فرض قبلی را حفظ می‌کند.
- `DetailedReportContracts.cs` و `EfDetailedReportReadService.Teacher.cs`: releasedAtUtc nullable افزایشی از release واقعی؛ بدون جدول تازه.
- `ExamVersion.cs`، `QuestionVersion.cs`، `ExamQuestionGrade.cs`، `ExamGradeRevision.cs` و `ExamService.cs`: سقف جدید، وزن وابسته به نسخه، precision و حفظ grading scale تاریخی.
- `MessagingDirectoryService.cs` و `EfMessagingDirectoryStore.cs`: ورودی canonical و query SQL نام کامل مستقل از DisplayName؛ Privacy/Block/account checks حفظ‌اند.
- دو transformer OpenAPI و ابزار مستندسازی: حدود score و قرارداد normalization/hydration با سورس هماهنگ شده‌اند؛ endpoint تازه لازم نبود.

## ۵. جریان اجرا با نام واقعی کلاس‌ها

```text
HTTP POST /api/v1/ai/chat یا /stream
→ AiController / AiController.Streaming
→ AiChatService.Prepare
→ AssistantContextResolver + IAiScopeStore
→ AiGenericChatContextBuilder
→ StudentContextBuilder / ParentChildContextBuilder / TeacherClassContextBuilder / Manager builders
→ IDetailedReportReadService + EfAiScopeStore
→ SQL Server، projection محدود و مجاز
→ AiChatRequest با AiAuthorizedContext
→ AiServiceClient و Provider موجود
→ reauthorization
→ EfAiConversationStore و قواعد AiConversation
→ HTTP JSON یا SSE start/delta/done/error
```

خط درخواست Directory: `PeopleController → MessagingDirectoryService → MessagingPeopleSearch → EfMessagingDirectoryStore → MessengerRelationshipQuery → SQL Server → public DTO`.
خط نمره: `ExamsController → ExamService → ExamVersion/QuestionVersion → Store موجود → SQL → DTO/ProblemDetails`؛ نمرهٔ تصحیح از QuestionVersion و ExamVersion همان Attempt تثبیت‌شده می‌آید.

## ۶. دیتابیس و هم‌زمانی

فقط `intelligence.AiConversations.EducationalClassIds` اضافه شد: nvarchar(4000)، NOT NULL، SQL default برابر JSON `[]` و `CK_AiConversations_EducationalClasses` با ISJSON. PK/FK/Index قبلی عوض نشد؛ JSON یک فهرست security reference محدود است و FK جدا برای هر عنصر ندارد. Domain Guid.Empty و بیش از ۶۰ کلاس را رد می‌کند؛ EF converter/comparer تغییر این value را تشخیص می‌دهد.

ردیف قدیمی Generic Chat دادهٔ آموزشی Backend نداشت؛ [] برای آن fact جعلی یا class backfill نمی‌سازد. SourcePins مستقل مانده است. هیچ پاسخ یا score تاریخی تغییر نکرد. Down در صورت class binding غیرخالی عمداً خطا می‌دهد.

History با قفل مالک و sp_getapplock موجود و transaction ReadCommitted ثبت می‌شود. HOLDLOCK فقط روی رکوردهای مجوز مرتبط تا commit همان transaction نگه داشته می‌شود؛ Provider call بیرون آن است. rowversion جدید لازم نبود؛ rowversion تعریف/سؤال آزمون و optimistic concurrency قبلی باقی است. pooled Serializable یا global SaveChanges hook اضافه نشده است.

EF Pending Model Changes=NO. EF fresh/upgrade و SQL کامل idempotent روی LocalDBهای موقت اجرا و replay شد؛ ۷۹ Migration با حفظ User قبلی. MakanApp، MakanApp_Test و SQL مقصد تغییر نکردند. برگشت به binary قدیمی بعد از History جدید امن نیست؛ آن نسخه metadata کلاس را بررسی نمی‌کند. راه بازیابی forward fix یا backup/restore سازگار با تصمیم مستقل مالک است.

## ۷. Endpointهای مهم

هیچ endpoint تازه‌ای معرفی نشده است. شرح کامل DTOها/enumها و کاتالوگ از OpenAPI نهایی تولید شده؛ جدول زیر فقط تغییر رفتاری مهم را توضیح می‌دهد.

| Method/Route | Request و Response | validation و auth | خطای مهم |
|---|---|---|---|
| POST `/api/v1/ai/chat` | SendAiChatCommand → AiChatResult | نشست و Assistant context معتبر؛ snapshot محدود سرور | 403 AI_CONTEXT_NOT_ALLOWED؛ 409 AI_OPERATION_ALREADY_COMPLETED |
| POST `/api/v1/ai/chat/stream` | همان intent → SSE | scope قبل Provider و هر event بازبینی می‌شود | event:error/بدون done موفق نیست |
| GET `/api/v1/ai/conversations/{conversationId}/history` | History موجود | owner/context/source/class permission جاری | منع scope یا منبع پنهان؛ Admin bypass ندارد |
| GET/PUT `/api/v1/ai/assistant-context` | انتخاب صریح role/membership/child/class و version | role selector و ID مجوز نیست | context conflict یا نامجاز |
| GET `/api/v1/people/search` | q/page/pageSize → PeopleSearchPageResult | profile/session، حد طول/صفحه و Block | PEOPLE_SEARCH_INVALID |
| POST `/api/v1/people/resolve` | دقیقاً username یا شماره کامل → PeopleResolveResult | phone discovery و visibility مستقل | PEOPLE_RESOLVE_INVALID؛ عدم کشف عمومی |
| POST/PATCH Exam/Question و POST Publish | DTOهای موجود با score و RowVersion | اختیار آموزشی جاری و Domain validation | 400 code تخصصی، 412 CONCURRENCY_CONFLICT، 409 EXAM_VERSION_LOCKED |
| GET `/api/v1/reports/teacher/classes/{classId}/assignments` و `/exams` | گزارش قبلی + releasedAtUtc اختیاری | TeacherAssignment/کلاس فعلی | ACL قبلی حفظ است |

score نمره آزمون دو رقم اعشار و [۱،۱۰۰] برای MaxScore جدید؛ question score [۰٫۰۱،MaxScore] و awarded score [۰،question maximum] است. هیچ round/clamp پنهان یا سقف عمومی ۲۰ وجود ندارد.

## ۸. مفاهیم فنی واقعاً استفاده‌شده

Bounded projection، AsNoTracking، ترتیب deterministic قبل Take، port در Application و adapter در Infrastructure؛ immutable DTO و init field افزایشی؛ EF value converter/comparer برای JSON محدود؛ transaction کوتاه و قفل هدفمند؛ optimistic concurrency نسخه آزمون؛ idempotency بر اساس client intent؛ streaming با completion صریح؛ fixture SQL واقعی و provider کنترل‌شده؛ پذیرش HTTPS واقعی با semantic check.

## ۹. تصمیم‌های طراحی و trade-off

- دادهٔ آموزشی در Backend hydrate شد؛ prompt مدل، query مستقیم AI یا کپی roster کامل راه حل نبود. reuse گزارش موجود هزینه query محدودی دارد و قرارداد محاسبه/مجوز موازی ایجاد نمی‌کند.
- امنیت History فقط با بررسی context فعلی کافی نبود: Teacher می‌توانست کلاس A را از دست بدهد و هنوز B داشته باشد. class binding تجمعی این مورد را می‌بندد؛ در مقابل با ۶۰ کلاس یا از دست رفتن یک کلاس ممکن است conversation جدید لازم باشد. History حذف خودکار نمی‌شود.
- یک ستون JSON محدود به‌جای subsystem تازه برای History انتخاب شد. SQL constraint اعتبار JSON را می‌سنجد؛ shape/count و Guidها در Domain کنترل می‌شوند. کد قدیمی metadata را نمی‌خواند، بنابراین rollback محدودیت واقعی دارد.
- نمرهٔ نسخه جدید محدود شد ولی مدل SQL و grading تاریخی clamp نشد. Copy نسخه قدیمی خارج بازه بدون تصمیم تازه مقیاس را تبدیل نمی‌کند؛ API فعلی override سقف هنگام CreateNext ندارد و این محدودیت مستند است.
- normalizer فقط تشخیص واژه را اصلاح می‌کند؛ Username و شماره مرجع هویت باقی‌اند، Person merge و شماره‌یابی جزئی ساخته نشده است.
- نبود config معتبر مانع انتشار است؛ package ساختگی و Secret حدسی جایگزین نشده است.

## ۱۰. تست‌ها

Unitهای تازه در `Assessment/ExamScoringPolicyTests.cs`، `Ai/AiGenericChatContextBuilderTests.cs`، `Ai/AiEducationalHistoryTests.cs` و `Messaging/MessagingPeopleSearchTests.cs` قواعد pure، bounds، exact decimal و intent/history را بررسی می‌کنند.

Integrationهای تازه: `AiGenericContextEndpointsTests.cs`، `AiContextBoundsTests.cs`، `AiEducationalHistoryMigrationTests.cs`، `ExamScoringPolicyEndpointsTests.cs`، `ExamScoringOpenApiTests.cs`، `MessagingDiscoveryNormalizationTests.cs` و `MessagingComprehensiveFlowTests.cs`. شامل 403/zero-provider، دو کلاس، Released-only، metadata زمانی، latest published version، class filter، SQL TOP/no tracking، revoke حین stream، stale rowversion، JSON خراب، query قبلی SQL و flowهای واقعی Messenger هستند.

تست قدیمیِ Teacher/Manager foreign-class به‌اشتباه child selector می‌فرستاد؛ به Parent-only اصلاح شد تا رد کلاس را به علت درست ثابت کند. Parent نامجاز و حساب Suspended/Incomplete قبل paging نیز صریح اضافه شدند؛ assertion یا security check برای PASS حذف نشده است.

| فایل تست مهم | مسئولیت/دلیل ایجاد | نکته آموزشی |
|---|---|---|
| `tests/MakanApp.UnitTests/Assessment/ExamScoringPolicyTests.cs` | مرز/اعشار/جمع/وزن و grading تاریخی | Domain را بدون HTTP/SQL بیازمایید |
| `tests/MakanApp.UnitTests/Ai/AiGenericChatContextBuilderTests.cs` | نقش، انتخاب کلاس/فرزند، حدود و History | Port fake برای قانون pure مناسب است؛ اثبات SQL نیست |
| `tests/MakanApp.UnitTests/Ai/AiEducationalHistoryTests.cs` | تجمع، یکتایی و حد مرجع کلاس | metadata قدیمی را با binding تازه جایگزین نکنید |
| `tests/MakanApp.UnitTests/Messaging/MessagingPeopleSearchTests.cs` | ورودی Unicode/@ بدون تغییر هویت ذخیره‌شده | normalization و authorization دو مسئولیت جدا هستند |
| `tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs` | نقش/کلاس/فرزند، snapshot، Stream و revoke | provider کنترل‌شده + SQL واقعی برای ACL/serialization لازم است |
| `tests/MakanApp.IntegrationTests/AiContextBoundsTests.cs` | ترتیب قبل paging، TOP/no tracking و نسخه منتشرشده | شمار Query و شکل SQL را مستقل از تعداد fixture بررسی کنید |
| `tests/MakanApp.IntegrationTests/AiEducationalHistoryMigrationTests.cs` | upgrade و حفظ زوج‌های قدیمی History | migration با دادهٔ پیشین، فقط ساخت schema خالی نیست |
| `tests/MakanApp.IntegrationTests/ExamScoringPolicyEndpointsTests.cs` | HTTP/JSON، atomic update و version lock | رد ورودی نباید rowversion یا داده را تغییر دهد |
| `tests/MakanApp.IntegrationTests/ExamScoringOpenApiTests.cs` | minimum/maximum/multipleOf و حفظ Assignment scale | contract تولیدشده را کنار رفتار واقعی validate کنید |
| `tests/MakanApp.IntegrationTests/MessagingDiscoveryNormalizationTests.cs` | بازتولید query قدیمی، Directory، Person/User و paging امن | 0 نتیجه همیشه bug نیست؛ account/privacy state را جدا assert کنید |
| `tests/MakanApp.IntegrationTests/MessagingComprehensiveFlowTests.cs` | شش جریان چندمرحله‌ای و retry/reconnect مستقل | endpoint منفرد جای user flow و هم‌زمانی را نمی‌گیرد |

Architecture همان ۱۶ تست Onion را حفظ کرد؛ تست شمارشی تازه ساخته نشد. جزئیات AI18، D18، M60، شش flow و تکرارهای مستقل در [گزارش AI](../ai-handoff/AI_CONTEXT_ACCEPTANCE_REPORT_FA.md) و [Messenger](../messaging/MESSAGING_COMPREHENSIVE_ACCEPTANCE_FA.md) است. پذیرش تکمیلی خصوصی HTTP/SQL جدا از شمار xUnit گزارش شده است.

## ۱۱. Validation واقعی

Clean، Restore و Build Release موفق شدند. Build نهایی: ۰ Warning، ۰ Error. دو دور نهایی Full Regression هرکدام Unit=1550، Integration=2329، Architecture=16، Total=3895، Failed=0، Skipped=0؛ fingerprint سورس/تست در دو دور یکسان و درون هر اجرا ثابت بود. اجرای کامل نخست پیش از دو سناریوی تکمیلی نیز ۱۵۵۰/۲۳۲۷/۱۶ PASS بود؛ به‌جای تست نهایی جا زده نشده است. نسبت به baseline اولیه ۳۷۸۹، 106 case افزوده شد؛ تست قبلی حذف نشد.

Focused tests، ۱۸ stage تکمیلی Messenger، fresh/upgrade/replay SQL و ۱۱ تماس واقعی AI با semantic match PASS شدند. Pending EF model changes=NO. ۱۴ تست ابزار مستندسازی PASS شد؛ تطابق OpenAPI/DTO/Enum و مدل/مهاجرت، صفر لینک شکسته، صفر اختلاف Enum و provenance هر چهار PDF/HTML نیز PASS است. نتایج دقیق در manifest نهایی ثبت می‌شوند. فقط دیتابیس موقت خودکار مجاز بود؛ SMS واقعی ارسال نشد.

## ۱۲. Git

مبنای شروع `1280fcbaf31946815951def7f73f3bfc43b680c7` و Worktree پاک بود؛ تغییر dirty قبلی برای overwrite وجود نداشت. شاخه `feature/product-v6-backend-alignment`، remote `origin`، upstream `origin/feature/product-v6-backend-alignment` است. Commitهای منطقی کدِ همین مرحله:

| Commit | Message | دامنه |
|---|---|---|
| `12eb61f26d31f02d766c7b3fe69fd63eaeada298` | `feat(ai): hydrate authorized educational context for chat` | Context، History ACL، SQL projection، Migration و تست/Probe مرتبط |
| `068c0db5a609eb738d2e261c58804f9c1f3105ea` | `fix(exams): enforce exam score boundaries and grading validation` | قواعد نمره نسخه جدید، grading تاریخی، OpenAPI و تست |
| `097136f8ee69281909b6bf4f7728ae657f98548d` | `fix(messaging): repair people discovery and strengthen messenger regression` | normalization، SQL Directory و پذیرش چندمرحله‌ای |

مستندات و snapshot پس از کد در commit جدا ثبت می‌شوند؛ hash commit نهایی مستندات و نتیجهٔ واقعی push/fetch/remote HEAD در `RELEASE_MANIFEST.json` و گزارش نهایی آمده است تا hash خودارجاعی داخل همین commit جعل نشود. Push فقط روی upstream فعلی مجاز است؛ main merge، force push و بازنویسی تاریخچه انجام نمی‌شود.

هیچ private config/Secret، artifact، bin/obj یا Frontend وارد Commit نمی‌شود. تطبیق SHA-256 یازده فایل محافظت‌شدهٔ baseline شامل config tracked، AGENTS و MeliPayamak/AiServiceOptions/AiServiceClient تغییرندادن آن‌ها را تأیید کرده است.

## ۱۳. محدودیت‌های فعلی

Publish هر دو محیط BLOCKED_CONFIGURATION و Ready for manual deploy=NO است. فایل خصوصی معتبر دو محیط در Clone نیست و مالک backup ندارد. Production AI/Knowledge با حدس روشن/خاموش نشده‌اند. استقرار، IIS، SQL مقصد و پذیرش مرورگر اجرا نشده‌اند. smoke زنده فقط class/math مصنوعی را ثابت می‌کند؛ سؤالات طبیعی تمام نمره/حضور/RAG live اجرا نشده‌اند. علت Runtime بیرونی عدم کشف اشخاص و incident قدیمی Assignment deadline بدون Evidence واقعی UNKNOWN می‌ماند. Calls/LiveKit و Push روی دستگاه در این مرحله پذیرفته نشده‌اند.

## ۱۴. نکات آموزشی

۱. Actor/Role داشتن کافی نیست؛ payload باید از دادهٔ واقعاً مجاز ساخته و پیش از تحویل دوباره authorize شود.
۲. ابتدا SQL scope/filter/order، سپس Take؛ محدودکردن آرایهٔ RAM پس از خواندن کل جدول اثبات performance نیست.
۳. snapshot تازه جزو intent قابل Retry نیست؛ OperationId موفق نباید با تغییر دادهٔ سرور دوباره Provider را فراخوانی کند.
۴. History هم داده است؛ لغو رابطهٔ فعلی فقط Send تازه را نمی‌بندد و replay قبلی نیز مجوز می‌خواهد.
۵. validation محصول برای نسخه جدید را از invariant تاریخی grading جدا کنید؛ clamp دادهٔ قدیمی معنای نمره را عوض می‌کند.
۶. تست منفی باید به علت درست Fail کند؛ child selector اضافی می‌تواند تست foreign-class را به false positive تبدیل کند.
۷. Build سبز، HTTP200، fixture موفق و اتصال AI واقعی چهار شاهد متفاوت‌اند؛ هیچ‌کدام جای دیگری را نمی‌گیرد.

## ۱۵. مسیر پیشنهادی مطالعه

۱. `MakanApp.Api/Controllers/AiController.cs` و `AiController.Streaming.cs`
۲. `MakanApp.Application/Ai/AiChatService.Preparation.cs` و `AiChatService.cs`
۳. `AssistantContextResolver.cs` و `AiGenericChatContextBuilder.cs`
۴. `AiRoleContextBuilders.cs`، `AiContextProjection.cs` و port جدید
۵. `MakanApp.Infrastructure/Ai/EfAiScopeStore.ChatContext.cs` و `.ChatAuthorization.cs`
۶. `MakanApp.Domain/Intelligence/AiConversation.cs` و `EfAiConversationStore.cs`
۷. configuration و Migration class binding
۸. `AiGenericContextEndpointsTests.cs` و `AiContextBoundsTests.cs`
۹. `ExamVersion.cs → QuestionVersion.cs → ExamService.cs → ExamScoringPolicyEndpointsTests.cs`
۱۰. `PeopleController.cs → MessagingDirectoryService.cs → MessagingPeopleSearch.cs → EfMessagingDirectoryStore.cs → MessagingDiscoveryNormalizationTests.cs`
۱۱. `MessagingComprehensiveFlowTests.cs` و دو ماتریس پذیرش برای مرور flow/raceها

## ۱۶. مرحله بعد

مالک تنظیم خصوصی معتبر هر محیط را بازسازی و امن فراهم کند؛ سپس از Commit نهایی تست‌شده دو package مستقل با config/storage صحیح ساخته و verify شوند. بعد از نصب دستی مالک، پذیرش Test با fixture مجاز و مرورگر انجام شود؛ به Production یا Provider بدون تصمیم مستقل دست زده نشود. رفع config را با افزودن roadmap، backend endpoint تازه یا دستکاری AI model مخلوط نکنید.
