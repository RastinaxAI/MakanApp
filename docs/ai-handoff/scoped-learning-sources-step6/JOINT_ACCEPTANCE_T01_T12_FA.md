# پذیرش T01 تا T12

در هر ردیف، معیار Backend از نتیجهٔ مشترک متمایز است. مرجع ورودی، همان [۶۲ بردار مصنوعی و ۱۲ گروه STEP 5](../scoped-learning-sources-v1/fixtures/joint-scenarios.json) است. شمار اجراها در [گزارش Regression](FINAL_REGRESSION_REPORT_FA.md) ثبت می‌شود.

|شناسه|شاهد محلی و معیار|بخش بازِ پذیرش مشترک|
|---|---|---|
|T01 قابلیت خاموش|DefaultCannotReadCertificatesOrSend؛ مصرف‌کنندهٔ Scoped در Chat عمومی ثبت نشده است. Knowledge معمولی حتی برای مالک به منبع PrivateKind جدید وارد نمی‌شود.|شمار تماس آداپتر هنگام خاموشی و فعال‌سازی کنترل‌شده دوطرفه|
|T02 جعل هویت یا scope|RevalidationRejectsChangedBinding و ScopedSnapshotNeverIncludesOtherClassOrOtherOrganization؛ تغییر حساب/نشست یا افزودن پین غیرمجاز رد می‌شود.|هویت سرویس در مقصد و عدم ارسال داده به Provider|
|T03 جداسازی کلاس و فرزند|ScopedSnapshotParentUsesOnlySelectedChildAndCurrentClass؛ پین کلاس خواهر/برادر رد می‌شود، تعویض selection snapshot قبلی را باطل می‌کند.|همان دو کلاس در مدل AI|
|T04 مالک خصوصی|ScopedSnapshotPrivateSourceRequiresExplicitKindAndMatchingOwner؛ معلم و دانش‌آموز فقط منبع صریح خود را می‌بینند. والد و مدیر مجوز ضمنی ندارند.|تطابق دامنهٔ شناسهٔ Teacher و Student با مدل AI|
|T05 لغو|ScopedSnapshotRequiresCurrentAuthorityForEveryRead و آزمون والد؛ پایان assignment، عضویت، نقش، نشست، تعلیق حساب، لغو رابطه یا پایان ثبت‌نام موجب رد می‌شود.|کنترل مجدد پیش از تحویل بعدی|
|T06 زمان و revision|ExpiryIsExclusiveAndShortenedByTheRealSessionExpiry و RevalidationRejectsChangedBinding؛ برابری زمان با انقضا، عقب‌رفتن ساعت و تغییر revision مردود است.|هماهنگی ساعت و رفتار درخواست منقضی در AI|
|T07 سازگاری|خواندن SQL در Serializ­able انجام می‌شود. تعویض child/class، تغییر محتوا یا مجوز و archive بعد از Prepare باعث رد در Revalidate می‌شود.|رفتار race بعد از انتقال و پیش از generation|
|T08 لغو انتشار|Archive برای همان publication بعد از صدور snapshot آزموده شده است.|دو grant مستقل برای یک asset معادل مستقیم در این مدل ندارد؛ آزمون چندانتشاری در AI باز است|
|T09 زنجیره و citation نامعتبر|ScopedSnapshotChecksEntireVersionChainAndPreservesUnknownProvenance برای gap و digest؛ RetrievalRejectsForgedSourceVersionCitationAndEnvelope برای Knowledge جاری.|تطبیق chunk واقعی و زنجیرهٔ نسخه با index|
|T10 نتیجهٔ ناقص|فقط پین‌های درخواست در یک تراکنش و یک نمای bounded. مورد overflow با ۲۵۷ نسخه و مورد منبع غایب نتیجهٔ جزئی را رد می‌کنند.|تجمیع صفحات index یا پروتکل اثبات کامل‌بودن متن|
|T11 فقدان متن و تصویر|AdaptiveInsufficientEvidenceNeverInventsCitationOrHiddenSourcesOnlyFallback؛ فایل باینری و metadata جایگزین متن نمی‌شوند.|OCR، محدودیت visual و hash قطعهٔ واقعی|
|T12 خطا و Stream|PartialProviderErrorIsTerminalFailureAndSanitized، CallerCancellationAndTimeoutRemainDistinct و AdaptiveGroundedStreamingRequiresNonStreamAndDoesNotGenerateOrFakeDeltas برای مسیرهای موجود.|Handshake، failure پیش و پس از SSE در مسیر Scoped مشترک|

پذیرش زندهٔ هیچ ردیف در این مرحله انجام نشده است. آزمون‌های داخلی Scoped به Provider دسترسی ندارند. برای تأیید «صفر متن خصوصی در مسیر رد»، در پذیرش دوطرفه باید شمار تماس‌ها و عدم تحویل evidence در هر دو سمت بررسی شود.
