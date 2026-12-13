# قرارداد آماده‌سازی آموزشگاه

پس از ثبت تصمیم `Approved` و تأیید مدیر اولیه، ادمین واجد مجوز آماده‌سازی را شروع می‌کند. در نسخهٔ رایگان، متقاضی دکمهٔ پرداخت نمی‌بیند.

| مخاطب | درخواست | پاسخ و اقدام |
| --- | --- | --- |
| متقاضی | `GET /api/v1/school-applications/{id}` | پروندهٔ خود را می‌بیند. پس از تأیید، `AwaitProvisioning` نمایش داده می‌شود. |
| ادمین | `GET /api/admin/v1/school-applications/{id}` | به `platform.school_applications.read` نیاز دارد. مدیر نهایی، نسخه و پیشرفت را بررسی کند. |
| ادمین | `POST /api/admin/v1/school-applications/{id}/initial-manager/confirm` | برای پروندهٔ تأییدشدهٔ قدیمی که مدیر نهایی ندارد. انتخاب قبلاً تأییدشده ثابت است. |
| ادمین | `POST /api/admin/v1/school-applications/{id}/provisioning/retry` | شروع یا بازیابی همان درخواست. پاسخ `200 SchoolApplicationResult` پس از ثبت تراکنش برمی‌گردد. نتیجهٔ Worker را با GET پیگیری کنید. |
| مدیر دعوت‌شده | `POST /api/v1/invitations/{id}/accept` | پذیرش صریح دعوت توسط حساب مقصد، عضویت و نقش Manager را برقرار می‌کند. |

هر دو عملیات مدیریتی POST به نشست فعال و سه permission یعنی `platform.school_applications.read`، `platform.school_applications.review` و `platform.provisioning.manage` نیاز دارند. برای تکمیل مدیر، `SchoolInitialManagerCommand` شامل `initialManagerUserId`، `clientOperationId`، `expectedVersion` و `reason` است.

## درخواست و پاسخ بازیابی

در `SchoolProvisioningRetryCommand`، فیلد `clientOperationId` یک GUID غیرخالی، `expectedVersion` آخرین `version` پرونده و `reason` توضیحی بین ۱ تا ۵۰۰ نویسه است. Retry پس از قطع اتصال باید همان شناسه، نسخه و محتوا را با همان حساب بفرستد. پاسخ شامل وضعیت *فعلی* پرونده است. برای یک عملیات جدید ابتدا آخرین نسخه را بخوانید.

| وضعیت | معنی برای کلاینت |
| --- | --- |
| `status=Approved` | تصمیم بررسی نهایی ثبت شده است. `finalInitialManagerUserId` و زمان تأیید، انتخاب مدیر را مشخص می‌کنند. |
| `progress.commercialState=NotRequired` | خرید، quote و سفارش از جریان کار حذف می‌شوند. |
| `progress.provisioningState=NotStarted` | ادمین واجد مجوز می‌تواند درخواست را شروع کند. |
| `Requested / OrganizationCreated / ManagerInvitationCreated` | کار مرحله‌ای جاری است. دسترسی به مدرسه پس از پذیرش دعوت برقرار می‌شود. |
| `NeedsAttention` | `failureCode` و وضعیت فعلی را بخوانید. پس از رفع علت، همان intent با عملیات جدید ادامه پیدا می‌کند. |
| `AwaitPaymentReconciliation` | فقط این پرونده یک تلاش بانکی حل‌نشده دارد. وضعیت همان تراکنش باید تعیین تکلیف شود. |
| `Completed` و `nextAction=Ready` | ساخت سازمان و ثبت دعوت معتبر کامل شده‌اند. وضعیت پذیرش را از مسیر Invitations و Workspaces بگیرید. |

شناسه‌های `progress.provisioningRequestId`، `organizationId` و `managerInvitationId` برای پیگیری پایدارند. در پروندهٔ رایگان `subscriptionId` و `planVersionId` تهی هستند.

## خطاهای قابل اقدام

- `400 SCHOOL_APPLICATION_INITIAL_MANAGER_INVALID` به انتخاب مدیر غیرفعال یا فاقد پروفایل کامل مربوط می‌شود. `SCHOOL_APPLICATION_SUBMISSION_INCOMPLETE` یعنی داده یا مدارک لازم برای ساخت سازمان کامل نیستند.
- `401` برای نشست نامعتبر، `403` برای کمبود مجوز و `404 SCHOOL_APPLICATION_NOT_FOUND` برای پروندهٔ خارج از دید برمی‌گردد.
- `409 SCHOOL_APPLICATION_CONFLICT` می‌تواند از نسخهٔ قدیمی، وضعیت نامناسب یا استفادهٔ دوباره از شناسه با محتوای متفاوت ناشی شود. ابتدا پرونده را بخوانید.
- `409 SCHOOL_APPLICATION_PAYMENT_RECONCILIATION_REQUIRED` شروع مسیر موازی را تا تعیین تکلیف تلاش بانکی قبلی متوقف می‌کند. برداشت مجدد لازم نیست.
- در `429` کلاینت باید محدودیت نرخ و در صورت ارائه، `Retry-After` را رعایت کند و شناسهٔ عملیات را حفظ کند.
- اگر پرداخت قبلاً تأیید شده باشد، همان سفارش، پرداخت و قرارداد قابل پیگیری و بازیابی‌اند. در حالت تجاری، شرط پرداخت همچنان در مسیر تأسیس اعمال می‌شود.
