# متن و citation

Backend هنگام ingestion مجوز و آمادگی فایل را تأیید می‌کند، بایت نسخه را با metadata آن می‌فرستد؛ ContentAccess.Mode برابر InlineMultipart است. در جهت Backend→Knowledge، مسیر ingest زیر /api/v1/knowledge/sources/{sourceId}/versions/{version}/ingest قرار دارد. Knowledge مالک extraction، OCR، chunking، index، تشخیص وابستگی به تصویر، موتور retrieval و پیشنهاد citation است. Backend مالک ACL، source/version، checksum و اعتبارسنجی پیش از تحویل است.

|داده|منشأ|قاعدهٔ مصرف|
|---|---|---|
|متن و عنوان|Text از retrieve؛ عنوان نسخه در Backend، عنوان citation در پاسخ Knowledge|متن خالی در آیتم Ok مردود است. عنوان مرجع باید با منبع مجاز سازگار باشد؛ اعتبارسنج موجود غیرخالی بودن عنوان و همسانی خود citation را کنترل می‌کند، تطبیق لفظ‌به‌لفظ با عنوان Domain تضمین آن نیست|
|page، section، quote|KnowledgeCitation، nullable|دو سر صفحه هر دو حاضر و مثبت و مرتب، یا هر دو null؛ quote در صورت درخواست، زیررشتهٔ واقعی متن و حداکثر ۳۰۰ نویسه|
|شناسهٔ citation|SourceId + Version + ChunkId|همان source/version در allowlist و chunk در آیتم retrieval؛ رتبه‌های متوالی، کلید یکتا، envelope منطبق با request و correlation|
|اطلاعات زمانی و نقش|زمان فایل/نسخه و UpdatedAtUtc/ReadyAtUtc پردازش موجود؛ نقش تاریخی uploader و زمان محتوایی برای تمام citationها موجود نیست|dataAsOf و نقش را از زمان پاسخ و نقش جاری حدس نزنید. شناسهٔ خصوصی owner، مسیر، vector ID یا session در citation نمایشی قرار نگیرد|
|متن ناکافی و تصویر|status پردازش و پاسخ Empty یا InsufficientEvidence؛ visual flags در DTO فعلی وجود ندارد|فایل image با متن استخراج‌نشده شاهد متنی نیست؛ پاسخ محدود یا رد. موتور استخراج و سنجش کیفیت با AI است|
|RAG|claim و citation برگشتی|Backend citationهای هر claim را با شواهد retrieval مقایسه می‌کند؛ پاسخ InsufficientEvidence بدون claim/citation معتبر است|

Top-K پیش‌فرض Backend برابر ۸ و بازه ۱ تا ۲۰ است؛ snapshot کامل یا catalog نیست. طبق PDF در adapter داخلی AI معیاری جدا برای ۳ chunk با excerpt حداکثر ۴۰۰ و متن هر chunk تا ۱۶۰۰۰ نویسه وجود دارد؛ سقف داخلی asset برابر ۱۰۰ MiB مجوز upload سامانه نیست. سقف پیش‌فرض بایت ingest در AiKnowledgeOptions برابر ۱۰ MiB است. در AI citation در evidence مدل قرار می‌گیرد؛ قرارداد ChatResponse.sources یا کیفیت متن تولیدشده از این موضوع استنتاج نمی‌شود.

برای adapter یک مسیر بدون چرخه پیشنهاد می‌شود: مالک index در AI، روی **فقط** نسخه‌ها و انتشارهای مجاز از همان operation متن و citation را تهیه کند. اگر Runtime به تمام chunkهای inline نیاز دارد، باید مالکیت و completeness آن در مرز داخلی AI حل شود. ارسال درخواست معکوس به Backend که خود دوباره همان AI را فراخوانی کند مجاز نشده است. منبع نمونه در fixtures دست‌نویس و مصنوعی است. OCR فارسی و کتاب واقعی در این مرحله آزمون پذیرش ندارند.

[اعتبارسنج واقعی پاسخ](../../../MakanApp.Infrastructure/Knowledge/AiKnowledgeClient.Validation.cs) و [مدیریت عملیات](../../../MakanApp.Application/Knowledge/KnowledgeIntegrationService.cs).
