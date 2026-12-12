# قرارداد دسترسی و نسخهٔ منابع آموزشی

## API موجود ایجاد منبع

`POST /api/v1/sources` با احراز نشست جاری، DTO موجود CreateEducationalSourceCommand را می‌پذیرد. فیلد اختیاری جدید privateKind برای scope=Personal یکی از TeacherPrivate یا StudentPersonal است. نبود آن همان ایجاد منبع شخصی قبلی و همان هش idempotency قبلی را حفظ می‌کند. فایل شخصی، متعلق به همان مالک، با نوع و Safety مجاز لازم است. عضویت و شناسهٔ دانش‌آموز از context جاری سازمانی در سرور استخراج می‌شوند. درخواست نمی‌تواند هویت آموزشی را تعیین کند.

پاسخ EducationalSourceResult شامل privateKind است. ایجاد اولیه ۲۰۱، تکرار همان درخواست معتبر ۲۰۰، بافت ناسازگار ۴۰۳ SOURCE_NOT_ALLOWED، ترکیب نوع/دامنهٔ نامعتبر ۴۰۰ SOURCE_REQUEST_INVALID و برخورد ClientOperationId با payload دیگر ۴۰۹ SOURCE_IDEMPOTENCY_CONFLICT است. قابلیت Scoped تأثیری بر هزینه یا روش احراز ندارد. انتشار از `POST /api/v1/sources/{id}/publish` با ExpectedVersion و Reason مثل قبل است. اعتبار زمانی publication با expiry نمای پنج‌دقیقه‌ای تفاوت دارد.

## شواهد HTTP ایزوله

از میزبان واقعی ASP.NET Core با fixture مصنوعی، پاسخ ۲۰۱ ساخت TeacherPrivate و پاسخ ۴۰۳ همان کاربر برای درخواست StudentPersonal ثبت شد. فایل [نمونه‌های ساخت و رد](contracts/synthetic-http.json) شامل شناسه‌ها و عنوان ساختگی همان اجراست. [OpenAPI عملیات](contracts/create-source.openapi.json) از /openapi/v1.json همان build استخراج شده و فقط operation مربوط و schemaهای ارجاع‌شده را دارد. [JSON Schema](contracts/create-source.schema.json) از همان DTOهای منتشرشده به Draft 2020-12 تبدیل شده است. [نمونهٔ نوع نامعتبر](contracts/invalid-private-kind.json) در اعتبارسنج schema رد شد. درخواست با نقش نادرست از نظر schema معتبر است و رد آن به ACL در سرور وابسته است.

## انتخاب بافت و مرز خصوصی

`PUT /api/v1/ai/assistant-context` با SelectAssistantContextCommand و `GET` برای انتخاب فعلی موجودند. Actor و Session از نشست استخراج می‌شوند. Conflict نسخهٔ انتخاب باید با خواندن انتخاب جاری حل شود. تغییر بدنهٔ عمومی Chat مجوزی ایجاد نمی‌کند.

PrepareAsync و RevalidateAsync متدهای داخل فرایند Backend هستند. method و route شبکه برای آن‌ها تعریف نشده است. ورودی اول، نوع Scoped و زوج‌های صریح sourceId/version است. خروجی، نمای metadata برای همان درخواست است. NOT_ALLOWED، NOT_READY، CONTEXT_MISMATCH و INVALID از ثابت‌های AiSourceErrorCodes موجود استفاده می‌کنند. مدیر و والد فقط در محدودهٔ مصوب ClassShared دسترسی دارند. کاربر دارای نقش Teacher یا Student فقط با مالکیت شخصی و binding معتبر در همان سازمان منبع خصوصی آموزشی خود را می‌خواند.

خطای ACL یا تغییر زمینه هیچ محتوای منبع تولید نمی‌کند. درخواست تکراری خواندنی، نیازمند بررسی دوباره است. snapshot جدید می‌تواند revision زمانی جدید داشته باشد. امکان pagination یا snapshot کامل متن خارج از این قرارداد است. افزودن route شبکه، مدل wire جدید یا تغییر Chat/Stream قدیمی به تصمیم و پذیرش مشترک نیاز دارد.

[نگاشت خطای مسیرهای فعلی](../scoped-learning-sources-v1/AI_BACKEND_ERROR_MAPPING_FA.md) · [قرارداد زمان و revision](AUTHORIZATION_SNAPSHOT_CONTRACT_FA.md) · [آداپتر](AI_ADAPTER_IMPLEMENTATION_GUIDE_FA.md)
