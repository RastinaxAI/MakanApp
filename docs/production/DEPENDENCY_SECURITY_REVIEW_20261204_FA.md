# بازبینی امنیت وابستگی‌های Release — ۲۰۲۶-۱۲-۰۴

این اصلاح محدود، نتیجهٔ ممیزی Release روی شاخهٔ `feature/product-v6-backend-alignment` است. مبنای کار `f7d046607cb5a441faf285bb3181d96b1dae1dfc` بود. سورس C#، Controllerها، منطق Authentication/Authorization، MeliPayamak، مدل EF، قرارداد HTTP و سیاست‌های محصول تغییر نکرده‌اند.

## مشکل و اصلاح

اسکن واقعی `dotnet list MakanApp.sln package --vulnerable --include-transitive --format json` در baseline، سه Package ID متأثر و ۱۴ Advisory یکتا گزارش کرد. وجود نسخهٔ متأثر، اثبات بازتولید exploit روی Endpoint این برنامه نیست؛ بااین‌حال وابستگی آسیب‌پذیر نباید برای سبز نشان‌دادن Gate نادیده گرفته شود.

| وابستگی متأثر baseline | اصلاح محدود |
|---|---|
| `System.Security.Cryptography.Pkcs 9.0.5` | reference مستقیم `9.0.23` در Infrastructure، برای تثبیت نسخهٔ امن وابستگی گذرا |
| `System.Security.Cryptography.Xml 9.0.5` | reference مستقیم `9.0.23` در Infrastructure |
| `Microsoft.AspNetCore.SignalR.Common 9.0.5` در وابستگی‌های Integration | ارتقای `Microsoft.AspNetCore.SignalR.Client` تست‌ها به `9.0.23`، با حفظ خانوادهٔ ۹ |

دو reference Runtime به Api و مصرف‌کنندگان Infrastructure منتقل می‌شوند؛ `PrivateAssets=all` برای آن‌ها تنظیم نشده تا نسخهٔ قدیمی در payload باقی نماند. نسخهٔ EF Core و `net9.0` تغییر نکرده‌اند. Package یا زیرساخت تجاری موازی ساخته نشده است.

در اسکن تازه پس از Restore/Build، هیچ Package دارای Advisory فعال گزارش نشد. نتایج کامل Build/Full Regression، Source نهایی و Hashها در Manifest و گزارش مستقل همان تحویل ثبت می‌شوند؛ این سند نتیجهٔ اجرای‌نشده یا استقرار سرور را PASS نمی‌خواند.

## موانع Production که این patch رفع نمی‌کند

- طبق [Microsoft Lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core)، پشتیبانی .NET 9 در `2026-11-10` پایان یافته است. تصمیم ثابت `.NET 9` بدون مجوز معماری تغییر نکرده؛ رفع Advisoryهای NuGet، پشتیبانی Framework را بازنمی‌گرداند.
- تنظیم فعلی principal SQL برای Runtime، با سیاست least privilege در [امنیت SQL](SQL_SERVER_SECURITY.md) سازگار نیست. Credential موجود حذف، حدس یا در گزارش چاپ نشده است؛ جایگزین محدود و معتبر باید از مسیر خصوصی اپراتور آماده شود. principal Migration از Runtime جداست.
- نسخهٔ Shared Framework/Hosting Bundle، تاریخچهٔ واقعی Migration، Data Protection، Storage/ACL و پذیرش IIS مقصد در این Task مشاهده نشده‌اند. روی Backend Server اتصال، Migration یا Deploy انجام نمی‌شود.
- Migration تاریخی `20261024184613_RemovePlatformMfa` اگر pending باشد، عملیات حذف داده دارد. Migration یا تصمیم تاریخی بازنویسی نشده است؛ history مقصد و Backup قبل از اجرای اپراتور باید بررسی شوند.

بنابراین `DEPENDENCY_AUDIT=PASS` با `PRODUCTION_RELEASE_READY=YES` یکسان نیست. Security Gate و Runtime Gate باید جداگانه و بر اساس شواهد واقعی تصمیم‌گیری شوند.

## مراجع و مسیر مطالعه

- [اعلان Microsoft دربارهٔ PKCS](https://github.com/dotnet/announcements/issues/468)
- [اعلان Microsoft دربارهٔ SignalR](https://github.com/dotnet/announcements/issues/452)
- [اعلان Microsoft دربارهٔ XML](https://github.com/dotnet/announcements/issues/392)
- `MakanApp.Infrastructure/MakanApp.Infrastructure.csproj` → graph حل‌شدهٔ NuGet → payload منتشرشده → تست‌های Data Protection/Identity/SignalR و Full Regression → Manifest تحویل.

نکات عملی: pin مستقیم می‌تواند وابستگی گذرای متأثر را کنترل کند؛ patch همان Major با تغییر Framework فرق دارد؛ تست موجود باید پس از تغییر graph دوباره اجرا شود؛ موفقیت Build جای اسکن آسیب‌پذیری یا پذیرش مقصد را نمی‌گیرد. Featureهای Deferred، Open Access، Media Review و Service Auth=false حفظ شده‌اند.
