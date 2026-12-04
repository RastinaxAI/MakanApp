# وضعیت جاری Messenger: P0، P1، P2 و مرز P3

> تصمیم جاری 2026-12-04: Direct تازه فقط Personal سراسری است، مستقل از Workspace/نقش/مدرسه/سازمان/کلاس/اشتراک/مخاطب/آنلاین‌بودن گیرنده؛ تاریخچهٔ Direct سازمانی قبلی و ACL جاری آن تبدیل یا عمومی نمی‌شوند. Discovery شماره فقط exact و تابع Privacy صریح و Block است؛ در نبود تنظیم صریح، پیش‌فرض Discovery برابر Everyone است، نه نمایش شماره یا Presence. Batch خواندنی دارای رضایت همان دستگاه از `/api/v1/people/resolve-batch`، بدون ذخیرهٔ شماره‌های نامنطبق، دفترچهٔ موازی یا رابطهٔ آموزشی جدید است. [قواعد سراسری](GLOBAL_MESSAGING_BUSINESS_RULES_FA.md)، [Mobile](MOBILE_CONTACTS_INTEGRATION_FA.md) و [Web](WEB_MESSAGING_INTEGRATION_FA.md) قرارداد جدید را مشخص می‌کنند. این تصمیم، ACL سایر ماژول‌ها، Media Review یا Deferredهای جاری را تغییر نمی‌دهد.

بازبینی `2026-12-01` از `source@097136f8ee69281909b6bf4f7728ae657f98548d`.

افزودهٔ تثبیت جاری: normalization جست‌وجوی @ و فارسی/عربی و نام مستقل از DisplayName با SQL scoped اصلاح شد؛ حساب Suspended/Incomplete و Block قبل paging حذف می‌شوند. [علت محلی و مرز Runtime](MESSAGING_DISCOVERY_ROOT_CAUSE_FA.md) و [پذیرش D18/M60، شش flow و raceهای مستقل](MESSAGING_COMPREHENSIVE_ACCEPTANCE_FA.md). MediaReview، Outbox، History و Realtime موجود reuse شدند؛ Provider/Safety/OTP تغییری نکردند. مرورگر و سرور پذیرفته نشده‌اند؛ Publish هر دو محیط BLOCKED_CONFIGURATION است.

Home از صندوق account-wide، History با ACL جاری خود گفتگو و Replay صندوق مستقل از scoped replay است. سن gate عمومی نیست؛ Privacy/Block/Safety و پروفایل معتبر لازم‌اند. [قرارداد History](../product-v6/MESSENGER_HISTORY_FRONTEND_HANDOFF_FA.md).

MediaReview اکنون با Provider ترکیبی متن/Manual و تصمیم اثرانگشت‌دار در Moderation موجود است؛ Ready تأیید Safety نیست. مالک وضعیت messaging-review و کارشناس Claim/Evidence/MediaApproved/MediaRejected را مصرف می‌کنند؛ Approval خود پیام نمی‌فرستد و Pending/Rejected تحویل ندارد. [قرارداد جاری](MEDIA_SAFETY_REVIEW_FRONTEND_HANDOFF_FA.md). محدودیت نبود workflow انسانی در گزارش‌های قدیمی superseded است.

> سیاست جاری عمومی `2026-11-01`: [پیاده‌سازی](../product/MESSAGING_POLICY_20261101_IMPLEMENTATION_FA.md) و [Handoff](../product/MESSAGING_POLICY_20261101_FRONTEND_HANDOFF_FA.md). منع سنیِ عمومی گزارش‌های P0/P1/P2 تاریخی/superseded است؛ Safety/Privacy/Block و مجوز واقعی منبع باقی‌اند. AccountInbox/Replay، capability رسمی، دعوت اولیهٔ هفت‌روزه، Photo و Receipt افزوده‌اند. مقدار هفت روز در `ConversationInvitation.DefaultInitialLifetime` است و retry همان عملیات مهلت را تمدید نمی‌کند. این تغییر شاهد اجرای Media/P3، Push واقعی یا پذیرش سرور نیست.

افزودهٔ جاری `2026-10-30` / `main@e11d4ec`: replay حساب با GET /api/v1/realtime/changes و ClientInvalidated، ContextRevision، bootstrap پیش از Snapshot و resync/backoff موجودند. مجوز read فعلی، نه گروه قدیمی Hub، مخاطب را تعیین می‌کند. Direct/Saved از summary خوانده می‌شود. [Handoff جاری](../product/MESSAGING_REALTIME_FRONTEND_HANDOFF_FA.md) و [قرارداد Event](../product/REALTIME_EVENT_CONTRACT_FA.md).

MediaReview مستقل از سن در Moderation موجود پیاده شده است. PendingReview دارای WAIT_FOR_MEDIA_REVIEW و Rejected دارای MEDIA_REJECTED_KEEP_DRAFT است؛ NotApplied و retryable=false و بدون اثر تازهٔ Message/Binding/Delivery. پس از Approval، ارسال مجدد صریح همان intent با ACL و Safety caption بررسی می‌شود؛ ReviewRequired متن همچنان KEEP_DRAFT_NO_AUTO_RETRY دارد. پیوست آموزشی مجوز ارسال پیام نمی‌سازد. [قرارداد جاری](MEDIA_SAFETY_REVIEW_FRONTEND_HANDOFF_FA.md).

بازبینی جاری `2026-10-30` / `main@e11d4ec`: Personal Messaging بدون نقش مدرسه و با guardهای پروفایل/Privacy/Block و مجوز منبع موجود است. Profile ناقص فقط ReadExistingConversations در hint می‌گیرد؛ role loss حساب/عکس/گفتگوی شخصی را حذف نمی‌کند. profilePhoto در هویت امن افزایشی است و مجوز Send/Discovery نمی‌سازد. MFA حذف شده، ولی permission و نشست جاری عملیات ایمنی همچنان بررسی می‌شوند. [جریان شخصی](../product/PROFILE_AND_PERSONAL_MESSAGING_IMPLEMENTATION_FA.md) و [عکس/دانلود](../product/PROFILE_PHOTO_IMPLEMENTATION_FA.md).

این بخش وضعیت کد ثبت‌شده تا `main@701cba0` در `2026-10-29` است. جدول‌های MISSING ابتدای ممیزی P2 و تعویق اولیه Checklist تاریخچهٔ شروع همان مرحله‌اند؛ وضعیت نهایی از [تحویل P2](MESSENGER_P2_FRONTEND_HANDOFF.md) و [ممیزی نهایی](MESSENGER_P2_DELIVERY_AUDIT.md) خوانده شود. پذیرش محلی Backend با deployment یا دریافت Push روی دستگاه یکی نیست.

افزودهٔ بازبینی: Outbox/realtime/scheduled/notification از fencing/repair محدود و completion budget استفاده می‌کنند؛ Push خارجی exactly-once نیست و Delta مرجع پیام است. query Block زوج فعال را با index یکتای موجود seek می‌کند؛ تست‌های ۴/۸/۱۲ درخواست موازی در [گزارش انتشار](../production/BACKEND_RELEASE_READINESS_FA.md) آمده‌اند. سیاست privacy حفظ شده؛ قرارداد افزایشی replay و Safety در ابتدای همین سند آمده است؛ [worker recovery](../operations/WORKER_RELIABILITY_AND_RECOVERY.md).

| حوزه | وضعیت جاری و مرجع |
|---|---|
| سن و شروع ارتباط | Profile لازم و Privacy/Block/Safety و مجوز جاری منبع بررسی می‌شوند؛ طبق سیاست مصوب 2026-11-01، سن یا Unverified به‌تنهایی منع عمومی Messaging نیست. OTP/DOB خوداظهاری اثبات سن نیست |
| Peer Read | read-state مجاز Direct در P1؛ Group/Channel رسید per-member ندارند و Hidden علت خصوصی را افشا نمی‌کند |
| Web Push / FCM | transport واقعی و رجیستری خصوصی دستگاه در P1؛ Runtime Push برای این انتشار Deferred است؛ SMS عمومی اعلان provider واقعی ندارد |
| Typing / Presence | lease و TTL واقعی با subscription و privacy جاری در P2؛ state گذرا در حافظه و تک‌instance، نه تاریخچه دائمی یا توزیع‌شده |
| Folder / Saved Labels | سازمان‌دهی خصوصی کاربر و قرارداد نسخه‌دار در P2؛ انتخاب پوشه/برچسب اجازه خواندن تازه نمی‌سازد |
| Invite / Join / Restriction | لینک دعوت، درخواست عضویت و محدودیت عضو طبق نقش و current policy در P2؛ token دعوت credential محرمانه است |
| Topics | lifecycle موضوع و topicId پیام در P2؛ موضوع حذف‌شده یا خارج scope انتخاب مجاز نیست |
| Scheduled / Silent | قصد ارسال پایدار، لغو و worker با بازبینی مجوز و safety هنگام dispatch؛ Scheduled به معنی Message/Sent نیست؛ Silent همان pipeline پیام با سیاست اعلان خودش است |
| Poll / Quiz | MessageKind.Poll و endpointهای مستقل Messenger؛ anonymous/multiple-choice و quiz یک‌بار پاسخ طبق قرارداد؛ کلید quiz قبل موعد انتشار عمومی افشا نمی‌شود |
| Checklist | MessageKind.Checklist=8؛ حالت Collaborative و Personal مستقل از Poll و Assessment؛ تعریف مشترک و وضعیت شخصی قرارداد جدا دارند |
| Search | فیلترهای hasAttachment/hasLinks/topicId و current authorization قبل paging؛ false نیز فیلتر است؛ link search واکشی URL نیست |
| Voice / Video / Live | policy رسانه مصوب است، ولی `P3_S_INFRA_REQUIRED`؛ LiveKit/TURN واقعی اجرا یا پذیرفته نشده‌اند؛ endpoint یا SDK تماس محصول از این مصوبه نتیجه نمی‌شود |

### جریان‌های گذرا و پیام‌های پایدار

Hub `/hubs/messaging` اکنون شش invoke عمومی دارد: `SubscribeConversation`، `UnsubscribeConversation`، `SetTyping`، `Heartbeat`، `SubscribePresence` و `UnsubscribePresence`. قراردادهای client شامل `ConversationChanged`، `ClientInvalidated`، `TypingChanged` و `PresenceChanged` است. `ConversationChanged` برای تغییر پایدار به read/Delta هدایت می‌کند؛ دو event دیگر فقط hint دارای expiry هستند. ارتباط Direct مجاز و privacy دوطرفه شرط Presence است؛ `Hidden` با timestamp خالی وضعیت private مقصد را افشا نمی‌کند.

پیش‌فرض‌های فعلی `MessagingEphemeralOptions`: typing TTL شش ثانیه، refresh سه ثانیه، heartbeat ده ثانیه، connection lease چهل‌وپنج ثانیه، Recently پنج دقیقه و نگهداری Last Seen یک روز. budget و سقف اتصال/subscription از همان options اعتبارسنجی می‌شوند. reconnect همهٔ subscriptionهای قبلی را برای اتصال جدید معتبر نمی‌کند؛ ثبت دوباره و بازیابی Delta لازم است. Group عضویت دائمی اجازهٔ send/read نمی‌سازد؛ نقش، account/session، Block، رابطه و visibility دوباره بررسی می‌شوند.

### پیام زمان‌بندی‌شده، Quiz و Checklist

ایجاد scheduled intent از `POST /api/v1/conversations/{id}/scheduled-messages` انجام می‌شود. حالت‌ها `Scheduled/Dispatched/Cancelled/Failed` هستند؛ `Dispatched` بعد از commit پیام واقعی و Outbox حاصل می‌شود. `clientMessageId` و payload/زمان یکسان همان intent را resolve می‌کنند؛ شناسهٔ قبلی با درخواست متفاوت conflict می‌دهد. ارسال فوری، رزرو شناسهٔ intent را دور نمی‌زند. logout به‌تنهایی لغو قصد پایدار نیست؛ مجوز mutation نشست فوراً سلب و مجوز حساب/رابطه در dispatch بازبینی می‌شود.

Poll/Quiz و Checklist APIهای Messenger و داده‌های همان scope هستند؛ از endpointها و tableهای Assessment برای آن‌ها استفاده نشود. history/search نمای خلاصه پیام را می‌دهند؛ جزئیات تعامل از endpoint مجاز خودش می‌آید. `expectedVersion` تعریف یا وضعیت رأی/تکمیل باید از response واقعی گرفته شود؛ retry نسخه قدیمی مجوز overwrite نیست. تغییر رأی/تکمیل کار، ارسال پیام یا unread/Push تازهٔ عمومی محسوب نمی‌شود مگر قرارداد همان event آن را صریح تعیین کند.

### مرز رسانه و زیرساخت

[policy رسانه P3](MESSENGER_P3_APPROVED_MEDIA_POLICY_V1.md) و [گزارش نیاز زیرساخت S](MESSENGER_P3_S_MEDIA_SECURITY_SPIKE_REPORT.md) مرجع‌اند. وضعیت جاری `LIVEKIT_REJOIN_SECURITY_GATE=NOT_TESTED` و `P3_PRODUCTION_MEDIA_APPROVAL=NOT_GRANTED` است. نصب CLI، موفقیت regression یا تأیید محصول، اثبات revocation روی SFU یا عبور TURN نیست. نیاز محیط S شامل Linux lab مجاز غیرProduction، Docker runtime، DNS/TLS، TURN احرازشده، دسترسی شبکه و دو client synthetic است؛ این به‌روزرسانی deployment، بازکردن پورت یا تغییر firewall انجام نمی‌دهد.

### مسیر مطالعه کد جدید

`MessagingEphemeralService → IMessagingEphemeralState/InMemoryMessagingEphemeralState` برای lease و privacy؛ `ScheduledMessageService/Processor → EfMessagingStore.Scheduling/ScheduledDispatch` برای intent و ارسال؛ `ConversationPollService` و `ConversationChecklistService` برای تعامل؛ `NotificationPushDependencyInjection`، `WebPushNotificationProvider` و `FcmPushNotificationProvider` برای transport. نام/فیلد/route دقیق هر HTTP در مرجع تولیدشده و قواعد کامل در Handoffهای [P0](MESSENGER_P0_FRONTEND_HANDOFF.md)، [P1](MESSENGER_P1_FRONTEND_HANDOFF.md) و [P2](MESSENGER_P2_FRONTEND_HANDOFF.md) آمده است.


[مرجع کامل HTTP و DTO](../backend-api-reference.md) — [راهنمای بک‌اند](../backend-api-guide.md) — [آمادگی Production](../production/PRODUCTION_READINESS.md).
