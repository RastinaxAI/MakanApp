# نگاشت هویت و نشست

`AssistantContextResolver.ReadAsync` با نشست و حساب احرازشده انتخاب جاری را می‌خواند. `EfScopedLearningSourceStore.ReadAsync` در همان تراکنش، فعال بودن حساب و سازمان، زمان‌های انقضا، عدم لغو نشست، عضویت و نقش جاری را از SQL Server کنترل می‌کند. مسیر جدید هیچ principal ارسالی از مرورگر نمی‌پذیرد. `ScopedWireContract.Map` ورودی خود را از `ScopedSourceSnapshot` معتبر می‌گیرد.

|دادهٔ Backend|فیلد wire در authority.principal|معنا و مرز|
|---|---|---|
|UserId|actor_user_id|حساب واقعی سمت سرور. با کاربر بارگذار یکسان فرض نمی‌شود.|
|SessionId|ارسال نمی‌شود|محلی و مقید به principal، درخواست، انتخاب و سه مرحلهٔ بازبینی. ارتباط اجرای شبکه با correlation_id تصادفی است. session_ref در Fixture فقط دادهٔ آزمون است.|
|OrganizationId|organization_id|شناسهٔ اجباری سازمان فعال با تطبیق دقیق تمام روابط.|
|MembershipId|membership_id|عضویت جاری همان حساب در همان سازمان.|
|Role|effective_role|فقط Teacher، Student، Parent یا Manager طبق RoleAssignment معتبر.|
|OrganizationPersonId|organization_person_id|برای Student همان شناسهٔ یادگیرنده؛ برای سایر نقش‌ها null. شناسهٔ شخص جهانی یا فرزند به‌جای شخص بازیگر قرار نگیرد.|
|TeacherId|teacher_id|فقط Teacher و برابر membership_id همان مدرس است. TeacherAssignment به همین کلید وصل می‌شود.|
|StudentId|student_id|فقط Student با `GetActiveLearnerOrganizationPersonIdAsync`. شناسهٔ حساب یا enrollment نیست.|
|SelectedChildId|selected_child_id|فقط Parent با SubjectOrganizationPersonId انتخاب‌شده و اثبات رابطه.|
|ClassId|selected_class_id|در ClassShared اجباری. در خصوصی، کلاس انتخابی معتبر می‌تواند برای حفظ بافت حاضر باشد، ولی انتشار خصوصی کلاس ندارد و مجوز کلاس صادر نمی‌شود.|
|SchoolId|school_id|کلید حاضر با مقدار null. هیچ school مستقل یا معنای wildcard ندارد.|

## تصمیم پیشنهادی برای پذیرش AI

`Organization.cs` ریشهٔ سازمان، `EfPlatformOperationsStore.SchoolProvisioning.cs` دارای request.OrganizationId و `EducationalSource.cs` دارای OrganizationId و ClassId هستند. در Domain برای پروندهٔ آموزشگاه هیچ کلید مستقل SchoolId قابل استنادی وجود ندارد. این شاهد برای یکسان دانستن فضای کلید دو سرویس کافی نیست.

در پروفایل scoped-v1، AI باید ClassGrantV1.school_id و بررسی‌های _scope برای انتشار و قطعهٔ ClassShared را با school_id=null و organization_id الزامی بپذیرد. دو طرف null را فقط با null مقایسه کنند. school غیر null، سازمان نامطابق یا نبود سازمان رد شود. این تغییر محدود به آداپتر این نسخه است. مدل‌های دیگر با school اجباری نباید سراسری شل شوند. بدون پذیرش این نگاشت اجرای مشترک بسته می‌ماند.

شناسه‌ها و مجوزها فقط در مرز مورد اعتماد AI استفاده می‌شوند. اطلاعات نشست، فهرست مجوزها، هویت حساب و هش‌های داخلی به مدل تولیدکننده داده نشوند. فقط سؤال و حداقل متنِ مجازِ لازم برای پاسخ قابل استفاده است.
