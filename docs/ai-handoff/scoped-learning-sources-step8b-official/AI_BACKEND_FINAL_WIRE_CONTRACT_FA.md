# نسخهٔ پیشنهادی نهایی Backend برای پذیرش دو تیم

این قرارداد برای `scoped-v1.1` ساخته شده و اجرای مشترک آن هنوز تأیید نشده است. در Backend فقط کلاینت مستقل `ScopedWireClient` و مدل‌های نسخه‌دار اجرا می‌شوند. در AI باید route جدید و کنترل‌های این سند پیاده شوند. `AiChatService.ChatAsync`، `StreamChatAsync` و `AiController.StreamChat` فعلاً همان مسیرهای قبلی‌اند. هیچ callback، دسترسی عمومی به source، انتقال فایل، مسیر اینترنتی تازه یا سیم‌کشی فعال در Chat ایجاد نشده است.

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

## تفاوت نسخهٔ ۱٫۱ و بستهٔ رسمی AI

مقدار دقیق `binding.version` در هر سه مرحله و در پاسخ خطا `scoped-v1.1` است. مسیر عمدهٔ v1 ثابت مانده است. افزودن `authority.adapter` برای مصرف‌کنندهٔ سخت‌گیر سازگار با نسخهٔ قبل نیست. دو طرف باید یک نسخه را بپذیرند. خواندن نمونه‌های قبلی بدون adapter برای آزمون سازگاری Backend باقی است. هیچ downgrade، تولید شناسهٔ جایگزین در AI یا استفاده از قرارداد عمومی به عنوان fallback مجاز نیست. اسناد OpenAPI در ورودی تیم AI دربارهٔ ایجاد منبع هستند و این مسیر را مستقر نمی‌کنند.

### نگاشت به مدل‌های BackendStep7Adapter

این جدول به `json_schemas/source_snapshots/app/learning_sources/backend_step7.py` در commit تیم AI و نام Python پیش از تبدیل به camelCase مربوط است. ترتیب داده‌ها حفظ می‌شود. در تست، JSON array به tuple، رشتهٔ Z به datetime آگاه از UTC و بایت Base64 معتبر به bytes تبدیل شود. استفادهٔ مستقیم از dict به جای dataclass یا شناسهٔ synthetic به جای نشست واقعی معتبر نیست.

|ورودی معتبر|فیلد مقصد|قید|
|---|---|---|
|authority.principal.actor_user_id و effective_role|Step7Principal.user_id و role|فقط حساب جاری و نقش انتخاب‌شدهٔ معتبر|
|organization_id و membership_id|همان نام‌ها|عضویت در همان سازمان و RoleAssignment جاری|
|selected_class_id، student_id و selected_child_id|class_id، student_id و selected_child_id|دانش‌آموز OrganizationPerson خودش را دارد. والد فقط شناسهٔ فرزند منتخب را دارد، student_id والد null است|
|authority.adapter.session_binding_id|Step7Principal.session_id در adapter نسخه‌دار|مرجع opaque محدود به یک snapshot و یک نشست. استفاده از request_id، شناسهٔ مکالمه یا اطلاعات درخواست کاربر ممنوع|
|authority.adapter.effective_session_expires_at_utc|Step7ReadRecord.effective_session_expires_at_utc|پایان مؤثر نشست در خواندن اول، مستقل از سقف عمر snapshot. افت پایان نشست به پیش از انقضای snapshot در بازخوانی، توقف است|
|authority.kind، issued_at_utc، expires_at_utc|همان نام‌ها در Step7ReadRecord|زمان UTC، پایان انحصاری و kind واحد|
|binding.*_revision|سه رشتهٔ متناظر در Step7ReadRecord|مقایسهٔ دقیق و مستقل طبق [سند نسخه‌ها](AUTHORIZATION_CONTENT_SNAPSHOT_REVISIONS_FA.md)|
|authority.allowed_publications|pins|زوج‌های مرتب source_id و published_version، یک پین برای هر منبع، بدون جستجوی latest|
|authority.adapter.bindings و authority.publications|bindings از نوع Step7SourceBinding|اتصال یک‌به‌یک بر اساس زوج پین در همان ترتیب، title و published_at_utc از انتشار، files از versions با هر هشت فیلد Step7FileVersion|
|principal.school_id|claims.school_id و schools|مقدار اول null و آرایهٔ دوم خالی در پیشنهاد فعلی. جایگزینی با OrganizationId ممنوع. در صورت اجباری بودن مدرسه، بسته بماند|
|principal، relations و فهرست مجاز|claims از نوع AuthorizedLearningSourceContextV1|الگوی زیر و داده‌های `Fixtures/adapter-inputs.jsonl`، فقط تحت کنترل سمت سرور|

مرجع نشست با SHA256 روی UTF-8 اتصال دقیق چهار جزء با `|`، بدون newline یا BOM، سپس hex کوچک ساخته می‌شود. ترتیب `scoped-v1.1|UserId:D|SessionId:D|SnapshotRevision` است و Guidها حروف کوچک دارند. مقدار خام نشست فقط در Backend می‌ماند. مرجع، اعتبارنامه یا شناسهٔ پایدار کاربر نیست. پس از تعویض نشست یا snapshot عوض می‌شود. AI مجاز به ساخت مرجع تازه یا ثبت آن در لاگ نیست. در fixture، `session_ref` ساختگی و فقط ورودی محلی تست است.

`source_asset_id` همان شناسهٔ منبع است. کلید انتشار، رشتهٔ `<source_id>:<published_version>` و کلید هر نسخه، رشتهٔ `<source_id>:<number>` با اعشار صحیح بدون صفر پیشرو است. این دو در فضای نوع خود تفسیر می‌شوند. آخرین کلید نسخه باید با کلید پین تطبیق داشته باشد. کلیدها از خود Backend می‌آیند. تبدیل بی‌مدرک این نام‌ها به شناسه‌های مستقل ایندکس قبلی AI مجاز نیست. انتشار مستقل روی یک فایل مشترک خارج از این مدل است.

### اعطای آموزشی

`actor_teacher_id` فقط برای Teacher برابر MembershipId، `actor_student_id` فقط برای Student برابر OrganizationPersonId است. نام گونه در claims و publication یکی از CLASS_SHARED، TEACHER_PRIVATE و STUDENT_PERSONAL است. دادهٔ مجوز به زمان issued_at_utc مقید است. چند نوع، General Knowledge، Organization Shared و Official Reference در همین تبادل مجاز نیستند. actor، scope، متن سؤال، نام هدر، workspace و شناسهٔ دستگاه هیچ مجوز مستقلی ایجاد نمی‌کنند.

|منبع و نقش|شرط ضروری و نگاشت|
|---|---|
|ClassShared مدرس|teacher_assignment به TeacherAssignment همان کلاس و سازمان|
|ClassShared دانش‌آموز|student_enrollment به StudentEnrollment با student_id همان شخص|
|ClassShared مدیر|manager_class به ManagerScope سازمان فعال، بدون جعل Teacher|
|ClassShared والد|parent_child و parent_selected_class با GuardianRelation و Enrollment فعال. فقط یک عضو در authorized_child_ids متناظر با فرزند منتخب، یک child_grant با relationship_status=ACTIVE و ChildEnrollment همان فرزند. class_grants ریشه خالی است. تقاطع allowed_publication_ids ریشه و زیرمجوز همان فرزند الزامی است|
|TeacherPrivate|private_ownership با private_owner_user_id، private_organization_id، private_membership_id همان مالک و private_learner_id=null|
|StudentPersonal|همان سه کنترل با private_learner_id معتبر همان یادگیرنده|

در اشتراکی هر چهار فیلد private مقدار null دارند. کلاس، سازمان، مجوز جاری، نسخهٔ منتشرشده، وضعیت انتشار و Safety هم‌زمان بررسی می‌شوند. فرزند دیگر، حتی با GuardianRelation معتبر، نباید قطعه یا اختیار اضافه کند. والد و مدیر به محتوای خصوصی دیگران دسترسی ندارند. این مسیر مجوز دانلود جدید نمی‌سازد. Personal معمولی منشأ هیچ‌یک از دو نوع خصوصی نیست.

### منشأ داده و استناد

۱. `created_by_user_id` سازندهٔ منبع است. نقش واقعی بارگذار هر نسخه در `uploaded_by_role` ممکن است Manager یا null باشد. null به‌معنی نامعلوم باقی می‌ماند. نقش جاری خواننده، نقش سازنده و نقش بارگذار قابل جایگزینی نیستند. نقش مالک ایندکس فقط با شواهد معتبر مستقل قابل استفاده است. هیچ backfill، نقش Teacher ساختگی یا grant بر پایهٔ نقش بارگذار مجاز نیست.

۲. پیش از ready، AI باید دقیقاً نسخه‌های ۱ تا N، رابطهٔ supersedes، شناسه و زمان، اندازه، SHA256، MIME، تاریخ انتشار، وضعیت‌ها و تطابق source، publication و هر chunk را کنترل کند. سازمان asset خصوصی در مدل AI خالی و سازمان publication متناظر با سازمان مجوز است. برای کلاس هر دو سازمان یکسان‌اند. تاریخ نسخه‌ها صعودی غیرکاهشی و حداکثر برابر issued است. زنجیرهٔ ناقص، نقش ناشناخته همراه اثبات ناقص یا اختلاف digest موجب عدم استفاده می‌شود.

۳. بایت‌های مجاز باید از مسیر محلی مورد اعتماد AI با همان پین و digest در دسترس باشند. قرارداد exchange فایل منتقل نمی‌کند. `source_proof` ساختگی در fixture، پس از decode دقیق، Step7TextProof برای نسخهٔ جاری است. `file_ledger` بایت‌های UTF-8 مصنوعی تمام نسخه‌ها را دارد. AI باید با همان نسخهٔ extractor، class_title و max_chunk_chars، آماده‌سازی را تکرار کند و کل فهرست مرتب قطعات را با نمایش canonical همان implementation مقایسه کند. آماده‌سازی متن تست با OCR یا موتور واقعی AI تأیید نشده است. متن عنوان یا هش تنها جای اصل داده را نمی‌گیرد.

۴. برای هر WireEvidence شناسهٔ منبع، نسخه و فایل و sha256 فایل جاری دقیقاً مطابق پین، index_revision رشتهٔ ثابت همان نمای محلی، extracted_text_sha256 هش بایت UTF-8 متن استخراج‌شدهٔ همان فایل، chunk_id یکتا در همان منبع، chunk_sha256 هش بایت UTF-8 متن همان قطعه، page برابر page_start و requires_visual_context مطابق قطعه است. در این fixtureها متن سادهٔ نسخهٔ آخر و متن استخراج‌شده یکسان‌اند. citation کامل AI باید source_asset_id، publication_id، source_version_id، version_number، عنوان، visibility به عنوان source_type، بازهٔ صفحه، section، نقش واقعی همان نسخه و زمان data_as_of_utc را با همان snapshot منطبق کند. اطلاعات اضافی citation روی wire ارسال نمی‌شوند. Backend مقید بودن شاهدها به پین و ثبات آن‌ها را می‌سنجد. بازتولید متن و صحت معنایی citation مسئولیت AI است.

۵. در نسخهٔ حاضر، نتیجهٔ داخلی AI یک نمای کامل است. wire پارامتر صفحه یا cursor ندارد. اگر گردآوری داخلی چند بخش داشت، قبل از استفاده یک پوشش یکتا و مرتب بدون more، با یک principal، مجموعهٔ پین و هر سه revision ثابت الزامی است. skip، تکرار، تغییر scope یا تغییر index کل نما را رد می‌کند. نمای کاملِ خالی نتیجهٔ غیاب منبع دارد. سقف مصنوعی ۱۰۲۴ فقط در بردار byte-limit روی بایت decodeشدهٔ test_page پیش از parse اجرا می‌شود. سقف واقعی بدنهٔ wire مستقل است.

۶. _seal و اثرانگشت ایندکس در پیاده‌سازی فعلی AI محلی‌اند. آن‌ها در JSON قرار نمی‌گیرند و با snapshot_revision جایگزین نمی‌شوند. بررسی هویت دوطرفه طبق [سند mTLS](MTLS_PEER_IDENTITY_CONTRACT_FA.md) پیش‌نیاز مصرف است. در نبود نگاشت واقعی پین، اثبات بایت یا مجوز peer، هیچ مدل یا پاسخ عمومی نباید جایگزین شود.
