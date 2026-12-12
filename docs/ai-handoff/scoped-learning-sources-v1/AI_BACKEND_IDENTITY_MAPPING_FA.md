# هویت، زمینه و شناسه‌ها

|نیاز Runtime|مرجع واقعی در Backend|نوع و محدودیت|
|---|---|---|
|actor_user_id|AuthenticatedSession.GetUserId به‌همراه GetSessionId و context همان نشست|User.Id از نوع Guid، در actor خروجی با قالب D؛ selector کاربر جای هویت معتبر را نمی‌گیرد|
|actor_role|نقش مؤثر انتخاب دستیار پس از تأیید عضویت و RoleAssignment|نقش در سازمان وابسته به context است. Personal یک دانش‌آموز فرضی نیست|
|actor_teacher_id|TeacherAssignment.TeacherMembershipId با Membership متعلق به همان حساب، سازمان و کلاس فعال|یک Guid برای عضویت سازمانی؛ معادل مستقل TeacherId در wire مشاهده نشد. استفاده از membership به‌عنوان domain teacher key نیازمند توافق Adapter است|
|actor_student_id|User.PersonId → OrganizationPerson فعال در همان org → Enrollment.LearnerOrganizationPersonId|Guid شناسهٔ شخص سازمانیِ دانش‌آموز. برای actor والد، دانش‌آموز موضوع درخواست است؛ actor_student_id والد ساخته نمی‌شود|
|organization_id و school_id|AI scope فعلی در مسیر سازمانی برای هر دو جایگاه از OrganizationId معتبر استفاده می‌کند|فقط در مسیر سازمانی فعلی؛ مدرسهٔ مستقل دوم در این مسیر وجود ندارد. Personal این دو شناسه را ایجاد نمی‌کند|
|selected_class_id|AssistantContextResolver و EfAiScopeStore؛ کلاس در همان org و رابطهٔ همان نقش|Guid اختیاری؛ باید واقعاً انتخاب و تأیید شود. عضویت عمومی org جای انتساب یا ثبت‌نام نیست|
|selected_child_id|SubjectOrganizationPersonId فرزند معتبر، GuardianAccessContextResolver، رابطهٔ جاری و enrollment همان فرزند|Guid اختیاری؛ شناسهٔ کاربری والد، MembershipId یا PersonId جهانی جایگزین آن نمی‌شود|
|allowed_class_ids / authorized_child_ids|از Class/Membership/Assignment/Enrollment و GuardianRelation جاری قابل محاسبه است|در wire موجود فهرست همهٔ مجوزها تحویل نمی‌شود. کمینهٔ همان انتخاب لازم است|
|allowed_publication_ids / allowed_source_types|سیاست خواندن و manifest دقیق source/version ورودی ایمن هستند|PublicationId مستقل و grant snapshot تحویل نمی‌شوند؛ از role یا نام کلاس تولید نشوند|

کلاینت با PUT دستیار یک `SelectAssistantContextCommand` می‌فرستد؛ برای تغییر انتخاب قبلی نسخهٔ جاری نیز کنترل می‌شود. ارسال Chat پس از آن با نشست واحد انجام می‌شود. Preflight ویژهٔ Chat selector مستقل کلاس/تکلیف نمی‌پذیرد. افزودن ClassId به بدنهٔ عمومی Chat لازم نیست. Workspace مدرسه و منوی نمایش مرجع ACL نیستند. هیچ تضمینی دربارهٔ رد تمام propertyهای JSON ناشناخته داده نمی‌شود؛ تصمیم مؤثر هیچ‌گاه از آن‌ها اخذ نمی‌شود.

مرجع بررسی [قرارداد ورودی](../../../MakanApp.Application/Ai/AiChatContracts.cs)، [دامنهٔ شناسه‌های مدرسه](../../../MakanApp.Infrastructure/Ai/EfAiScopeStore.cs) و [زمینهٔ Guardian](../../../MakanApp.Application/Guardian/GuardianAccessContextResolver.cs).


### قیود مدل داخلی تیم AI

در AuthorizedLearningSourceContextV1 فیلدهای actor_user_id، actor_role و data_as_of_utc الزامی‌اند. teacher/student، org/school و انتخاب‌ها nullable هستند. allowed_class_ids، allowed_publication_ids، allowed_source_types، authorized_child_ids، class_grants و child_grants به‌صورت خالی شروع می‌شوند؛ allowlist تکراری یا انتخاب خارج از آن مجاز نیست. سقف نوع منبع ۵، شناسه‌ها و class grants ۵۰۰ و child grants ۱۰۰ است. organization_shared_enabled و general_knowledge_allowed پیش‌فرض false و official references خالی است. این مقدارها برای wire تازه تصویب نشده‌اند.

ClassGrantV1 برای یک class/org/school معتبر و relationship صریح است؛ در Enrollment مقدار student_id لازم است و در TeacherAssignment/ManagerScope نباید داده شود. ChildSourceGrantV1 فعال تنها ChildEnrollment همان child_id را می‌پذیرد. حداکثر دسترسی از جدول [ماتریس](AI_SOURCE_ACCESS_MATRIX_FA.md) تعیین می‌شود. در source خصوصی هر دو تطابق لازم‌اند: actor_user_id با asset.owner_user_id و شناسهٔ نقش با owner_teacher_id یا owner_student_id.

در مدل AI، Identifier متن ۱ تا ۱۲۸ کاراکتر است؛ جداساز مسیر/کنترل ممنوع، UUID الزام مدل نیست. شناسه‌های Guid در کد Backend قالب خاص خود را دارند. زمان آگاه با offset صفر، digest هگز کوچک ۶۴ کاراکتری، مدل frozen/strict با extra=forbid و aliasهای camelCase قرارداد داخلی تیم AI هستند. capsule در process و پس از احراز، از bind_backend_source_context ساخته می‌شود؛ seal و registry ابزار احراز شبکه نیستند.
