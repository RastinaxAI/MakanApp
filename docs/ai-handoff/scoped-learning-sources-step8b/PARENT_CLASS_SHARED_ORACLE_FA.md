# حکم نهایی والد و کلاس منتخب

برای یک والد با حساب و نشست فعال، نقش Parent معتبر و انتخاب یک فرزند، منبع ClassShared مجاز است اگر و تنها اگر رابطهٔ جاری GuardianRelation با همان شخص فعال، عضویت و سازمان معتبر، کلاس فعال، ثبت‌نام جاری همان فرزند در همان کلاس، ACL فعلی و پین دقیق منبع فعال و Published با وضعیت FileValidated برقرار باشند. آماده بودن شاهد ایندکس و اعتبار زمانی نیز برای تماس با مدل لازم‌اند. گزینهٔ موافقت مجزای ناشر برای والد اضافه نمی‌شود.

|بردار در هر دو مسیر|نتیجهٔ مورد انتظار|
|---|---|
|T03-parent-class|ALLOW و دقیقاً یک فراخوانی تولید برای نسخهٔ ۲|
|T03-selected-child-a، T02-cross-child|DENY حتی اگر فرزند دوم هم در حساب وجود داشته باشد|
|T03-subgrant-only|DENY چون publication سطح context مجاز نیست. مجوز فرزند به‌تنهایی قابل ارتقا نیست.|
|T04-parent|DENY برای StudentPersonal. TeacherPrivate هم برای والد بسته است.|
|T05-GuardianRelation، T07-revoked|REVOKED و بدون تحویل بعدی. پاسخ قبلی مجوز درخواست تازه ایجاد نمی‌کند.|
|T07-context-changed و between-pages|رد کل snapshot قدیمی و توقف مصرف|

تنها یک ChildEnrollment در child_grants همان فرزند قرار می‌گیرد. فهرست فرزندان مجاز در adapter منحصر به فرزند منتخب است. هیچ‌گونه تجمیع کتابخانهٔ دو فرزند یا گسترش دانلود، سابقهٔ خصوصی، Messenger یا مدیریت مدرسه رخ نمی‌دهد. نتیجهٔ DENY_CURRENT_BACKEND قدیمی برای والد به‌روزرسانی شد. در `ScopedSnapshotParentUsesOnlySelectedChildAndCurrentClass` تغییر Guardian یا Enrollment بازاعتبارسنجی را ناموفق می‌کند.
