# پذیرش Context آموزشی AI و ردیابی سند مرجع

مرجع، PDF بیست‌صفحه‌ای `MakanApp_AI_Backend_Context_Access_Handoff_FA.pdf` است؛ SHA-256: `18cc2d66db02076d1909df8e001023844bcdaabfc12969d2b0c0ca6e454a7e40`. تمام صفحات خوانده شد. سند هدف محصول است و اثبات runtime از سورس/تست/شاهد مستقل به‌دست می‌آید.

مبنای شروع `1280fcbaf31946815951def7f73f3bfc43b680c7` روی `feature/product-v6-backend-alignment` بود. این گزارش فقط اجرای ثبت‌شده را بیان می‌کند: Unit=1550، Integration=2329، Architecture=16، مجموع=3895؛ دو دور نهایی بدون Failed/Skipped و با fingerprint یکسان کد و تست‌ها. اجرای توسعهٔ اولیه نیز جدا در شواهد خصوصی باقی است؛ جای دو دور نهایی را نمی‌گیرد.

## ماتریس AI01–AI18

Provider در این جدول fixture کنترل‌شدهٔ موجود است؛ HTTP واقعی TestServer و SQL Server ایزوله استفاده می‌شود. PASS این جدول، ادعای پاسخ زندهٔ همهٔ پرسش‌های فارسی نیست.

| شناسه | انتظار | تست واقعی | نتیجه |
|---|---|---|---|
| AI01 | Student دارای دو کلاس فعال | [`GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI02 | آزمون منتشرشده بعدی و تاریخ واقعی | [`GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs)؛ [`GenericHydrationUpcomingSelectionIsBoundedWhileLatestReleasedGradeHasItsOwnWindow`](../../tests/MakanApp.IntegrationTests/AiContextBoundsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI03 | آخرین نمره Released و مقیاس واقعی | [`GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI04 | تکلیف گذشته بر اساس due/status واقعی | [`GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI05 | کلاس انتخابی دانش‌آموز | [`GenericHydrationSelectedClassFiltersEveryCollectionAndStreamMatchesChat`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI06 | داده فرزند انتخاب‌شده | [`GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs)؛ [`GenericHydrationSelectedClassFiltersEveryCollectionAndStreamMatchesChat`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI07 | فرزند نامجاز؛ 403 و صفر Provider | [`GenericHydrationParentForeignChildAndRevokedSelectionNeverInvokeAi`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI08 | کلاس Assigned مدرس | [`GenericHydrationStaffOrganizationHasOnlyAuthorizedClassMetadataAndAggregates`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI09 | کلاس نامجاز مدرس؛ صفر Provider | [`GenericHydrationForeignClassSelectionNeverInvokesAi`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI10 | سازمان جاری مدیر | [`GenericHydrationStaffOrganizationHasOnlyAuthorizedClassMetadataAndAggregates`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI11 | کلاس سازمان دیگر مدیر؛ صفر Provider | [`GenericHydrationForeignClassSelectionNeverInvokesAi`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI12 | Personal بدون داده سازمانی | [`Chat_PersonalUsesOfficialContractAndRevokedOrganizationCannotCallAi`](../../tests/MakanApp.IntegrationTests/AiChatEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI13 | History همراه Context تازه | [`GenericHydrationNextTurnUsesFreshDeadlineAndPreservesAuthorizedHistory`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI14 | برابری Chat/Stream و eventها | [`GenericHydrationSelectedClassFiltersEveryCollectionAndStreamMatchesChat`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI15 | لغو مجوز در Stream بدون completion | [`GenericHydrationRevocationDuringStreamStopsLaterDeltasAndDoesNotCompleteHistory`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs)؛ [`GenericHydrationTeacherHistoryCannotReplayClassFactsAfterAssignmentRevocation`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI16 | گفتگو بدون فایل | [`GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |
| AI17 | SourcesOnly بدون evidence و بدون fallback | [`AdaptiveInsufficientEvidenceNeverInventsCitationOrHiddenSourcesOnlyFallback`](../../tests/MakanApp.IntegrationTests/AdaptiveAiSourcesTests.cs) | PASS — HTTP/SQL ایزوله |
| AI18 | بازبینی Privacy و Scope | [`GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs)؛ [`GenericHydrationForeignClassSelectionNeverInvokesAi`](../../tests/MakanApp.IntegrationTests/AiGenericContextEndpointsTests.cs) | PASS — HTTP/SQL ایزوله |

## پذیرش واقعی Backend محلی → AI واقعی

پنج نقش × دو حالت معمولی/Stream، به‌علاوه یک تماس مستقیم typed adapter: ۱۱/۱۱ PASS. مقصد HTTPS مصوب با TLS عادی، Service Auth غیرفعال مطابق Policy و timeout فعلی ۳۵ ثانیه بود. Retry، افزایش timeout یا تغییر Provider انجام نشد. پاسخ باید عنوان کلاس مصنوعی موجود در SQL را نشان می‌داد؛ Personal با Context سازمانی خالی پاسخ عمومی حاوی رقم مورد انتظار می‌داد؛ Stream بدون done موفق شمرده نشد.

محدودهٔ این smoke عمداً وجود عنوان کلاس مصنوعی در پاسخ و وجود رقم مورد انتظار در پرسش حساب ساده است؛ تطبیق لفظ‌به‌لفظ تمام پاسخ یا ارزیابی علمی مدل انجام نشده است. معنای تمام نمره‌ها/آزمون‌ها/حضور/RAG در AI واقعی از این اجرا نتیجه نمی‌شود؛ دقت snapshot آن‌ها در SQL/HTTP کنترل‌شده بررسی شده است. این اجرا از IIS/Production Backend/WireGuard یا مرورگر نبود. هیچ درخواست/پاسخ خصوصی، JWT یا Secret ذخیره/گزارش نشده است.

| نقش/مسیر | Stream | status | semantic | elapsed ms | modelAlias | requestId | correlationId |
|---|---|---:|---|---:|---|---|---|
| Student | False | 200 | PASS | 6324 | education-fast | `cf7d199a6fc040ea977746834eb222d7` | `context-live-fb1373aa49ea47c19992b4bf4ba11643` |
| Student | True | 200 | PASS | 1826.9 | education-fast | `0e8a9e955f9d4d00862f868844f44a32` | `context-live-48bbd1d320a84177bad57784cbec86cd` |
| Parent | False | 200 | PASS | 5731 | education-fast | `f695fbbfc3ce46e98ab4fb843c68b097` | `context-live-28991085acfc4abc9370217360b5872e` |
| Parent | True | 200 | PASS | 4585.3 | education-fast | `d5548acfc1734fb2ac21918b55a95e8e` | `context-live-935541e6133e4be6922478b7e76658d0` |
| Teacher | False | 200 | PASS | 2594.4 | education-fast | `822a4c02756e4ae4a57385839ddd692a` | `context-live-fc324ceae59749a0a4e3d25f028afe6c` |
| Teacher | True | 200 | PASS | 1282.4 | education-fast | `ba8a905af5fd409081cc153fe5e1a268` | `context-live-9e4764fa54f442369dd514a755138738` |
| Manager | False | 200 | PASS | 5433.4 | education-fast | `6a390706b3d84d3a951a3d9e6744d8f9` | `context-live-97212875f4e244249d95bf4cb97c1bf5` |
| Manager | True | 200 | PASS | 4952.5 | education-fast | `715bddcd6cd74d889c215596e7a0a983` | `context-live-988f978be1b340e187135f3777b8b2ed` |
| Personal | False | 200 | PASS | 1239.2 | education-fast | `f048e803f5ad4b59a2aa6c90ad5bc914` | `context-live-591a92c8388e487ea9fa44e71c24ae8c` |
| Personal | True | 200 | PASS | 4948.9 | education-fast | `4d2fa46657104de4ae548fd360a5db02` | `context-live-104175fcd96e4ae69b54a26375aba70a` |
| Direct adapter | False | 200 | PASS | 1288.4 | education-fast | `5de506a50bfe46938b01e879efcc9664` | `direct-context-5840ea7eb6174c07bc44d836a927583e` |

## ردیابی تمام بخش‌های سند

مسیرهای کوتاه AI زیر `MakanApp.Application/Ai` یا `MakanApp.Infrastructure/Ai` هستند؛ مسیرهای کامل در [Handoff](AI_CONTEXT_HYDRATION_HANDOFF_FA.md) و گزارش مطالعه آمده است. پذیرش خارج از workspace فقط در ستون نتیجه صریح مشخص شده است.

| بخش/صفحه | الزام | محل پیاده‌سازی | تست/نتیجه و مرز بیرونی |
|---|---|---|---|
| ۱–۲ / ص۲–۳ | شرح مشکل و شواهد baseline | AiChatService.Preparation.cs؛ baseline-chat-reproduction.json | تست قدیمی PASS و assertion خالی سازمانی در baseline تأیید شد؛ اکنون fact واقعی assert می‌شود. |
| ۳ / ص۴–۵ | Contract موجود؛ actor/scope/context/profile/history | AiChatAbstractions.cs؛ AiChatService.Preparation.cs | GenericHydrationSelectedClassFiltersEveryCollectionAndStreamMatchesChat؛ پذیرش مستقیم AI |
| ۴ / ص۵ | دادهٔ واقعی و حدها؛ نام/تاریخ/وضعیت/مقیاس | AiContextProjection.cs؛ AiGenericChatContextBuilder.cs | GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades؛ GenericHydrationUpcomingSelectionIsBoundedWhileLatestReleasedGradeHasItsOwnWindow |
| ۵٫۱ / ص۶ | Flow مشترک با reauthorization | AiChatService.Preparation.cs؛ AiChatService.cs | GenericHydrationRevocationDuringStreamStopsLaterDeltasAndDoesNotCompleteHistory |
| ۵٫۲ / ص۶–۷ | Personal، Student، Parent، Teacher، Manager و کلاس | AiGenericChatContextBuilder.cs؛ AssistantContextResolver.cs | AI01–AI12 و پذیرش واقعی پنج نقش |
| ۵٫۳ / ص۷ | Reuse Builder و Port موجود | AiRoleContextBuilders.cs؛ DetailedReportAbstractions.cs | تست‌های نقش قبلی و جدید در Full Regression حفظ‌اند. |
| ۶ / ص۸ | تغییر فایل‌های پیشنهادی فقط در صورت نیاز واقعی | AiChatService/Preparation؛ AiContextProjection؛ EfAiScopeStore | Controller و streaming transport نیاز به بازطراحی نداشتند؛ Prepare مشترک کافی بود. |
| ۷ / ص۹ | نمونه Payload؛ StudentId و metadata واقعی | EfAiScopeStore.ChatContext.cs؛ AiContextProjection.cs | GenericHydrationLearnerRolesProjectTwoClassesPublishedWorkAndOnlyReleasedGrades؛ synthetic live semantic check |
| ۸ / ص۱۰ | Generic و endpoint تخصصی مستقل | AiChatService.cs؛ AiRoleContextBuilders.cs | تست‌های AiChatEndpointsTests و نقش‌های تخصصی قبلی |
| ۹ / ص۱۰–۱۱ | محاسبات قطعی در Backend؛ نه LLM | Dashboard و DetailedReport موجود؛ Metric projection | تست‌های Dashboard/Report موجود؛ آمار تازه یا نمودار حدسی ساخته نشده است. |
| ۱۰ / ص۱۱ | ACL، Privacy، zero unauthorized AI | AssistantContextResolver.cs؛ EfAiScopeStore.ChatAuthorization.cs | AI07/09/11/15/18؛ صفر Provider روی درخواست نامجاز |
| ۱۱ / ص۱۲ | انتخاب صریح Child/Class و binding | AssistantContextResolver.cs؛ AiConversationIdentity موجود | GenericHydrationParentForeignChildAndRevokedSelectionNeverInvokeAi؛ GenericHydrationForeignClassSelectionNeverInvokesAi |
| ۱۲ / ص۱۲ | Stream parity، Context تازه، History معتبر | AiChatService.Preparation.cs؛ EfAiConversationStore.cs | AI13–AI15؛ migration و metadata امنیتی تاریخچه |
| ۱۳ / ص۱۲–۱۳ | Knowledge مستقل؛ Source ACL و بدون fallback پنهان | AiChatSources موجود بدون تغییر | AdaptiveInsufficientEvidenceNeverInventsCitationOrHiddenSourcesOnlyFallback؛ AdaptiveSourcesOnlyUsesExactAuthorizedRagAndHistoryCannotOutliveSourceAcl |
| ۱۴ / ص۱۳ | محدودیت deterministic، projection و بدون N+1 | EfAiScopeStore.ChatContext.cs؛ ReportQuerySpec.ActiveClassesOnly | GenericHydrationClassProjectionUsesOneBoundedSqlReadAndNoTrackedEntities؛ سقف‌ها در Unit/Integration |
| ۱۵ / ص۱۳ | خطاهای امن؛ empty مجاز و unauthorized متفاوت | AiContextAuthorization و ProblemDetails موجود | AI07/09/11؛ SourceBindingConflict؛ Frontend Error Handoff |
| ۱۶ / ص۱۴–۱۵ | Acceptance Matrix هجده‌گانه | جدول AI01–AI18 همین گزارش | همهٔ موارد به تست اجراشده متصل‌اند؛ live از fixture داخلی تفکیک است. |
| ۱۷ / ص۱۵ | Unit/Integration/Architecture و موارد منفی | tests/MakanApp.UnitTests/Ai؛ tests/MakanApp.IntegrationTests | دو Full Regression نهایی؛ هیچ حذف/Skip برای سبزشدن انجام نشده است. |
| ۱۸ / ص۱۶ | B1–B9؛ baseline، implementation، tests، AI مستقیم، E2E، handoff | گزارش‌ها و ابزار existing MakanApp.AiIntegrationProbe | B1–B6 محلی؛ B7 یک AI مستقیم واقعی؛ B8 ده نقش/حالت واقعی؛ B9 اسناد و OpenAPI. Publish مستقل BLOCKED_CONFIGURATION. |
| ۱۹ / ص۱۶–۱۷ | تیم AI فعلاً runtime/provider را تغییر ندهد | AiServiceOptions و Provider/Fallback بدون تغییر | Contract موجود مستقیم پذیرفته شد؛ نیازی به تغییر upstream اثبات نشد. |
| ۲۰ / ص۱۷ | SQL credential، کل جدول، history authority، citation جعلی ممنوع | bounded projection و explicit authorization | Privacy test؛ Source ACL tests؛ هیچ DB access برای AI ایجاد نشد. |
| ۲۱ / ص۱۷–۱۸ | Handoff Frontend، نه prompt injection کلاینت | AI_CONTEXT_HYDRATION_HANDOFF_FA.md؛ FRONTEND_ERROR_HANDOFF_FA.md | قرارداد تحویل شد؛ کد/مرورگر Frontend خارج workspace و BLOCKED است. |
| ۲۲ / ص۱۸ | وضعیت AI مقصد؛ KEEP_CURRENT | AiServiceClient و تنظیم معتبر اجرا؛ timeout همان ۳۵ ثانیه | education-fast در ۱۱ تماس واقعی؛ provider/model/fallback/Knowledge/Qdrant/E5 تغییر نکردند. |
| ۲۳–۲۴ / ص۱۸–۱۹ | Definition of Done و تصمیم Backend-owned | پیاده‌سازی، جدول پذیرش و شواهد این گزارش | گیت محلی و AI واقعی ثبت شد؛ نبود private config مانع Publish است، نه مجوز ادعای ZIP آماده. |
| پیوست A/B / ص۱۹–۲۰ | مسیر مطالعه و smokeهای پیشنهادی | Handoff Context و Developer Learning Report | فکت‌ها با تست محلی؛ نام کلاس با AI واقعی؛ تمام سؤالات طبیعی پیوست به‌عنوان live اجراشده معرفی نمی‌شوند. |

## مرزهای باقی‌مانده

Browser Acceptance=BLOCKED؛ Production Backend/IIS/SQL مقصد=NOT_RUN؛ Publish Test/Production=BLOCKED_CONFIGURATION با تأیید مالک مبنی بر نداشتن backup تنظیمات خصوصی. فایل ساختگی/Secret جایگزین و ZIP قابل‌استقرار ادعایی ساخته نمی‌شود. منبع/ACL/GradeRelease و safety موجود حفظ‌اند؛ دسترسی عمومی Admin به History خصوصی ایجاد نشده است.
