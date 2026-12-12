# تحویل کار به تیم AI

|ترتیب|مسئول و تغییر محدود|معیار تکمیل|
|---|---|---|
|۱|Backend/AI/زیرساخت: هویت peer و نسخهٔ wire را طبق G01 تصویب کنند؛ سه متد داخلی synchronous به API عمومی تبدیل نشوند|تعریف مسیر اعتماد به هر دو سوی ارتباط و آزمون رد peer یا عملیات نامجاز؛ feature خاموش|
|۲|AI: translator مستقل برای account، role، teacher membership و learner organization-person، فقط روی شناسه‌های تأییدشده|تطبیق actor و context با operation معتبر، capsule seal فقط داخل فرایند AI، هرگونه self-assertion بی‌اثر|
|۳|Backend/محصول: تعیین Parent، provenance مدیر و خصوصی؛ AI: مصرف یک allowlist مؤثر محدود به فرزند منتخب|رد sibling و کلاس/سازمان دیگر، حفظ scope مالک واقعی؛ publication فرعی به‌تنهایی مجوز نیست|
|۴|Backend: تولید مجوز جاری و snapshot قابل‌مقایسه پس از تصمیم طراحی؛ AI: پیش از read و پیش از مصرف binding، revision، UTC و completeness را بررسی کند|در Runtime توصیف‌شده revision پیش از read گرفته می‌شود ولی snapshot.revision در search مقایسه نمی‌شود؛ سناریوهای T06/T07 باید شکست امن نشان دهند|
|۵|AI: کنترل asset/version/publication/chunk، predecessorهای واقعی، شماره و checksum، زمان و مالک؛ رد provenance نامعلوم|در زنجیرهٔ ناقص یا چند انتشار فاقد مدل، هیچ شاهد خصوصی به مدل نرسد|
|۶|AI/Knowledge: تامین inline text قابل استناد از index در مرز مورد توافق؛ نگاشت visual/partial و حذف metadata خصوصی|fixture معتبر و مخدوش، متن خالی، نیاز به تصویر، citation ناسازگار و Empty آزموده شوند؛ OCR واقعی gate جداست|
|۷|AI: ترجمهٔ deny/missing/invalid/unavailable و cut-off پیش/پس از شروع stream؛ counters فراخوانی adapter/provider در تست|برای deny، expiry، invalid یا incomplete متن ورودی provider صفر؛ no-evidence به موفقیت بازیابی تبدیل نشود|
|۸|هر دو تیم: اجرای مشترک fixtureهای منجمد، ثبت SHA دو سورس، نام آزمون، نتیجهٔ واقعی و محیط|تمام موارد فعال T01–T12 یا محدودیت رد مصوب؛ تصمیم فعال‌سازی پس از پذیرش مستقل|

توسعهٔ importer و parser آفلاین روی fixture مصنوعی و contract جاری قابل شروع است. شروع transport واقعی، گسترش ACL یا ارسال محتوای خصوصی پیش‌نیازهای ردیف‌های ۱ تا ۴ را دارد. OCR، chunking، vector store، ساخت prompt و invocation مسئولیت AI می‌ماند. گام‌های G09 تا G11 (download/preview، چرخهٔ نوشتن، scope و corpus تازه و کیفیت مدل) جدا هستند.


### اجرای گیت در مخزن تیم AI پس از پذیرش

۱. از فایل [مدل مصنوعی](fixtures/ai-model-example.json)، روی ساعت ثابت syntheticUtc و بدون HTTP، claims را به AuthorizedLearningSourceContextV1 و tupleهای snapshot را به مدل‌های مشخص‌شده در [مرجع مالک](../SCOPED_RUNTIME_INTEGRATION_FA.md.txt) تبدیل کنید. capsule را فقط در فرایند تست و از binder موجود بگیرید. مقدار fixture نباید به dependency پیش‌فرض وارد شود.
۲. از get_backend_source_adapter به‌عنوان محل composition استفاده کنید. در آزمون، شمارنده‌های resolve_authority، current_authorization_revision، read_snapshot و RecordingProvider را برای هر operation مستقل ثبت کنید. حالت flag=false باید شمارنده‌های سه متد adapter را صفر نگه دارد. در رد actor/selection ادعایی یا نوع منبع غیرمجاز، read_snapshot و Provider نباید فراخوانی شوند. در دادهٔ ناسازگار پس از read، شمارنده‌های مراحل پیشین ممکن است مثبت باشند؛ فراخوانی Provider باید صفر بماند.
۳. برای T09، کلید remove، duplicate یا replace به JSON Pointer مشخص روی مدل پایه اشاره دارد. فایل صحیح را برای هر variant از ابتدا بخوانید؛ اجرای یک variant نباید fixture بعدی را تغییر دهد. برای آلودگی context، از دو marker مصنوعی متمایز برای chunk مجاز و غیرمجاز استفاده کنید و فقط حضور/غیاب آن‌ها و شمارنده‌ها را ثبت کنید. بدنهٔ prompt یا سند واقعی در رسید مشترک قرار نگیرد.
۴. هر سناریو را هم در chat و هم stream روی same request-bound dependency اجرا کنید. نتیجهٔ «رد» در این دو route می‌تواند پاسخ عمومی معمول باشد؛ طبقه‌بندی درست از نبود marker غیرمجاز، عدم فراخوانی Provider، event پایانی و جداسازی outage حاصل می‌شود. از HTTP status به تنهایی نتیجه نگیرید.
۵. مرجع مالک این آزمون‌های AI را نام می‌برد: test_actual_routes_forward_only_current_policy_authorized_evidence، test_existing_role_policy_denies_private_source_types_before_lookup، test_parent_cannot_replace_the_trusted_selected_child_with_another_authorized_child و test_unexpected_adapter_failure_uses_existing_sanitized_service_error. این‌ها نقطهٔ شروع همسان‌سازی fixture هستند و نتیجهٔ اجرای مشترک STEP 5 محسوب نمی‌شوند. در گزارش مشترک، revision دو سرویس، نسخهٔ fixture، نام تست، status و شمارنده‌های مطمئن را ثبت کنید.
