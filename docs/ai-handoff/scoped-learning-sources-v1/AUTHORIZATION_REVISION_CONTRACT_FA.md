# تازگی مجوز و لغو

|مقدار|موجود در Backend|معنای مورد نیاز برای اتصال|
|---|---|---|
|Content revision|زوج SourceId/Number، RowVersion منبع و نسخه، شناسه و هش فایل|تعویض فایل یا تغییر ردیف مستند می‌شود؛ binding باید نسخهٔ دقیق را pin کند|
|AuthorizationRevision انتخاب|EfAiSourceAuthorizationService دو RowVersion را به فرم Base64 با «:» متصل می‌کند|ختم عضویت، تدریس، enrollment، رابطهٔ Guardian، تغییر role/context/class یا حق Publication لزوماً هیچ‌کدام را عوض نمی‌کند|
|Snapshot revision|قرارداد جاری aggregate هم‌زمان تمام این روابط ندارد|شناسهٔ مجموعهٔ دادهٔ کامل و واحد قابل بازاعتبارسنجی، مستقل از rowversion فایل|
|IssuedAtUtc / DataAsOfUtc / ExpiresAtUtc|مهرهای زمانی رویدادهای Domain/Knowledge و ساعت سرور موجودند؛ سه زمان مقید به authority در wire نیستند|صدور توسط Backend، لحظهٔ مشاهدهٔ داده و پایان اعتبار سه معنی متفاوت دارند|

در `KnowledgeAuthorizationService.ReauthorizeAsync` دسترسی و نسخه دوباره بررسی می‌شود؛ `KnowledgeIntegrationService` نتیجهٔ دریافت‌شده را پیش از تحویل دوباره می‌سنجد. پس از لغو، درخواست بعدی باید از وضعیت جاری عبور کند. ذخیرهٔ history یا داشتن RowVersion پیشین این مرز را کنار نمی‌زند.

پیشنهاد برای توافق: سنجش هم‌زمان حساب/نشست، انتخاب versioned context، role و membership، انتساب یا enrollment، GuardianRelation در کاربرد مربوط، وضعیت کلاس و منبع و انتشار. می‌توان برای هر درخواست این مجموعه را از SQL دوباره خواند و در یک عملیات مقید بررسی کرد. جایگزینِ epoch پایدار نیازمند پوشش **همهٔ مسیرهای تغییر** و بررسی schema است. شکل digest به‌تنهایی تضمین تازگی/اصالت نمی‌دهد. بعد از هر تغییر مؤثر، دادهٔ قبلی رد و authority از نو محاسبه شود.

PDF محدودیت حداکثر پنج دقیقه را برای claims طرف AI گزارش می‌کند؛ این حد سقف مجاز بودن دادهٔ خصوصی یا TTL عمومی تاریخچه نیست. برای آزمون آفلاین پیشنهاد شده: ساعت UTC قابل‌کنترل سرور، زمان‌ها با offset صفر، issued ≤ now و issued ≤ expiry، dataAsOf ≤ now، now < expires؛ در equality یا clock نامعتبر رد. حداکثر سن claims و فاصلهٔ انقضا نیز جداگانه طبق قرارداد AI کنترل شوند. تحمل skew مثبت، TTL دقیق و منبع زمان مصرف‌کننده نیازمند توافق‌اند. دسترسی برگشت‌گرفته حتی پیش از expiry نباید در درخواست بعدی معتبر باشد.

توقف فوری مدل پس از ارسال context یا بازپس‌گیری توکن‌های SSE ارسال‌شده تضمین فعلی نیست. برای عملیات بعدی ACL جدید خوانده می‌شود؛ برای لغو حین generation، مالک محصول باید نقطهٔ قطع و مسئول پایش آن را تصویب کند.


در مرجع اصلی AI شرط هنگام bind دقیقاً now < expires ≤ now + 5min و now − 5min ≤ claims.data_as_of ≤ now است. در validate، رسیدن به expiry یا قدیمی‌شدن claims کفایت می‌کند. data_as_of این claims از publication.data_as_of مستقل است. issuedAt پیشنهادی مفهوم transport است و فیلد موجود capsule محسوب نمی‌شود. آزمون equality، یک لحظه قبل/بعد، مرز پنج دقیقه و offset در fixture T06 آمده است.
