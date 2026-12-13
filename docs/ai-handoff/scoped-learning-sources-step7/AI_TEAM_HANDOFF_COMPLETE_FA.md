# تحویل نهایی Backend به تیم AI برای منابع آموزشی

**دامنهٔ پذیرش** — کد و آزمون‌های محلی Backend در `81bcb684b92d831e008e2ecf85107e6db47f07da` مبنا هستند. فعال‌سازی Scoped مشترک مسدود است. این بسته مجوز فعال‌سازی، انتشار یا دسترسی به دادهٔ واقعی نمی‌دهد. برای شروع، [پرامپت اجرایی](CODEX_AI_TEAM_IMPLEMENTATION_PROMPT.md)، [فهرست قرارداد](BACKEND_CONTRACT_MANIFEST.json) و [چک‌لیست مشترک](JOINT_ACCEPTANCE_CHECKLIST_FA.md) را کنار هم بخوانید.

## چه چیزی قابل مصرف است؟

* `contracts/create-source.openapi.json` برش عملیات ایجاد منبع از میزبان ایزولهٔ STEP 6 است. `contracts/create-source.schema.json` ورودی را با Draft 2020-12 کنترل می‌کند. نشانی محلی نمونه برای نصب نیست.
* `contracts/synthetic-http.json` پاسخ ۲۰۱ و رد ۴۰۳ را نشان می‌دهد. هر دو درخواست از لحاظ ساختاری معتبرند. در دومی کاربر مجوز نوع درخواستی را ندارد. `contracts/invalid-private-kind.json` در خود Schema رد می‌شود. ایجاد موفق به معنی آماده‌بودن برای AI نیست.
* دو Schema با پیشوند `existing-` و نمونه‌های هم‌خانواده در `fixtures` برای مرزهای قبلی Client و Upstream هستند. هر عضو `dtoExamples` را با تعریف همنام در `$defs` همان Schema بسنجید. نمونه‌های AI و بردارهای آزمون STEP 5 صرفاً برای آزمون محلی‌اند. ساعت و شناسه‌های آن‌ها مصنوعی است.
* تحویل Scoped فعلی درون فرایند Backend است. هیچ مسیر، هدر، قالب انتقال یا DTO شبکه‌ای برای صدور و بازبینی مجوز Scoped تصویب نشده است. ارسال مستقیم شیء داخلی، تغییر خودسرانهٔ Chat یا استفاده از fixture برای مجوز عملیاتی ممنوع است.

## مرزهای HTTP موجود

|عملیات|ورودی، پاسخ و کنترل|
|---|---|
|`POST /api/v1/sources`|نشست معتبر و `CreateEducationalSourceCommand`، شامل فایلِ متعلق به مالک، `clientOperationId` و برای منبع خصوصی آموزشی `scope=Personal` و `privateKind`. پاسخ `EducationalSourceResult` با ۲۰۱ و در تکرار معتبر ۲۰۰. تغییر payload با همان شناسه موجب ۴۰۹ `SOURCE_IDEMPOTENCY_CONFLICT` می‌شود.|
|`POST /api/v1/sources/{id}/publish`|مجوز جاری انتشار، `ExpectedVersion` و `Reason`. نسخهٔ منتشرشده، انتخاب خواندنی را تعیین می‌کند. عملیات دستیابی به متن نیست.|
|`GET /api/v1/ai/assistant-context` و `PUT /api/v1/ai/assistant-context`|خواندن و انتخاب زمینهٔ دستیار با `SelectAssistantContextCommand` و بررسی سروری. در تعارض نسخه ابتدا وضعیت فعلی دوباره خوانده شود.|
|`POST /api/v1/ai/chat` و `POST /api/v1/ai/chat/stream`|مسیرهای موجود. payload چت به کاربر اختیار منبع نمی‌دهد. مسیر عادی Backend به انتقال Scoped متصل نشده است.|

## G01 تا G08

|شکاف|شاهد Backend|تعهد باز|
|---|---|---|
|G01|کلاینت خروجی mTLS با پیش‌فرض خاموش|هویت مجاز peer در AI و پذیرش واقعی دوطرفه|
|G02|حساب و نشست، سازمان، نقش و عضویت فعال|تطبیق قلمرو شناسه‌ها و تعیین تکلیف school_id|
|G03|منابع خصوصی صریح و ClassShared با کنترل والد|مدل مدیر، نقش نامعلوم و تفکیک دامنه‌ها در AI|
|G04|بازخوانی وضعیت جاری و AuthorizationRevision|کنترل مجدد پیش از مصرف و رفتار لغو حین پاسخ|
|G05|نمای immutable فراداده با مهلت و اتصال به Principal|توافق انتقال، تازگی و سازگاری نمای متن|
|G06|نسخهٔ جاری و زنجیرهٔ فایل‌های انتشار واحد|شناسه‌های پایدار در AI، لغو مستقل انتشارهای متعدد|
|G07|شناسه و digest فایل، کنترل ارجاع در Knowledge معمولی|اثبات استخراج متن، کامل‌بودن index و ارجاع دقیق|
|G08|حدود خطاهای محلی|آزمون دوطرفهٔ شکست، زمان و SSE|

وضعیت‌های جزئی با نام تست در `G01_G08_FINAL_STATUS.csv` آمده‌اند.

## مرجع هویت و سه دامنه

`ScopedLearningSourceService.PrepareAsync` از حساب و نشست احرازشده، یک `ScopedLearningSourceKind` و ۱ تا ۳۲ زوج `KnowledgeSourceVersion(SourceId, Version)` استفاده می‌کند. شناسهٔ تهی، نسخهٔ غیرمثبت یا تکرار SourceId حتی با شمارهٔ متفاوت رد می‌شود. ترتیب بر اساس SourceId تعیین می‌شود. `EfScopedLearningSourceStore.ReadAsync` در تراکنش کوتاه Serializable و بدون شبکه، انتخاب دستیار و روابط را دوباره می‌خواند.

|مفهوم در Backend|نگاشت و مرز|
|---|---|
|`ScopedSourcePrincipal.UserId / SessionId`|حساب فعال و نشست متعلق به آن، لغونشده، در هر دو مهلت عادی و مطلق. actor_user_id از User.Id. شناسهٔ نشست نباید وارد متن مدل شود.|
|`OrganizationId / MembershipId / Role`|سازمان، عضویت و RoleAssignment جاری همان حساب. شناسهٔ Teacher همان Membership.Id در همان سازمان است. آرایشی برای school_id مستقل در خروجی وجود ندارد.|
|`ClassId`|کلاس فعال انتخاب‌شدهٔ همان سازمان. برای ClassShared الزامی است. معلم باید TeacherAssignment فعال داشته باشد. Manager در محدودهٔ همان کلاس مجاز است.|
|`StudentId`|OrganizationPerson.Id فعال برای Person حساب دانش‌آموز در همان سازمان. برای کلاس، Enrollment جاری همان شخص لازم است.|
|`SelectedChildId`|SubjectOrganizationPersonId انتخاب‌شده برای والد. رابطهٔ فعال و شروع‌شدهٔ Guardian و Enrollment همین فرزند در همین کلاس الزامی است.|

**TeacherPrivate و StudentPersonal** فقط با انتخاب صریح نوع هنگام ایجاد منبع شخصی و زمینهٔ سازمانی معتبر ساخته می‌شوند. `OwnerUserId, PrivateOrganizationId, PrivateMembershipId` باید همگی منطبق باشند. برای دانش‌آموز `PrivateLearnerId` باید با StudentId برابر باشد و برای معلم خالی است. معلم و دانش‌آموز به منابع خصوصی یکدیگر دسترسی ندارند. Parent و Manager نیز چنین مجوزی ندارند. تغییر عضویت مالکیت را منتقل نمی‌کند. Personal قدیمی بدون نوع، در مسیر معمول قبلی می‌ماند. منبع خصوصی آموزشی از مسیر عمومی Knowledge قابل دور زدن نیست.

**ClassShared** فقط نسخهٔ جاریِ منتشرشده، معتبر از نظر Safety و متعلق به همان کلاس است. برای Parent همین دسترسی با رابطه و ثبت‌نام معتبر فرزند منتخب کافی است. اجازهٔ تازه برای دانلود، پیام خصوصی، فرزند دیگر یا منابع شخصی صادر نمی‌شود. سطح context باید فقط publicationهای همین انتخاب را مجاز کند. انتخاب جدید، اعتبار نمای قبلی را از بین می‌برد.

**مدیر و دادهٔ قدیمی** در بارگذاری سازمانی، FileAsset نقش همان لحظه و حساب واقعی را ثبت می‌کند. پس از تغییر سمت، نقش تاریخی بازنویسی نمی‌شود. مدیر می‌تواند منبع کلاس را ایجاد کند. سمت خواننده و سمت بارگذار را مستقل کنترل کنید. UploadedByRole برای فایل قدیمی یا شخصی می‌تواند null باشد، حتی اگر بعداً مالک خصوصی آموزشی معتبر تعیین شود. null را با نقش فعلی پر نکنید. اگر نمایش قابل استناد این حالت در AI ممکن نبود، قبل از ارائهٔ محتوا آن مورد را رد کنید.

## عمر و لغو مجوز

`ScopedSourceSnapshot` شامل Read، Kind، Selection داخلی، IssuedAtUtc، ExpiresAtUtc و SnapshotRevision است. Read شامل Principal، AuthorizationRevision، ContentRevision، SessionExpiresAtUtc و Publications است. مرز معتبر زمان از لحظهٔ صدور تا پیش از کمینهٔ «صدور + ۵ دقیقه»، انقضای عادی و انقضای مطلق نشست است.

1. `AuthorizationRevision` به Principal، نسخهٔ انتخاب، rowversion حساب، نشست، سازمان، عضویت، نقش و روابط مربوط، نوع، پین‌ها و مجوز انتشار متصل است. مجوز هر انتشار اثر انگشت سطر منبع، نسخه و فایل جاری را هم دارد.
2. `ContentRevision` روی فهرست مرتب Publicationها و فرادادهٔ زنجیرهٔ فایل‌ها محاسبه می‌شود. تغییر index یا متن استخراج‌شده از این عدد نتیجه نمی‌شود.
3. `SnapshotRevision` روی قرارداد داخلی `scoped-source-manifest-v1`، Principal، نوع، پین‌ها، هر دو revision و دو زمان ساخته می‌شود. هر سه digest حاصل SHA-256 روی بایت‌های JSON داخلی .NET هستند. به صورت رشتهٔ opaque مقایسه شوند. هیچ‌یک به‌تنهایی امضا یا مجوز نیست.
4. `RevalidateAsync` حساب و نشست ورودی و زمان را بررسی می‌کند، با همان نوع و پین‌های اولیه مجدد می‌خواند، Principal و دو revision را تطبیق می‌دهد و زمان را دوباره می‌سنجد. تغییر رابطه، انتشار یا انتخاب می‌تواند پیش از انقضا دسترسی را قطع کند. تضمین لغو در میانهٔ انتقال نیازمند سازوکار مشترک است.

## محتوا و استناد

`ScopedPublication` شامل SourceId، Version، Title، PublishedAtUtc و Versions است. هر `ScopedSourceFileVersion` شامل Number، FileId، UploadedByUserId، UploadedByRole، Sha256، SizeBytes، ContentType و CreatedAtUtc **نسخه** است. فقط زوج دقیق EducationalSource.Id و PublishedVersion جاری قابل بازیابی است. FileId شناسهٔ فایل فیزیکی آن نسخه است. شمارهٔ نسخه یا شناسهٔ فایل به‌تنهایی کلید انتشار نیست.

* حداکثر ۲۵۶ نسخه در مجموع، با زنجیرهٔ کامل ۱ تا n، تاریخ ایجاد غیرکاهشی، وضعیت Published، FileValidated و فایل Ready با اندازهٔ مثبت، SHA معتبر، بدون PersonalClass و با سازندهٔ نسخه برابر بارگذار. فایل کلاس باید متعلق به سازمان و فایل خصوصی بدون سازمان و متعلق به مالک باشد. نبود هر پین، شکاف یا اضافه‌بار کل انتخاب را رد می‌کند. نسخه‌های قبلی فقط برای بررسی زنجیره‌اند.
* Backend در این نما شناسهٔ مستقل publication یا source_version_id، نام اصلی فایل، school_id مستقل، متن، مکان صفحه، hash متن و وضعیت کامل index تحویل نمی‌دهد. برای هرکدام منشأ معتبر تعیین کنید. نگاشت پایدار شناسه‌ها و انطباق فایل واقعی با خروجی استخراج و قطعه باید قابل اثبات باشد. فایل‌های هم‌هش مجوز مشترک نمی‌سازند.
* فقط chunk از انتشار، دامنه و نسخهٔ مجاز همان درخواست همراه استناد سازگار قابل استفاده است. دادهٔ partial، قطعهٔ مفقود، صفحهٔ نامعتبر، متن نامطمئن یا نیاز به تصویر، مجوز تولید پاسخ ساختگی یا رجوع به دانش عمومی نیست. در مدل فعلی Backend معادل دو انتشار مستقل یک دارایی با لغو جداگانه وجود ندارد.

## انتقال و خطا

کلیدهای `ScopedLearningSources:Transport` شامل Enabled با پیش‌فرض false، Endpoint و ClientCertificateSha256 هستند. `ScopedAiTransport.PostAsync` در حالت خاموش قبل از دریافت گواهی متوقف می‌شود. در حالت فعال فقط HTTPS ثابت با مسیر مشخص و بدون query، fragment یا اطلاعات کاربر، آدرس خصوصی RFC1918 یا IPv6 ULA و کنترل همهٔ پاسخ‌های DNS مجاز است. اتصال فقط به همان نشانی‌های بررسی‌شده، بدون proxy، cookie یا redirect انجام می‌شود. گواهی یکتای کلاینت از LocalMachine/My با SHA256 و کلید خصوصی و EKU کلاینت، کنترل زنجیره و ابطال آنلاین و اعتبار نام سرور با TLS 1.2/1.3 لازم است. سقف بدنهٔ درخواست و بافر پاسخ هر کدام ۱ MiB و timeout برابر ۳۵ ثانیه است. این کلاینت به‌تنهایی احراز peer نزد AI یا کانال SSE را ثابت نمی‌کند.

|وضعیت|رفتار قابل استناد|
|---|---|
|درخواست نامعتبر|در مسیر مربوط ۴۰۰ با SOURCE_REQUEST_INVALID یا AI_SOURCE_REQUEST_INVALID|
|نشست یا دسترسی|۴۰۱ برای فقدان احراز، ۴۰۳ با SOURCE_NOT_ALLOWED، AI_SOURCE_NOT_ALLOWED یا AI_CONTEXT_NOT_ALLOWED. در مسیرهای پنهان‌سازی ۴۰۴ با SOURCE_NOT_FOUND یا AI_SOURCE_NOT_FOUND|
|دادهٔ ناآماده یا تغییر زمینه|۴۰۹ با AI_SOURCE_NOT_READY یا AI_SOURCE_CONTEXT_MISMATCH در نگاشت موجود. این کدها برای Scoped داخلی نیز استفاده می‌شوند.|
|خطای بیرونی در Knowledge موجود|از جمله ۵۰۲ AI_KNOWLEDGE_RESPONSE_INVALID، ۵۰۳ AI_KNOWLEDGE_UNAVAILABLE و ۵۰۴ AI_KNOWLEDGE_TIMEOUT|

در ProblemDetails شناخته‌شده status و code و شناسه‌های رهگیری معتبرند. در قطع اتصال و پس از شروع SSE الزاماً JSON وجود ندارد. وضعیت‌های فوق را برای endpoint تعریف‌نشده تعمیم ندهید. در رد، انقضا، ابهام و پاسخ ناقص، دریافت evidence و تماس Provider ممنوع است. کنترل دقیق خطا و Retry در پرامپت همراه آمده است.
