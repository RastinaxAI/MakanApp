# راهنمای اتصال پیام‌رسان Web

این سند بر Controllerها و DTOهای Backend تکیه دارد. هیچ Frontend در این Task ساخته/تغییر داده نمی‌شود. Base URL را از کانفیگ همان محیط بگیرید؛ مقدار Live یا Credential در کد نمونه ثابت نکنید. `Authorization: Bearer <session-access-token>` همان Session Authentication موجود است؛ Service JWT سرویس‌های AI/Knowledge به پیام‌رسان ارتباطی ندارد.

## یافتن مخاطب

`POST /api/v1/people/resolve` با **دقیقاً یکی** از `username` یا `phoneNumber` کار می‌کند:

```json
{"username":null,"phoneNumber":"09123456789"}
```

پاسخ `isDiscoverable/profile` است. `false/null` علت خصوصی ناموجود/Block/Privacy را افشا نمی‌کند. این جست‌وجو دقیق و سراسری است و مشترک‌بودن مدرسه/سازمان/نقش یا آنلاین‌بودن لازم ندارد. ارقام فارسی/عربی و فرمت‌های معادل ایرانی از Normalizer حساب مرکزی عبور می‌کنند. کشور شمارهٔ خارجی باید صریح باشد. `GET /api/v1/people/search?q=...&page=1&pageSize=20` جست‌وجوی مجاز نام/نام کاربری است، نه API لیست کل شماره‌ها. `GET /api/v1/people/{userId}` نیز فقط پروفایل مجاز می‌دهد.

نمایش شماره با Discovery یکی نیست. پیش‌فرض Discovery برای حساب بدون Privacy صریح `Everyone` است و Privacy ذخیره‌شدهٔ موجود تغییر نمی‌کند؛ نمایش شماره پیش‌فرض `Nobody` است. `CanStartDirect` یک hint در لحظهٔ خواندن است؛ مجوز قطعی در Start و هر Send مجدداً ارزیابی می‌شود.

## مخاطبین و Conversation

ذخیرهٔ مخاطب اختیاری است: `POST /api/v1/contacts` با `contactUserId` و `savedName`؛ سپس GET همان مسیر برای فهرست حساب مرکزی. تغییر `PATCH /contacts/{contactUserId}` به `expectedVersion` نیاز دارد؛ 412 را Refetch کنید. حذف 204، تاریخچه را حذف نمی‌کند. مخاطبین User دیگری قابل خواندن/ویرایش نیستند. شرح دفترچهٔ خصوصی و چند دستگاه در `MOBILE_CONTACTS_INTEGRATION_FA.md` است؛ Web نیز همان APIهای موجود حساب را مصرف می‌کند.

شروع:

```http
POST /api/v1/conversations/direct
```

```json
{"targetUserId":"22222222-2222-4222-8222-222222222222","scope":"Personal"}
```

201 گفتگو را ساخته و 200 همان گفتگو را بازیابی کرده است؛ در هر دو حالت DTO `DirectConversationResult` شامل `conversationId`, `type`, `scope`, `organizationId`, `otherParticipant`, `createdAtUtc`, `alreadyExisted` است؛ `otherParticipant` شیء هویت امن با `userId`, `username`, `displayName`, `profilePhoto` است. **Scope معتبر Organization نیز برای شروع Direct تازه به Personal هدایت می‌شود**؛ برای این تصمیم Workspace را عوض نکنید. مقدار نامعتبر enum رد می‌شود. هیچ درخواست تأیید دوستی، مخاطب ذخیره‌شده، Enrollment یا اشتراک لازم نیست. Block، Privacy انتخابی و وضعیت حساب همچنان محدود می‌کنند.

Direct سازمانی تاریخی در همان Scope و ACL قبلی می‌ماند؛ شناسهٔ آن را با گفتگوی Personal جدید جایگزین یا تاریخچه‌ها را ادغام نکنید. این تغییر Group/Channel سازمانی را عمومی نمی‌کند.

## اولین پیام، تاریخچه و صندوق

```http
POST /api/v1/conversations/{conversationId}/messages
```

```json
{"clientMessageId":"33333333-3333-4333-8333-333333333333","text":"سلام"}
```

`ClientMessageId` برای Retry همان Payload ثابت است؛ تغییر محتوا با همان شناسه، `MESSAGE_IDEMPOTENCY_CONFLICT` می‌گیرد. `MessageReceiptResult` شناسه/Sequence/زمان معتبر سرور و Version دارد. گیرنده برای ذخیره‌شدن پیام نیازی به اتصال Hub ندارد. نتیجهٔ HTTP نامعلوم را با شناسهٔ جدید تکرار نکنید.

`GET /api/v1/conversations/{conversationId}/messages?beforeSequence=...&limit=...` صفحهٔ تاریخچه را می‌دهد. شناسه‌ها و ترتیب را با دادهٔ پاسخ سرور Merge کنید؛ پیام optimistic با Receipt reconcile شود. `GET /api/v1/conversations/{conversationId}/summary` برای Deep Link مجاز و Chat آرشیوشده است؛ مسیر مدیریتی `GET /conversations/{id}` برای Direct مناسب نیست.

صفحهٔ Home از `GET /api/v1/conversations/account?limit=30&cursor=...` استفاده کند؛ خروجی `items/nextCursor/hasMore` و ترتیب حساب مرکزی دارد. Cursor به حساب، نشست و فیلتر همان درخواست بسته است. کلاینت قدیمی `GET /api/v1/conversations` بدون Scope، نمای Workspace انتخابی را می‌بیند؛ برای نمای شخصی صریحاً `scope=Personal` بفرستد. این دو شکل پاسخ Array و Page را جابه‌جا نکنید.

## SignalR و Replay معتبر

مسیر Hub: `/hubs/messaging`، Authentication الزامی. روش‌های واقعی: `SubscribeConversation`, `UnsubscribeConversation`, `SetTyping`, `Heartbeat`, `SubscribePresence`, `UnsubscribePresence`. Hub متد ساخت/ارسال Message ندارد؛ پیام با HTTP ثبت و بعد از Commit/Outbox اعلان می‌شود.

نمونهٔ اتصال با پکیج سازگار `@microsoft/signalr`؛ سازگاری نسخهٔ واقعی Frontend باید توسط تیم Web تأیید شود:

```ts
const hub = new signalR.HubConnectionBuilder()
  .withUrl(`${api}/hubs/messaging`, {
    accessTokenFactory: () => session.accessToken,
    transport: signalR.HttpTransportType.LongPolling, withCredentials: false,
  })
  .withAutomaticReconnect().build();

hub.on('ClientInvalidated', event => {
  // event فقط hint است؛ EventId/StreamVersion را deduplicate و نمای مجاز را refetch کنید.
  scheduleAuthorizedAccountRefresh(event);
});
hub.on('ConversationChanged', event => {
  scheduleConversationDelta(event.conversationId);
});
hub.onreconnected(async () => { await catchUpWithExistingAuthorizedCursors(); });
await hub.start();
```

`accessTokenFactory` نباید Token را log کند. `SessionAuthenticationHandler` فعلی فقط Bearer header را می‌خواند و `access_token` در query را قبول نمی‌کند؛ بنابراین نمونهٔ مرورگر عمداً LongPolling است. WebSocket/SSE مرورگرِ متکی به query-token را فعال یا پذیرفته فرض نکنید. CORS بدون credentials حفظ می‌شود و پشتیبانی cookie affinity یا backplane از این نمونه نتیجه نمی‌شود. اتصال اولیه ناموفق را با سیاست backoff جدا مدیریت کنید؛ AutomaticReconnect به‌تنهایی صحت داده را تضمین نمی‌کند.

روال Snapshot بدون گم‌شدن اولین پیام:

1. به Hub حساب متصل شوید و `ClientInvalidated` را گوش دهید؛ بازبودن گفتگو شرط اعلان Inbox نیست.
2. از `GET /api/v1/realtime/account-inbox/changes` بدون Cursor، مرز شروع بگیرید.
3. Snapshot مجاز Inbox را بخوانید؛ برای هر گفتگوی باز History/Delta خودش را نگه دارید.
4. Replay از مرز مرحلهٔ ۲ تا `hasMore=false`؛ `retryAfterMilliseconds` احتمالی را رعایت کنید. نشانگر را فقط پس از اعمال موفق صفحه ذخیره کنید.
5. بعد از Reconnect، Replay همان نمای مجاز را ادامه دهید؛ در `409 REALTIME_RESYNC_REQUIRED`، Cursor تازه و Snapshot مجاز لازم است.

`/api/v1/realtime/changes` نمای scoped دیگری است؛ Cursor آن با `account-inbox/changes` مشترک نیست. `GET /api/v1/conversations/{conversationId}/changes?afterCursor=...&limit=...` رویدادهای مجاز همان گفتگو را می‌دهد. Account invalidation عمداً محتوای پیام یا شناسهٔ منبع خصوصی حمل نمی‌کند. رویدادهای تکراری یا Replay چندباره نباید Conversation، Message یا Unread تکراری بسازند؛ Counter و Preview نهایی را از Summary/Inbox سرور بگیرید.

## تحویل و خواندن

`POST /api/v1/conversations/{conversationId}/delivered` و `/read` بدنهٔ `{"upToMessageSequence":1}` می‌گیرند. Sequence بزرگ‌تر از دریافت واقعی را نفرستید. Cursorهای سرور monotonic هستند و Retry قدیمی نباید آن‌ها را عقب ببرد. پس از اعلان Read، نشست‌های دیگر Summary را Refetch کنند.

`GET /api/v1/conversations/{conversationId}/read-states`، `peerReadThroughSequence`, `visibility`, `version` می‌دهد. Hidden/NotSupported یا null را معادل «نخوانده» یا زمان دقیق نگیرید. این Task Scope تاریخی یا Privacy Receipt را حذف نمی‌کند.

## Typing / Presence

بعد از مجوز و `SubscribeConversation(id)`، `SetTyping(id, true/false)` hint گذرا می‌فرستد. `TypingChanged` شامل انقضاست و پیام پایدار یا SQL History نیست؛ با TTL پاک شود. Heartbeat از نشست جاری عبور می‌کند.

`GET /api/v1/people/{userId}/presence` یا SubscribePresence تابع Privacy است. پیش‌فرض Online/Last Seen = Contacts. داشتن Direct یا شناخت UserId به معنی نمایش Presence نیست. Hidden یک حالت معتبر Privacy است. زمان دقیق Last Seen فقط در پاسخ مجاز استفاده شود؛ فعالیت مقصد را از زمان دریافت eventهای مخفی استنتاج نکنید.

## فایل، Media Review و Error State

برای فایلِ Direct جدید، `POST /api/v1/files?workspaceScope=Personal` با multipart field `file` مصرف شود؛ حتی اگر Workspace فعلی سازمانی است. `FileAssetId` سازمانی به‌خاطر Direct سراسری مجاز نمی‌شود. فایل Ready صرفاً بایت آماده است؛ تأیید ایمنیِ ارسال نیست.

`422 MESSAGE_SAFETY_REVIEW_REQUIRED` با `safetyState=PendingReview`, `operationState=NotApplied`, `requiredAction=WAIT_FOR_MEDIA_REVIEW` برای مسیر Media Review باید Draft را نگه دارد. گیرنده هنوز حق دانلود ندارد. مالک `GET /api/v1/files/{fileId}/messaging-review` را مطابق نیاز می‌خواند؛ پس از Approved همان شناسهٔ عملیات و Payload را بدون Upload تکراری می‌فرستد. Rejected، Draft را ردشده نگه می‌دارد. Resolve عمومی پرونده، Approval رسانه محسوب نمی‌شود. خطای Safety unavailable را Retry موفق یا bypass نکنید. لینک دانلود از `GET /api/v1/files/{fileId}/content` با نشست جاری و no-store است.

401 نشست؛ 404 `DIRECT_RECIPIENT_NOT_AVAILABLE` یا `CONVERSATION_NOT_FOUND` پاسخ امنِ ناموجود/نامجاز است؛ علت خصوصی حدس نزنید. 409 تعارض عملیات/نسخه و 412 تعارض Privacy/Contact نیاز به Refetch دارد. 429 طبق Retry-After؛ 503 شکست موقت واقعی است. `code`, `traceId`, `correlationId` امن را برای پشتیبانی نگه دارید؛ Token، متن پیام، شماره و Header احراز هویت وارد گزارش نشوند.

Block: `POST /api/v1/messaging/blocks/{userId}`، لغو با DELETE همان مسیر، فهرست با GET `/api/v1/messaging/blocks`. Report با `POST /api/v1/conversations/{conversationId}/messages/{messageId}/reports` و DTO واقعی OpenAPI؛ Receipt مالک از `GET /api/v1/messaging/reports/{reportId}`. Block/Report به هیچ‌کس مجوز مرور چت دیگران نمی‌دهد.

## چک‌لیست تیم Web

Account Inbox، اولین پیام بدون refresh، چند نشست، قطع/وصل و Replay، Retry بدون پیام تکراری، Read sync، Privacy و Block در هر جهت، تماس بین سازمان‌های جدا، تاریخچهٔ سازمانی نامجاز، دریافت فایل Approved و نبود دانلود Pending را تست کنید. پذیرش واقعی مرورگر/سرور جایگزین تست محلی نیست؛ این Task بدون Deploy سرور انجام می‌شود.

## الزام HTTPS در Batch Discovery

`POST /api/v1/people/resolve-batch` فقط HTTPS است؛ HTTP مستقیم با `403 AUTH_FORBIDDEN` رد می‌شود، حتی اگر استثنای HTTP کلی میزبان روشن باشد. Origin API عمومی باید HTTPS معتبر داشته باشد. پشت IIS/Reverse Proxy، Forwarded Headers فقط از KnownProxies مصوب پذیرفته شوند؛ هدر ادعایی مرورگر جای TLS/اعتماد Proxy نیست. در خطا به HTTP fallback نکنید، TLS validation را خاموش نکنید و کش مخاطبین را مجوز نمایش تازه فرض نکنید. [کانفیگ محیط‌ها](../production/ENVIRONMENT_CONFIGURATION_FA.md).
