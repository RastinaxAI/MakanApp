# قرارداد نمرهٔ آزمون برای Frontend

این تغییر فقط Backend است. UI پیاده‌سازی یا تست مرورگر در این مخزن انجام نشده است. [مرجع API](../backend-api-reference.md) مسیر و DTO کامل را نگه می‌دارد.

## محدوده‌های قطعی

| مقدار | قانون |
|---|---|
| MaxScore نسخهٔ جدید آزمون | ۱ تا ۱۰۰، شامل دو سر بازه؛ حداکثر دو رقم اعشار |
| وزن سؤال | ۰٫۰۱ تا MaxScore همان نسخه؛ حداکثر دو رقم اعشار |
| AwardedScore | صفر تا وزن سؤال تثبیت‌شده؛ حداکثر دو رقم اعشار |
| TotalScore | صفر تا سقف نسخهٔ Attempt؛ جمع نمرات همان سؤال‌ها |

Domain و Application مرجع اعتبارسنجی‌اند؛ مقدار نامعتبر round، clamp یا به success تبدیل نمی‌شود. ۱۷٫۲۵ معتبر است؛ ۱۰٫۱۲۳، مقدار منفی، سقف صفر، سقف کمتر از یک و سقف بالاتر از صد رد می‌شوند. صفر برای پاسخ غلط/بی‌پاسخ و تصحیح مجاز است. DTO مالی یا نمرهٔ Assignment تغییر نکرده است.

در Draft مجموع وزن‌ها موقتاً می‌تواند با سقف برابر نباشد؛ هر وزن مستقل باید معتبر باشد. Publish فقط با برابری دقیق decimal مجموع وزن‌ها و MaxScore ممکن است. کاهش MaxScore زیر وزن سؤال موجود اتمیک رد می‌شود. نسخهٔ Published تغییر درجا نمی‌پذیرد.

## مسیرهای واقعی

| Method | Route پس از `/api/v1/academic` | ورودی مهم |
|---|---|---|
| POST | `/classes/{classId}/exams` | CreateExamDraftCommand؛ MaxScore صریح |
| PATCH | `/exams/{examId}` | UpdateExamDraftCommand و ExpectedVersionRowVersion |
| POST | `/exams/{examId}/questions` | AddExamQuestionCommand؛ Score و نسخهٔ جاری |
| PATCH | `/exams/{examId}/questions/{questionId}` | UpdateExamQuestionCommand و هر دو RowVersion |
| POST | `/exams/{examId}/publish` | PublishExamCommand و نسخه‌های جاری |
| POST | `/exams/{examId}/versions` | قرارداد versioning موجود؛ نسخهٔ جدید تابع محدودهٔ جدید |

مسیرهای تصحیح موجود نیز زیر همان `/api/v1/academic` هستند:

| Method | Route | Request → Response |
|---|---|---|
| POST | `/exam-attempts/{attemptId}/grading` | بدون body؛ ایجاد/خواندن Draft → ExamGradeDto با 200 |
| PATCH | `/exam-attempts/{attemptId}/grading/questions/{attemptQuestionId}` | GradeExamQuestionCommand؛ AwardedScore و ExpectedGradeRowVersion → ExamGradeDto |
| POST | `/exam-attempts/{attemptId}/grading/complete` | CompleteExamGradeCommand و version جاری → ExamGradeDto |
| POST | `/exam-attempts/{attemptId}/grade/release` | ReleaseExamGradeCommand؛ ClientOperationId و ExpectedGradeRowVersion → ExamGradeReleaseDto |
| POST | `/exam-attempts/{attemptId}/grade/corrections` | CorrectReleasedExamGradeCommand؛ CorrectionReason و ExpectedReleasedGradeRowVersion → ExamGradeDto با 201 |

تصحیح از ExamVersionId و سؤال‌های frozen همان Attempt می‌خواند، نه MaxScore نسخهٔ جاریِ دیگر. AwardedScore صفر تا وزن همان سؤال است؛ complete/release به review کامل و اختیار جاری نیاز دارند. Released grade با اصلاح صریح نسخه‌بندی می‌شود و تا Release جایگزین، نمرهٔ رسمی قبلی محفوظ است. برای feedback خصوصی همان DTO/ACL موجود رعایت شود؛ Generic AI یادداشت خصوصی دریافت نمی‌کند.

نشست معتبر و مجوز آموزشی جاری منبع لازم است. نقش تنها کافی نیست؛ OrganizationClass و PersonalClass مرز مجوز خود را حفظ می‌کنند. این تغییر قابلیت آموزشی خاموش PersonalClass را فعال نمی‌کند.

## خطا و رفتار پیشنهادی کلاینت

| HTTP / code | اقدام |
|---|---|
| 400 EXAM_MAX_SCORE_INVALID | مقدار سقف و تعداد اعشار را در همان فرم نشان بده |
| 400 EXAM_QUESTION_SCORE_INVALID | وزن سؤال را با سقف همان نسخه مقایسه کن |
| 400 EXAM_SCORE_TOTAL_INVALID | مجموع دقیق وزن‌ها و سقف را قبل از Publish نمایش بده |
| 400 EXAM_GRADE_SCORE_INVALID | نمرهٔ سؤال/جمع را اصلاح کن؛ صفر معتبر است |
| 400 REQUEST_INVALID | null، نوع JSON نامعتبر، overflow و ورودی خراب را از خطای دامنه جدا کن |
| 412 CONCURRENCY_CONFLICT | refetch و تصمیم کاربر؛ درخواست قدیمی را خودکار overwrite نکن |
| 409 EXAM_VERSION_LOCKED | نسخهٔ منتشرشده را از مسیر نسخه‌بندی مدیریت کن |
| 401 / 403 / 404 | نشست، مجوز جاری و پنهان‌سازی منبع را طبق contract موجود تفسیر کن |

از code اختصاصی استفاده کن و خطا را زیر Generic Conflict مخفی نکن. traceId/correlationId را برای پشتیبانی نگه دار؛ پاسخ، Token یا محتوای خصوصی را لاگ نکن. OpenAPI برای MaxScore جدید minimum=1، maximum=100 و multipleOf=0.01 دارد؛ برای وزن minimum=0.01 است. سقف واقعی تصحیح همچنان از سؤال/نسخه گرفته می‌شود.

## اطلاعات تاریخی

ستون‌های decimal(9,2)، رسید، frozen question، GradeRevision و GradeRelease قبلی بازنویسی نشده‌اند. برای نسخهٔ تاریخی با مقیاس خارج از بازهٔ جدید، از جمله بزرگ‌تر از ۱۰۰، تصحیح/نمایش به مقیاس همان نسخه وفادار می‌ماند. سقف نگه‌داری تاریخی در Domain از سقف ایجاد نسخهٔ جدید جداست؛ SQL constraint جدیدِ <=100 روی همهٔ داده‌های قبلی اضافه نشده است.

ایجاد نسخهٔ بعدی که به‌طور ضمنی سقف Legacy نامعتبر را کپی کند، با EXAM_MAX_SCORE_INVALID رد می‌شود؛ هیچ تبدیل حدسی به ۱۰۰ انجام نمی‌شود. تبدیل مقیاس یا تغییر دادهٔ Legacy، تصمیم/عملیات مستقل لازم دارد. وجود این داده در دیتابیس مقصد بدون دسترسی و Evidence ادعا نشده است.

تست‌های Domain مرزها، مجموع دقیق، صفر و حفظ نسخهٔ قبلی را پوشش می‌دهند. Integration مسیر واقعی HTTP/SQL، JSON نامعتبر، تغییر وزن/سقف، Publish و RowVersion را بررسی می‌کند. نتیجهٔ Regression در [گزارش توسعه‌دهنده](../dev/DEVELOPER_LEARNING_REPORT_FA.md) ثبت می‌شود.
