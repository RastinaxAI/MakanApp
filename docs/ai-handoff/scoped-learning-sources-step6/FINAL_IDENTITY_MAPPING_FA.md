# نگاشت نهایی هویت در Backend

|فیلد|مرجع واقعی|شرط مصرف|
|---|---|---|
|actor_user_id و نشست|User.Id، UserSession.Id|همان حساب، نشست فعال و منقضی‌نشده، حساب فعال|
|organization_id و عضویت|Organization.Id، Membership.Id|سازمان فعال، عضویت و RoleAssignment جاری همان حساب در همان سازمان|
|actor_role|نقش مؤثر انتخاب دستیار|انتخاب از PUT موجود خوانده و دوباره در سرور اعتبارسنجی می‌شود|
|هویت Teacher|Membership.Id همان مدرس|برای ClassShared و کلاس انتخاب‌شده، TeacherAssignment فعال همان کلاس نیز بررسی می‌شود|
|actor_student_id|OrganizationPerson.Id فعال برای Person حساب دانش‌آموز در همان سازمان|برای کلاس، Enrollment جاری همان شناسه لازم است|
|selected_child_id|SubjectOrganizationPersonId انتخاب دستیار|فقط Parent با GuardianRelation جاری همان فرزند و Enrollment همان کلاس|
|مالک خصوصی آموزشی|OwnerUserId و PrivateOrganizationId، PrivateMembershipId، برای دانش‌آموز PrivateLearnerId|هر سه مؤلفه از بافت معتبر ثبت یا بازخوانی می‌شوند. API برای مالک یا شناسهٔ نقش آموزشی ورودی دلخواه ندارد|
|بارگذار فایل|FileAsset.UploadedByUserId و UploadedByRole|نقش مربوط به زمان Upload در زمینهٔ سازمانی است. فایل شخصی می‌تواند بعداً برای منبع خصوصی آموزشی صریح استفاده شود و نقش بارگذاری آن همچنان null بماند|

تغییر عضویت به یک عضویت تازه یا تغییر نقش، مالک ثبت‌شدهٔ منبع آموزشی را بازنویسی نمی‌کند. شناسهٔ دانش‌آموز با شناسهٔ فرزند والد جدا نگهداری می‌شود. هیچ یک از این فیلدها به‌تنهایی credential نیست.

قرارداد آداپتر باید به‌صراحت بپذیرد که کلید Teacher در Backend همان عضویت سازمانی است. school_id مستقل از OrganizationId از این سرویس استخراج نمی‌شود. مجوزها به همان زمینه و پین‌های درخواست محدودند؛ فهرست تمام کلاس‌ها یا فرزندان تولید نمی‌شود.
