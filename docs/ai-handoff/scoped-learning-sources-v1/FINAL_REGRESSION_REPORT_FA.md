# گزارش Regression | STEP 5

مبنای اجرا شاخهٔ `feature/product-v6-backend-alignment` در HEAD `90a32e8136a00af33a6769855bcc63be30bdd82b`، همراه تغییرات ثبت‌نشدهٔ مراحل قبل است. SHA256 درخت سورس آزموده‌شده `d2003271f9d951c356b13af2ec883bd32ffb35772b7f0ebfff59e62a1ad21696` است. در این مرحله کد اجرایی، تست‌های پروژه، Migration و فایل‌های پیکربندی ویرایش نشدند.

|اجرا|Unit|Integration|Architecture|کل|Failed|Skipped|
|---|---:|---:|---:|---:|---:|---:|
|STEP 4، اجرای ۱|1599|2425|16|4040|0|0|
|STEP 4، اجرای ۲|1599|2425|16|4040|0|0|
|STEP 5، اجرای کامل|1599|2425|16|4040|0|0|

Restore راه‌حل و Build در Release موفق شدند. خروجی MSBuild صفر warning و صفر error داشت. در اجرای مجزای متمرکز، 126 مورد Integration همگی موفق بودند. این عدد زیرمجموعهٔ تست‌های راه‌حل است و به شمار Full Regression اضافه نمی‌شود. آزمون‌های امنیتی از جمله منع cross-org، رد foreign source پیش از HTTP، لغو enrollment پس از pin و تغییر context هنگام retrieval در همین suite اجرا شدند. در JOINT_ACCEPTANCE نام‌های قابل‌ردیابی برای هر معیار آمده است.

از مقایسهٔ نام و تعداد occurrence تست‌ها با اجرای دوم STEP 4، 0 مورد حذف‌شده و 0 مورد اضافه‌شده به دست آمد. نتیجهٔ اجرای STEP 5 برابر PASS است. جمع eventهای ثبت‌شده با جمع VSTest برای هر سه پروژه تطبیق داده شد.

|دلیل|رسید محلی|SHA256 فایل رسید|
|---|---|---|
|restore|[restore.json](../../../.artifacts/step5-scoped-learning-sources-20261212-90a32e8/Evidence/restore.json)|`3ff0685039a48a9eaa31261bc1cb8d2afb82ac83980e121d19d80807d431e67e`|
|release-build|[release-build.json](../../../.artifacts/step5-scoped-learning-sources-20261212-90a32e8/Evidence/release-build.json)|`1e19e11f8d38b3b496838c502113bb1a9c721b999d3e45d79d101e85daa597b4`|
|focused|[focused.json](../../../.artifacts/step5-scoped-learning-sources-20261212-90a32e8/Evidence/focused.json)|`6ddf00fba042d5f909bbe675405c7e591f67f387d66a7f5ef7a05ad56be2e580`|
|fixture-validation|[fixture-validation.json](../../../.artifacts/step5-scoped-learning-sources-20261212-90a32e8/Evidence/fixture-validation.json)|`c7affdbbd232b90581222ea63cfe59f8d2f603dd10afd0bcf3ee5b01f9fb8bea`|
|full|[full.json](../../../.artifacts/step5-scoped-learning-sources-20261212-90a32e8/Evidence/full.json)|`44f1ce9ecc85ae531395ba168cb9e8e591979170e7d18dc7631ac0d31ba0e499`|

 
اعتبارسنج OpenAPI 3.0.4 و JSON Schema Draft 2020-12 موفق شد. ۶ DTO عمومی و ۸ DTO outbound به‌همراه ۱۴ نمونهٔ منفی با حذف یک فیلد الزامی بررسی شدند. آزمون consistency آفلاین، SHA256 هر دو revision مصنوعی و رد شش تغییر ناسازگار را تأیید کرد. این کنترل، اجرای Python Runtime یا OCR نیست.

مقایسهٔ SHA256 برای ۶۷ مسیر dirty قبلی و ۴ فایل تنظیمات موجود یکسان بود. سند متنی تأمین‌شده توسط مالک جداگانه حفظ شد. آخرین Migration موجود AddOtpDispatchReservations از STEP 4 است؛ این تحویل schema جدید نمی‌خواهد. تست‌های Integration فقط با دیتابیس موقت fixture اجرا شدند. Commit یا Push برای این تحویل مستنداتی انجام نشد.

طبق سند مالک AI، اجرای تاریخی AI شامل ۱۴۵/۱۴۵ آزمون جدید، ۸۶۲/۸۶۲ متمرکز و در کل ۴۲۱۸ Passed و ۳۷ شکست از قبل شناسایی‌شده بود. این رسید از اجرای جدید Backend جداست. هیچ عددی از آن به شمار تست‌های محلی اضافه نشده است.
