# اتصال مخاطبین موبایل به Backend

این راهنما قرارداد Backend است؛ کد Frontend یا پروژهٔ موبایل در این مرحله تغییر نمی‌کند. API با Session Bearer موجود فراخوانی می‌شود؛ Token، شماره‌ها، نام محلی مخاطب و بدنهٔ درخواست را در Console، telemetry یا گزارش خطا ثبت نکنید.

## مسئولیت‌ها و رضایت

موبایل Permission سیستم‌عامل را می‌گیرد و فقط دادهٔ لازم را ارسال می‌کند. Backend به دفترچهٔ گوشی دسترسی مستقیم ندارد. پیش از هر Sync و هنگام بازگشت برنامه به foreground، وضعیت Permission را دوباره بررسی کنید. لغو Permission باید ارسال Batch بعدی را متوقف و `SyncEnabled=false` را برای همان دستگاه ثبت کند؛ مجوز قبلی را به دستگاه/حساب دیگر تعمیم ندهید.

رضایت فعلی از API موجود ثبت می‌شود:

```http
PUT /api/v1/address-book/devices/consent
Authorization: Bearer <session-access-token>
Content-Type: application/json
```

```json
{"deviceId":"11111111-1111-4111-8111-111111111111","consentVersion":"contacts-v1","scope":"ContactsLimited","syncEnabled":true}
```

`DeviceId` شناسهٔ پایدار نصب برنامه است، نه شناسهٔ User یا مدرک Authorization. سرور آن را به مالک احراز هویت‌شده می‌بندد. پاسخ شامل `deviceId`, `consentVersion`, `scope`, `syncEnabled`, `grantedAtUtc`, `lastSourceRevision` است. تکرار رضایت یکسان، آن را بی‌دلیل تمدید نمی‌کند. تغییر/لغو و سپس اعطای دوبارهٔ رضایت، نشانگرهای قبلی را نامعتبر می‌کند.

## تطبیق Batch

```http
POST /api/v1/people/resolve-batch
Authorization: Bearer <session-access-token>
Content-Type: application/json
```

```json
{
  "deviceId":"11111111-1111-4111-8111-111111111111",
  "contacts":[
    {"clientContactId":"local-1","phoneNumbers":["09123456789","+989123456789"]},
    {"clientContactId":"local-2","phoneNumbers":["00447911123456","invalid"]}
  ]
}
```

قواعد واقعی: HTTPS الزامی، بدنه حداکثر ۶۴ KiB، هر درخواست ۱ تا ۱۰۰ مخاطب، هر مخاطب ۱ تا ۵ شماره، شناسهٔ محلی غیرخالی و یکتا تا ۱۰۰ نویسه، ورودی شماره تا ۸۰ نویسه. هر حساب در مجموع همهٔ دستگاه‌ها ۶ درخواست در دقیقه دارد؛ در 429 طبق `Retry-After` صبر کنید و loop سریع نسازید. برای دفترچهٔ بزرگ، Pageهای گوشی را صف‌بندی کنید و State عملیات را روی دستگاه نگه دارید. اگر مخاطب بیش از ۵ شماره دارد، به بخش‌هایی با `clientContactId`های موقتِ متفاوت تقسیم کنید؛ Backend شماره‌ای را خودسرانه حذف نمی‌کند.

پاسخ `PeopleBatchResolveResult` با ترتیب ورودی:

```json
{"results":[{"clientContactId":"local-1","matches":[{"userId":"22222222-2222-4222-8222-222222222222","username":"sample.account","displayName":"حساب نمونه","isSavedContact":false,"canStartDirect":true,"profilePhoto":null}],"invalidPhoneCount":0},{"clientContactId":"local-2","matches":[],"invalidPhoneCount":1}]}
```

داخل هر مخاطب، یک حساب فقط یک‌بار ظاهر می‌شود. یک شماره که در دو مخاطب گوشی تکرار شده می‌تواند زیر هر دو شناسهٔ محلی برگردد؛ UI برای فهرست حساب‌های ماکان با `UserId` Deduplicate کند. شماره‌های معادل در یک Query گروهی تطبیق می‌خورند. Backend مقدار خام شماره، نام گوشی، Bio یا اطلاعات سازمانی را در نتیجهٔ Batch بازنمی‌گرداند.

`Matches=[]` می‌تواند به معنی غیرعضو، Block، Privacy یا حساب نامعتبر باشد؛ دلیل خصوصی تفکیک نمی‌شود. آن را ادعای قطعی «این شخص عضو ماکان نیست» نمایش ندهید. شمارهٔ نامعتبر در `invalidPhoneCount` شمرده می‌شود و سایر شماره‌ها پردازش می‌شوند؛ Envelope نامعتبر کل درخواست را 400 می‌کند.

این عملیات فقط خواندنی است: User، Person، UserContact، AddressBookEntry، ارتباط سازمانی یا دعوت ایجاد نمی‌کند. شمارهٔ غیرعضو برای تطبیق آینده ذخیره نمی‌شود؛ در Sync بعدی، دستگاه شماره را دوباره می‌فرستد و حساب تازه‌ثبت‌شده شناسایی می‌شود. Retry، اثر نوشتن تکراری ندارد ولی از Rate Limit مصرف می‌کند.

## Normalization

فرمت‌های `09123456789`, `+989123456789`, `989123456789`, `00989123456789` یک شمارهٔ ایرانی‌اند. ارقام فارسی/عربی، whitespace و جداکننده‌های رایج مرکزی پروژه Normalize می‌شوند. برای شمارهٔ خارجی کد کشور باید صریح باشد، مثلاً `+447911123456` یا `00447911123456`؛ برای `079111123456` کشور حدس زده نمی‌شود. کلاینت می‌تواند برای کاهش ترافیک Deduplicate کند ولی تصمیم نهایی با Normalizer موجود حساب مرکزی است.

## ذخیرهٔ مخاطب ثبت‌نام‌شده

پس از انتخاب صریح کاربر:

- `POST /api/v1/contacts` با `contactUserId` و `savedName` اختیاری؛ 201 جدید، 200 موجود. زوج مالک/مخاطب Unique است و Retry همان مخاطب، رکورد دوم نمی‌سازد.
- `GET /api/v1/contacts?page=1&pageSize=20&q=...&favoritesOnly=false`؛ پاسخ `items/page/pageSize/hasMore`، سقف پیش‌فرض صفحه ۵۰ است و OpenAPI همان Options معتبر را منعکس می‌کند. مالک حساب روی Web و Mobile همان فهرست را می‌بیند.
- `PATCH /api/v1/contacts/{contactUserId}` با `savedName`, `isFavorite`, `expectedVersion`؛ نسخه از پاسخ قبلی. تعارض 412 → Refetch، تصمیم کاربر، سپس درخواست جدید؛ تغییرِ دستگاه دیگر را بی‌صدا overwrite نکنید.
- `DELETE /api/v1/contacts/{contactUserId}`؛ 204 و تکرارپذیر. Conversation و Message History حذف نمی‌شوند.

ذخیرهٔ مخاطب، مجوز Direct با Privacy=Contacts را به فرستنده اعطا نمی‌کند؛ دفترچهٔ خودِ مخاطب تعیین‌کننده است.

## دفترچهٔ خصوصی و چند دستگاه

دفترچهٔ رمزگذاری‌شدهٔ موجود از UserContact مستقل است؛ یک مدل جدید موازی ساخته نمی‌شود. اگر کاربر واقعاً ذخیرهٔ ابریِ شماره/نام محلی را انتخاب کرده، مسیر موجود را مصرف کنید:

```json
{"deviceId":"11111111-1111-4111-8111-111111111111","clientOperationId":"33333333-3333-4333-8333-333333333333","sourceRevision":1,"entries":[{"entryId":"44444444-4444-4444-8444-444444444444","kind":"Upsert","expectedServerVersion":null,"savedName":null,"phones":["+989123456789"],"nameOrigin":"Device","linkedAccountUserId":null}]}
```

`POST /api/v1/address-book/sync` حداکثر ۱۰۰ Entry می‌گیرد. `ClientOperationId` برای Retry همان Payload ثابت بماند؛ تغییر Payload با همان شناسه تعارض است. `SourceRevision` هر دستگاه افزایش یابد؛ پس از خطای شبکه ابتدا همان عملیات را Retry کنید. نتیجه شامل `items`, `nextCursor`, `serverVersion` است؛ `Items` ممکن است خطای جزئی داشته باشد.

`GET /api/v1/address-book/delta?deviceId=...&limit=100&cursor=...` با سقف ۲۰۰، `upserts/tombstones/nextCursor/serverVersion/hasMore` می‌دهد. برای Snapshot اولیه Cursor نفرستید؛ Cursor خروجی Sync از نسخهٔ پس از آن عملیات شروع می‌شود. Cursor را opaque و مختص حساب/دستگاه/رضایت نگه دارید. دستگاه دوم، Delta مختص خودش را می‌خواند. Tombstone مانع احیای رکورد حذف‌شده با نسخهٔ قدیمی می‌شود.

برای حذف ابری، Mutation `Delete` با `entryId` و `expectedServerVersion` بفرستید. لغو Permission خودکار به معنی پاک‌کردن دادهٔ ابریِ قبلاً ذخیره‌شده نیست؛ حذف ابری باید انتخاب صریح UI باشد. Tombstone و receipt مطابق مدل موجود حفظ می‌شوند؛ TTL حدسی اضافه نشده است. Account Link صرفاً Reference خصوصیِ صریح با `kind=LinkAccount` است؛ نه Consent سازمانی، نه Merge حساب، نه ذخیرهٔ UserContact و نه اعطای مجوز پیام.

## شروع گفتگو

پس از انتخاب Match، `POST /api/v1/conversations/direct` با `targetUserId` و `scope="Personal"`، سپس `POST /api/v1/conversations/{conversationId}/messages` با `clientMessageId` ثابت برای Retry و `text` ارسال کنید. نیاز به اشتراک، ذخیرهٔ مخاطب یا رابطهٔ آموزشی وجود ندارد. مرز Legacy در `GLOBAL_MESSAGING_BUSINESS_RULES_FA.md` است.

## خطا و State

401: نشست/توکن را با جریان موجود بازیابی کنید. 403 `ADDRESS_BOOK_CONSENT_REQUIRED`: Permission و رضایت همان دستگاه بازبینی شود؛ نتیجهٔ قدیمی نمایش داده نشود. 403 `AUTH_FORBIDDEN` روی HTTP: انتقال را به HTTPS معتبر اصلاح کنید. 400 `PEOPLE_RESOLVE_INVALID` یا `REQUEST_INVALID`: Envelope را اصلاح کنید. 413: Batch را کوچک کنید. 429: `Retry-After`. Cancellation/شبکه: نتیجهٔ موفق فرض نکنید. 404 مقصد ناموجود/نامجاز را conceal می‌کند؛ با آزمون شماره‌های بیشتر آن را دور نزنید. کدهای نهایی از OpenAPI/ProblemDetails مصرف شوند؛ متن فارسی خطا به‌تنهایی discriminator نیست.

## نمونهٔ Expo / React Native

نسخهٔ واقعی SDK تیم موبایل در این مخزن مشخص نیست. نمونهٔ زیر **صرفاً قرارداد API معتبر Expo SDK 55** است و ادعای تست روی اپ واقعی ندارد. در SDKهای جدید، API Contacts تغییر کرده؛ قبل از Copy/Paste با مستندات همان SDK تطبیق دهید. در React Native بدون Expo، نصب Expo Modules پیش‌نیاز مصرف این کتابخانه است؛ هیچ پکیجی در Frontend توسط این Task نصب نشده است.

```ts
import * as Contacts from 'expo-contacts'; // Expo SDK 55

async function collectOnePage(offset: number) {
  const permission = await Contacts.requestPermissionsAsync();
  if (!permission.granted) return { permission: false, rows: [], hasNextPage: false };
  const page = await Contacts.getContactsAsync({
    fields: [Contacts.Fields.PhoneNumbers], pageSize: 100, pageOffset: offset,
  });
  return { permission: true, rows: page.data, hasNextPage: page.hasNextPage };
}

async function matchBatch(api: string, accessToken: string, deviceId: string,
  contacts: { clientContactId: string; phoneNumbers: string[] }[], signal: AbortSignal) {
  if (!api.startsWith('https://')) throw new Error('HTTPS_REQUIRED');
  const permission = await Contacts.getPermissionsAsync();
  if (!permission.granted) throw new Error('CONTACT_PERMISSION_REQUIRED');
  const response = await fetch(`${api}/api/v1/people/resolve-batch`, {
    method: 'POST', signal,
    headers: { Authorization: `Bearer ${accessToken}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({ deviceId, contacts }),
  });
  if (response.status === 429) {
    const seconds = Number(response.headers.get('Retry-After') ?? '60');
    throw Object.assign(new Error('RETRY_LATER'), { seconds });
  }
  if (!response.ok) throw Object.assign(new Error('DISCOVERY_FAILED'), { problem: await response.json() });
  return response.json();
}
```

این دو تابع همهٔ چرخه نیستند: UI ابتدا رضایت Backend را ثبت کند؛ فقط شماره و شناسهٔ محلی را به Batchهای مجاز تبدیل کند، AbortController را در لغو Permission فعال کند، باقی Pageها را به صف Rate-Limited بدهد و نام/شماره/Token را log نکند. خطای Permission را با State خالی اشتباه نگیرید. منابع: [Expo SDK 55 Contacts](https://docs.expo.dev/versions/v55.0.0/sdk/contacts/) و [راهنمای مهاجرت Contacts](https://docs.expo.dev/guides/sdk-libraries-migration/contacts/).
