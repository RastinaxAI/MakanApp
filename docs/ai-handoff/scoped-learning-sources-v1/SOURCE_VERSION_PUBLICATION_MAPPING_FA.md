# نگاشت مدل‌های Backend به Runtime

«لازم» یعنی الزام مدل مشخص‌شده در آن ردیف. defaultهای ذکرشده رفتار ساخت Domain هستند. Guid.Empty یا زمان پیش‌فرض CLR مرجع معتبر داده نیست.

|مدل و فیلد هدف|منبع و نوع|Nullable، مقدار اولیه یا نبود مقدار|هویت، مجوز و محدودیت|
|---|---|---|---|
|asset.id و version.asset|EducationalSource.Id یک Guid منطقی؛ EducationalSourceVersion.FileAssetId یک Guid فیزیکی|هر دو لازم؛ منبع در زمان ایجاد Guid می‌گیرد|برای زنجیرهٔ چندنسخه‌ای فقط شناسهٔ منطقی کاندیدِ asset است. فایل فیزیکی ممکن است تعویض شود. هر دو مرجع را حفظ کنید؛ انتخاب نام‌ها نیازمند توافق است|
|asset.owner_user_id و owner_role|OwnerUserId از نوع Guid?، CreatedByUserId و FileAsset.UploadedByUserId از نوع Guid|فقط scope شخصی OwnerUserId می‌گیرد؛ نقش تاریخی persist نشده|creator، uploader، مالک شخصی و مالک سازمانی جدا هستند. Manifest.OwnerId در سازمان می‌تواند OrganizationId باشد|
|نام، MIME، بایت، checksum، زمان|FileAsset.OriginalFileName، ContentType، SizeBytes(long)، Sha256Hash(string?)، CreatedAtUtc(DateTime UTC)|نام/MIME/اندازه و زمان لازم، hash ممکن است null باشد|metadata فقط از فایل همان version؛ نام برای نمایش پاک‌سازی شود، مسیر فیزیکی تحویل نشود. نبود hash معتبر → رد اتصال مستلزم hash|
|version.id و number|کلید مرکب EducationalSourceVersion.SourceId(Guid) + Number(int)|لازم؛ CurrentVersion از ۱ شروع می‌شود|شناسهٔ عددی به‌تنهایی یکتا نیست. encoding زوج به شناسهٔ داخلی AI باید پایدار و مشترک باشد|
|version.sha256/time/predecessor|FileAsset همان ردیف، CreatedAtUtc(UTC)، predecessor FK ندارد|زمان و شماره لازم؛ predecessor ریشه تهی؛ برای سایر نسخه‌ها فقط از ledger معتبر|تمام ردیف‌های ۱ تا n، source ثابت، زمان غیرکاهشی، پیوند فایل و hash واقعی را تأیید کنید. نبود ancestor، duplicate، hash ناسازگار، جایگزینی فایل یا برگشت زمان بررسی شود؛ hash فایل n را به n−1 تعمیم ندهید|
|publication.id/version/title|Source.PublishedVersion(int?)، Version.PublicationStatus(enum)، Title(string)، PublishedAtUtc(DateTime?)|pointer و زمان تا انتشار تهی؛ Draft پیش‌فرض|یک pointer جاری. ردیف‌های قبلاً Published می‌توانند باقی بمانند؛ سندی از grant/revoke مستقل چند انتشار وجود ندارد. pointer تازه جای تمام انتشارهای تاریخی نیست|
|publication.scope/visibility|Scope(enum)، Visibility(enum)، OrganizationId?/ClassId?/OwnerUserId?|Hidden در ایجاد؛ Class به org و class، Personal به owner وابسته است|Public برای Library به‌تنهایی مجوز دانلود نیست. Manager جای Teacher یا owner خصوصی نمی‌نشیند|
|chunk.id/text/index|KnowledgeRetrieveResult.ChunkId(string)، Text(string)، Rank(int)، SourceId(Guid)، Version(int)|فقط در نتیجهٔ موفق و غیرخالی؛ برای نبود نتیجه Empty با آرایهٔ خالی|کلید در نتیجه (source,version,chunk) است؛ Backend دفتر دائمی تمام chunkها یا نگاشت هر publication به chunk ندارد|
|citation و اطلاعات بصری|KnowledgeCitation و processing status؛ فیلد visual یا historical uploaderRole در citation نیست|pageStart/pageEnd، sectionTitle و preview nullable؛ حضور کلیدها در DTO لازم است|مرجع نسخهٔ دقیق و متن برگشتی؛ metadata جای شواهد بصری نیست|

**وضعیت‌ها.** EducationalSource.Active/Inactive/Archived وضعیت منطقی‌اند. Draft/Published و PublishedAtUtc وضعیت نسخه را توضیح می‌دهند. FileAsset حذف‌شده یا غیرقابل‌خواندن و Safety برابر ReviewRequired/Rejected برای ارسال کافی نیست. «Revoked» افزون بر تغییر وضعیت منبع می‌تواند حاصل لغو رابطه باشد؛ آن را به یک ستون فرضی تعمیم ندهید. NotRequested/Pending/Processing/Ready/Failed روی نسخه با KnowledgeProcessingState راه‌دور یکی نیستند. Knowledge بین Queued، Extracting، OCR، Chunking، Embedding، Indexing و Ready و خطاهای مرحله‌ای، Superseded، Deleted و ReindexRequired فرق می‌گذارد. Ready فایل یا Safety فقط یک پیش‌شرط است. برای Incomplete یا Unavailable از دادهٔ ناقص موفقیت نسازید.

شواهد [منبع](../../../MakanApp.Domain/Knowledge/EducationalSource.cs)، [نسخه](../../../MakanApp.Domain/Knowledge/EducationalSourceVersion.cs)، [فایل](../../../MakanApp.Domain/Storage/FileAsset.cs) و [تعریف شواهد Knowledge](../../../MakanApp.Application/Knowledge/AiKnowledgeContracts.cs).


### مشخصات فیلدهای اضافهٔ مدل AI

ستون «پیش‌فرض» رفتار constructor داخلی AI است. مقادیر وضعیت باید از شاهد واقعی تأمین شوند؛ مقدار پیش‌فرض اجازهٔ خواندن نمی‌دهد.

|مدل و فیلدها|نوع و پیش‌فرض در AI|شاهد و رفتار Adapter|
|---|---|---|
|schema_version هر مدل|literal نسخه‌دار همان asset/version/publication/chunk/citation v1|در adapter محلی پس از انتخاب decoder؛ معادل ستون SQL نیست|
|asset.original_file_name، mime_type، file_size، sha256، created_at_utc، status|basename و MIME و عدد ۰..۱۰۰ MiB و Digest و UTC لازم؛ status=ACTIVE|از فایل نسخهٔ ریشه برای asset زنجیره؛ hash نسخهٔ ۱ باید با asset برابر باشد. فایل‌های هر revision مستقل بررسی شوند. نام یا hash نامعتبر رد شود|
|version.supersedes_version_id، extraction_status، indexing_status|Identifier?=null، IngestionStatus=UPLOADED و IngestionStatus=EMBEDDING_PENDING|ancestor از ledger تأییدشده؛ نسخهٔ قابل خواندن EXTRACTED و index ACTIVE نیاز دارد؛ Knowledge.Ready به‌تنهایی تمام stateهای مستقل AI را اثبات نمی‌کند|
|publication.owner_teacher_id/owner_student_id؛ organization/school/class؛ official_reference|شناسه‌های nullable و مرجع اختیاری؛ null پیش‌فرض|در ClassShared org/school/class لازم و هر دو private-owner تهی؛ در دو scope شخصی فقط owner متناظر. official_reference در سه scope مورد بررسی null|
|publication.publication_status/ingestion_status/published_at_utc/revoked_at_utc/data_as_of_utc|DRAFT، UPLOADED، UTC?=null، UTC?=null، UTC لازم|در ACTIVE زمان نشر و نبود revoke لازم است. revoked مستقل زمان معتبر می‌خواهد؛ backend زمان لغو مستقل انتشار ندارد؛ زمان رصد با UpdatedAt منبع یکی فرض نشود|
|chunk.publication_id/source_asset_id/source_version_id/version_number/visibility/owner/context|Identifierهای لازم، عدد مثبت، نوع منبع؛ org/school/class/owner nullable|نتیجهٔ Knowledge فقط source/version/chunk را شناسه‌گذاری می‌کند؛ بقیه از mapping مصوب و انتشار دقیق تأمین شوند|
|chunk.index_status/flags/requires_visual_context/text_extraction_method|IndexStatus=PENDING، حداکثر ۱۶ flag یکتا با پیش‌فرض خالی، bool=false، روش اختیاری TEXT/NATIVE_PDF/DOCX/PPTX|Backend wire این منشأ را برنمی‌گرداند؛ پرچم false را به معنی قطعیت استخراج تصویر تفسیر نکنید|
|citation.source_type/title/class_title/section_title/pages/role/time/IDs|title و نوع و asset/publication/version و شماره و uploaded_by_role و UTC لازم؛ class_title و section و هر دو page اختیاری|class_title فقط برای ClassShared؛ scope و title و pages/section و شناسه‌ها دقیقاً با chunk؛ version.created_at ≤ citation.data_as_of ≤ publication.data_as_of. نقش تاریخی، publicationId و dataAsOf در KnowledgeCitation موجود نیستند|

SourceSnapshot داخلی شامل tupleهای assets، versions، publications، chunks با پیش‌فرض خالی و revision عددی با پیش‌فرض ۰ است؛ dataclass آن به‌تنهایی کامل بودن یا تعلق به principal را اثبات نمی‌کند. نمونهٔ آفلاین کامل یک زنجیره در [fixture مدل داخلی](fixtures/ai-model-example.json) آمده است. شکل بیرونی شبکه از این مدل استنتاج نمی‌شود.
