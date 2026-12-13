# قرارداد مجوز آموزشی مقید به یک درخواست

در یک authority، principal، kind، relations، allowed_publications و publications یک کل غیرقابل تفکیک‌اند. نقش عمومی و شناسهٔ تنها کفایت ندارند. AI باید فقط پس از اعتبارسنجی peer و زمان، مجوز درخواست را به binding همان exchange متصل کند. فهرست‌ها نباید بین دو درخواست یا دو فرزند با هم جمع شوند.

|relations یا grant|شرط ضروری Backend|نمای پیشنهادی AI|
|---|---|---|
|teacher_assignment|Teacher با عضویت مدرس در TeacherAssignment فعال و پایان‌نیافتهٔ همان کلاس و سازمان|class_grants فقط TeacherAssignment با کلید کلاس انتخاب‌شده|
|student_enrollment|Student و OrganizationPerson فعال، Enrollment جاری همان دانش‌آموز در آن کلاس|StudentEnrollment با student_id همان شخص|
|parent_child|GuardianRelation فعال، شروع‌شده، بدون پایان بین حساب والد و همان فرزندِ سازمان|یک child_grant برای همان selected_child_id|
|parent_selected_class|همراه ردیف قبل، همان فرزند در همان کلاس فعال، با ثبت‌نام معتبر|ChildEnrollment فقط زیر همان child_grant و student_id برابر child_id|
|manager_class|Manager فعال، کلاس فعال همان سازمان و اعتبارسنجی بافت توسط resolver|ManagerScope برای همان کلاس با teacher_id تهی|
|private_ownership|Personal با PrivateKind متناظر، OwnerUserId برابر actor، PrivateOrganizationId و PrivateMembershipId برابر principal و PrivateLearnerId مطابق StudentId|TeacherPrivate فقط مالک حساب و membership مدرس. StudentPersonal فقط مالک حساب و شناسهٔ دانش‌آموز. در هر دو تنها همین نوع مجاز است.|
|allowed_publications|آرایهٔ مرتب زوج source_id و published_version، انطباق یک‌به‌یک با تمام publications خوانده‌شده|allowed_publication_ids از همین زوج‌ها ساخته می‌شود. هیچ مجوز ضمنی برای نسخه‌های زنجیره وجود ندارد.|

برای هر منبع وضعیت Active، انتشار فعلی، زنجیرهٔ معتبر و FileValidated ضروری‌اند. در موارد خصوصی، داشتن ClassId در principal نباید به class_grant یا انتشار کلاسی تبدیل شود. class_id در metadata خصوصی خالی است. نبود نوع یا هویت آموزشی خصوصی، حساب یا عضویت جایگزین و private متعلق به فرد دیگر رد می‌شود. مدل ابتدای STEP 5 برای مثال، school را برابر organization می‌گذاشت. این مقدار در نسخهٔ جدید حذف و با null صریح جایگزین شده است.

`Fixtures/validate.py` در `to_adapter` نگاشت مصنوعی به AuthorizedLearningSourceContextV1 را نشان می‌دهد. آن را فقط پس از تصمیم معتبر استفاده کنید. در هیچ مرحله‌ای JSON ورودی یا یک شناسهٔ نقش به‌تنهایی دسترسی ایجاد نمی‌کند.
