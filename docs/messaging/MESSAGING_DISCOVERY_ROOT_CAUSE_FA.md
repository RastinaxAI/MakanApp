# علت‌یابی People Discovery و مرز اطمینان

## نتیجهٔ قابل اثبات

در Source مبنا، Search فقط Trim ورودی داشت و NormalizedUsername/DisplayName را می‌جست. `@username` با username ذخیره‌شده match نمی‌شد. همچنین `DisplayName ?? FirstName + LastName` در صورت داشتن DisplayName متفاوت، نام/نام خانوادگی پروفایل را از predicate کنار می‌گذاشت. تطبیق نویسه‌های عربی/فارسی و نیم‌فاصله نیز قرارداد یکسان‌سازی صریح نداشت.

fixture مستقل، predicate قبلی را روی SQL ایزوله اجرا و حذف حساب واجد شرایط را ثابت می‌کند؛ همان حساب از HTTP جدید با @، نام فارسی، نام خانوادگی، اختلاف ی/ک، فاصله و نیم‌فاصله پیدا می‌شود و Direct می‌سازد. این اثبات محلی است. درخواست/هویت/نسخهٔ مستقر رخداد اصلی ارائه نشده و علت نهایی Runtime مقصد UNKNOWN است؛ نبودن نتیجه بر اثر Privacy را خرابی Query اعلام نمی‌کنیم.

## اصلاح محدود

`MessagingPeopleSearch.Normalize` در Application، Trim، حذف یک @ آغازین، یکسان‌سازی ي/ی و ك/ک، تبدیل ZWNJ به فاصله و جمع‌کردن whitespace ورودی را انجام می‌دهد. Search در Infrastructure با همان دو نویسه و ZWNJ در SQL تطبیق می‌دهد و نام/نام خانوادگی پروفایل را هم مستقل از DisplayName می‌جوید. حد طول پیش‌فرض ورودی normalize‌شده ۲ تا ۱۰۰ نویسه و سقف pageSize پیش‌فرض ۵۰ است؛ تنظیم موجود محیط می‌تواند حد واقعی را تعیین کند. همهٔ کاربران به حافظه منتقل نمی‌شوند؛ paging و ترتیب NormalizedUsername/UserId حفظ‌اند.

`Resolve` username از همین normalization استفاده می‌کند ولی همچنان exact است. Phone Resolve فقط شمارهٔ کامل و دقیق با normalizer موجود است؛ جست‌وجوی partial یا انبوه شماره اضافه نشده است. نتایج Search شماره را نمایش نمی‌دهند و discovery/visibility تلفن مستقل‌اند.

## شروطی که عمداً حفظ شده‌اند

| وضعیت | نتیجهٔ مورد انتظار |
|---|---|
| حساب فعال با Person، username و پروفایل کامل | امکان جست‌وجو با رعایت سیاست |
| خود درخواست‌کننده در Search | حذف از فهرست عمومی |
| Block در هر جهت / حساب معلق / پروفایل ناقص | پنهان‌سازی یا رد طبق contract موجود |
| شمارهٔ غیرقابل‌کشف | IsDiscoverable=false؛ نشانهٔ خرابی Query نیست |
| شمارهٔ قابل‌کشف ولی خصوصی | شماره در Profile افشا نمی‌شود |
| Person یا OrganizationPerson بدون User | حساب پیام‌رسان ایجاد نمی‌شود؛ شناسهٔ پرونده UserId نیست |
| Person متصل به حساب | نتیجه UserId واقعی است، نه OrganizationPersonId |
| تغییر Workspace / نبود اشتراک / سن تأییدنشده | به‌تنهایی gate پیام‌رسان شخصی نیست |

PrivacyAudience، Block، AccountStatus، Rate Limiting و مجوز Direct تغییر نکرده‌اند. تغییر normalization مجوز ارسال یا مشاهدهٔ چت ایجاد نمی‌کند. School Manager و Platform Admin حق مرور عمومی Direct خصوصی ندارند.

## API و خطا

GET `/api/v1/people/search?q=...&page=1&pageSize=20`؛ POST `/api/v1/people/resolve` با دقیقاً یکی از username/phoneNumber؛ GET `/api/v1/people/{userId}`؛ Contacts و Direct مسیرهای موجودند. input نامعتبر با PEOPLE_SEARCH_INVALID / PEOPLE_RESOLVE_INVALID و source پنهان طبق contract موجود پاسخ می‌گیرد. علت داخلی نباید با نمایش نام، تلفن یا شناسهٔ هدف در log افشا شود.

پذیرش D01–D18 و M01–M60 در [ماتریس Messenger](MESSAGING_COMPREHENSIVE_ACCEPTANCE_FA.md) به تست واقعی وصل می‌شود. Browser Acceptance به‌دلیل نبود Frontend مجاز در این workspace، BLOCKED است. هیچ UI، production data یا تنظیم MeliPayamak تغییر نکرده است.
