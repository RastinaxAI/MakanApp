# نتیجهٔ اعتبارسنجی STEP 6

تمام اعداد زیر از رویدادهای VSTest روی SQL موقت و مستقل محیط کار جمع‌آوری شدند. جمع هر assembly با شمار اعلام‌شدهٔ موتور تست تطبیق داده شد. تست متمرکز زیرمجموعهٔ تست کامل است.

|اجرا|Unit|Integration|Architecture|کل|Failed|Skipped|
|---|---:|---:|---:|---:|---:|---:|
|مبنای STEP 5|1599|2425|16|4040|0|0|
|final-focused-unit|279|0|0|279|0|0|
|final-focused-integration|0|249|0|249|0|0|
|full-1|1616|2440|16|4072|0|0|
|full-2|1616|2440|16|4072|0|0|

تعداد موارد افزوده‌شده 32 است. هر ۴۰۴۰ مورد قبلی با نام و تعداد occurrence قبلی در هر دو اجرا حضور داشتند. بررسی مجدد تمام فایل‌های سورس و تنظیماتِ تحت fingerprint قبل و بعد هر اجرا انجام شد.

SHA256 یکسان برای هر دو دور و هر دو Build برابر `538ac2de01658b290e496782f8caca255c3b4bdf1d05daed98bbc0cbf457da01` است. Restore، Release Build، تکرار Release Build و بررسی EF pending model changes موفق بودند. هر دو Build صفر warning و صفر error داشتند.

یک اجرای مقدماتی به‌علت هم‌پوشانی استفاده از LocalDB ثابت fixture، و یک Build مقدماتی به‌علت قفل DLL توسط testhost پذیرفته نشدند. runner یک اجرای فاقد تست کشف‌شده را نیز رد کرد. استخراج نهایی نمونهٔ HTTP و اجرای نهایی تست‌های Integration ترتیبی بودند. اجرای شکست‌خورده از گزارش تاریخی حذف نشده است.

|رسید|SHA256|
|---|---|
|[validated-restore](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/validated-restore.json)|`c6acb961fc3f1f839b9e15163c85246dfdf5f0a21a1c0e4508e64767be925b28`|
|[clean-release](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/clean-release.json)|`ae1a6febae4b590dfd4f813f51bfe25590f939014ff80f0bf66dcc1f6db19820`|
|[final-focused-unit](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/final-focused-unit.json)|`e69c0055c56b6a679dee00dbdcf898ea457a83f3e34f04cf262bf41fd2b2e305`|
|[final-focused-integration](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/final-focused-integration.json)|`7f76d0a544fef5010294f91dc8ab4a3dd866cd8cc4ffe77c537e55ad256c78ac`|
|[full-1](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/full-1.json)|`a7f479ba28678a9d645239b22d5929f748432433e01b29d6b5c8760587301276`|
|[release-2](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/release-2.json)|`62747db54041ea62e7fd24817fccaa8619942f3e15ed1c9f1a90394c6839c1ab`|
|[full-2](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/full-2.json)|`09a9199949b9d0d64593d7d1b70a2785e97a59c055d54200f75a8d65446ab080`|
|[ef-model](../../../.artifacts/step6-scoped-learning-sources-20261212-90a32e8/Evidence/ef-model.json)|`4294239ec214c6ff139e4bae080f9954b4950baef44d518cca90fbc84d451e6b`|

۲۲ فایل STEP 5 و چهار فایل تنظیمات با SHA256 قبلی مطابقت داشتند. از ۶۷ مسیر dirty قبلی، ۶۶ فایل دقیقاً همان بایت‌ها را داشتند. فقط به ModelSnapshot پیشین ۳۵ خط در شش محل اضافه شد. نسخهٔ پیش از تغییر به‌همراه هش آن در شواهد محلی نگه‌داری می‌شود.

OpenAPI استخراج‌شده از میزبان ایزوله، Schema ورودی، پاسخ ۲۰۱، رد ۴۰۳ و fixture دارای privateKind ناشناخته اعتبارسنجی شدند. آزمون مشترک با AI عملیاتی، deploy و اجرای Migration روی SQL مقصد انجام نشد.
