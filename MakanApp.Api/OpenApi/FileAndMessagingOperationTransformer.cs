using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class FileAndMessagingOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        operation.Responses ??= new();
        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        var route = context.Description.RelativePath?.Split('?')[0] ?? string.Empty;
        if (route.StartsWith("api/v1/academic/exam-attempts/", StringComparison.Ordinal) && route.Contains("/attachments", StringComparison.Ordinal))
        {
            operation.Summary = context.Description.HttpMethod == "POST" ? "اتصال فایل آماده به نسخهٔ پاسخ آزمون" : "حذف پیوست با ایجاد نسخهٔ جدید پاسخ";
            operation.Description = "ابتدا POST /api/v1/files و وضعیت Ready لازم است. سیاست همان QuestionVersion تثبیت‌شده، مالکیت فایل، سازمان، Enrollment جاری، مهلت سرور، write lease و ExpectedRevisionNumber بررسی می‌شوند. ClientOperationId برای retry همان درخواست ثابت است؛ payload متفاوت با همان شناسه 409 می‌گیرد. پاسخ ExamAnswerReceiptDto و AnswerSetVersion جدید است. حذف پیوست فایل یا تاریخچه را پاک نمی‌کند. ذخیرهٔ متن با PUT answers فایل‌های جاری را حفظ می‌کند. پس از Finalize تغییر جدید مجاز نیست. UserId یا FileAssetId به‌تنهایی مجوز نیست.";
            foreach (var status in new[] { "400", "401", "403", "404", "409" })
                operation.Responses.TryAdd(status, new OpenApiResponse
                {
                    Description = "ProblemDetails: سیاست/سقف پیوست 400؛ احراز هویت 401؛ نقش نامجاز 403؛ فایل/تلاش نامجاز 404؛ نسخه، lease، مهلت، فایل غیرآماده یا Finalize برابر 409.",
                    Content = new Dictionary<string, OpenApiMediaType> { ["application/problem+json"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.Object } } }
                });
        }
        if (context.Description.HttpMethod == "GET" && route == "api/v1/files/{fileId}/content")
        {
            operation.Summary = "دانلود بایت فایل با مجوز جاری";
            operation.Description = "پاسخ موفق بایت خام فایل است، نه JSON یا FileStreamResult سریال‌شده. Content-Type از فایل معتبر و Content-Disposition از نام دانلود تعیین می‌شود. Ready به‌تنهایی مجوز دانلود نیست؛ فایل unattached طبق scope و policy ممکن است 404 بدهد. هر درخواست، نشست و دسترسی جاری را بررسی می‌کند. Range روی stream قابل seek پشتیبانی می‌شود؛ Cache-Control=private, no-store و Vary=Authorization است.";
            operation.Responses["200"] = Binary("فایل کامل؛ مصرف‌کننده باید bytes یا Blob بخواند.");
            operation.Responses["206"] = Binary("بخشی از بایت‌ها برای Range معتبر روی stream قابل seek؛ Content-Range مشخص است.");
            operation.MutableResponse("206").Headers!["Content-Range"] = Header("بازهٔ واقعی بایت‌ها و اندازهٔ کل");
            operation.Responses["416"] = new OpenApiResponse { Description = "Range خارج محدوده است؛ پاسخ موفق فایل نیست." };
            foreach (var status in new[] { "401", "403", "404", "409", "503" })
                operation.Responses.TryAdd(status, new OpenApiResponse
                {
                    Description = "ProblemDetails؛ خطای JSON نباید به‌عنوان فایل موفق ذخیره شود.",
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["application/problem+json"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.Object } }
                    }
                });
        }
        if (context.Description.HttpMethod == "GET" && route == "api/v1/conversations/{conversationId}")
        {
            operation.Summary = "جزئیات مدیریتی Group یا Channel مجاز";
            operation.Description = "این مسیر ManagedConversationResult برمی‌گرداند و existence check عمومی گفتگو نیست. Direct و Saved از این مسیر مدیریتی 404 می‌گیرند؛ این پاسخ به معنی نبود پیام یا تاریخچه نیست. برای deep-link مجاز از /conversations/{conversationId}/summary و برای پیام‌ها از /conversations/{conversationId}/messages استفاده شود.";
            var document = context.Document ?? throw new InvalidOperationException("OpenAPI document context is required.");
            document.Tags ??= new HashSet<OpenApiTag>();
            document.Tags.Add(new OpenApiTag { Name = "Conversation Management" });
            operation.Tags = new HashSet<OpenApiTagReference> { new("Conversation Management", document) };
        }
        if (context.Description.HttpMethod == "GET" && route == "api/v1/conversations/{conversationId}/summary")
        {
            operation.Summary = "Summary مجاز گفتگو مستقل از Workspace انتخاب‌شده و صفحهٔ Inbox";
            operation.Description = "BE-404-A: همان DTO و مجوز جاری Global Inbox حساب برای Direct، Saved، Group و Channel استفاده می‌شود؛ archive مانع deep-link نیست. نشست معتبر، حساب و participant فعال و برای سازمان، عضویت و نقش جاری همان سازمان و مجوز منبع رسمی الزامی‌اند. شناسهٔ حدسی، عضویت پایان‌یافته یا منبع نامجاز 404 می‌گیرد. انتخاب Workspace دیگر مجوز تازه‌ای ایجاد نمی‌کند و این مسیر Workspace را عوض نمی‌کند. تاریخچه، ارسال، فایل، Hub، اعضا، تنظیمات و مدیریت همچنان بافت و مجوز کامل خود را می‌خواهند. پاسخ no-store است.";
        }
        if (context.Description.HttpMethod == "POST" && route == "api/v1/conversations/{conversationId}/messages")
        {
            operation.Responses["422"] = new OpenApiResponse
            {
                Description = "MESSAGE_SAFETY_REVIEW_REQUIRED: وضعیت PendingReview، یا MESSAGE_SAFETY_BLOCKED: وضعیت Rejected. تغییر اعمال نشده و مجوز تحویل/دانلود تازه ایجاد نشده است. Ready فایل تأیید ایمنی نیست. در MediaReviewAvailable، بررسی دستی فایل در صف PlatformSafety ثبت/بازاست؛ مالک وضعیت را از GET files/{fileId}/messaging-review می‌خواند و پس از Approved همان ClientMessageId و payload را بدون Upload دوباره ارسال می‌کند. متن و ACL جاری همچنان ارزیابی می‌شوند. سایر ReviewRequiredها مجوز تأیید فایل نیستند. دلیل داخلی و اطلاعات provider عمومی نیستند.",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/problem+json"] = new() { Schema = SafetyFailure() }
                }
            };
        }
        if (context.Description.HttpMethod == "GET" && route == "api/v1/files/{fileId}/messaging-review")
        {
            operation.Summary = "وضعیت خصوصی بررسی رسانه برای مالک فایل";
            operation.Description = "NotRequested یعنی هنوز درخواست Send بررسی را آغاز نکرده است؛ PendingReview یعنی پرونده واقعی وجود دارد؛ Approved فقط تصمیم محتوای همان Hash است، نه مجوز منبع؛ Rejected مانع ارسال است. اولین Send مجاز با فایل Ready، Case یکتا می‌سازد. Approval خودکار پیام ارسال نمی‌کند. گیرنده و outsider از این مسیر، وضعیت خصوصی مالک را نمی‌خوانند. از فایل پیام، Source دانش ساخته نمی‌شود.";
        }
        if (context.Description.HttpMethod == "POST" && route == "api/admin/v1/moderation/cases/{caseId}/actions")
            operation.Description = (operation.Description ?? string.Empty) + " MediaApproved و MediaRejected فقط برای Source=MediaReview و بازبین مسئول با مجوز جاری ModerationReview و ModerationEnforce مجازند. مالک/درخواست‌کننده حق خودتأییدی ندارد؛ ExpectedVersion، Reason و Snapshot فایل بررسی می‌شوند. Resolve/Dismiss عمومی، Approval نمی‌سازند.";
        return Task.CompletedTask;
    }

    private static OpenApiSchema SafetyFailure() => new OpenApiSchema { Type = JsonSchemaType.Object,
        Properties = new Dictionary<string, IOpenApiSchema>
        {
            ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Enum = [JsonValue.Create(422)] },
            ["code"] = new OpenApiSchema { Type = JsonSchemaType.String },
            ["safetyState"] = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [JsonValue.Create("PendingReview"), JsonValue.Create("Rejected")] },
            ["operationState"] = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [JsonValue.Create("NotApplied")] },
            ["safetyReference"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid", Description = "شناسهٔ opaque رخداد ثبت‌شده؛ مجوز خواندن پرونده یا فایل نیست. در retry همان رخداد پایدار می‌ماند." },
            ["newMessageCreated"] = DeniedEffect(),
            ["newAttachmentsBound"] = DeniedEffect(),
            ["recipientDeliveryGranted"] = DeniedEffect(),
            ["recipientDownloadGranted"] = DeniedEffect(),
            ["retryable"] = DeniedEffect(),
            ["mediaReviewAvailable"] = new OpenApiSchema { Type = JsonSchemaType.Boolean, Description = "در پاسخ رسانه، بررسی دستی واقعی و قابل پیگیری وجود دارد؛ برای سایر رخدادها این فیلد ارسال نمی‌شود." },
            ["requiredAction"] = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [JsonValue.Create("KEEP_DRAFT_NO_AUTO_RETRY"),
                JsonValue.Create("WAIT_FOR_MEDIA_REVIEW"), JsonValue.Create("MEDIA_REJECTED_KEEP_DRAFT")] },
            ["correlationId"] = new OpenApiSchema { Type = JsonSchemaType.String },
            ["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String }
        }
    };

    private static OpenApiSchema DeniedEffect() => new OpenApiSchema { Type = JsonSchemaType.Boolean, Enum = [JsonValue.Create(false)]
    };

    internal static OpenApiResponse Binary(string description) => new()
    {
        Description = description,
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/octet-stream"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" } }
        },
        Headers = new Dictionary<string, IOpenApiHeader>
        {
            ["Content-Type"] = Header("MIME واقعی فایل طبق metadata معتبر؛ ممکن است image/png، image/jpeg، application/pdf یا text/plain باشد."),
            ["Content-Disposition"] = Header("attachment؛ نام دانلود با encoding مناسب"),
            ["Content-Length"] = new OpenApiHeader { Description = "اندازهٔ بدنه بر حسب بایت", Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int64" } }
        }
    };
    private static OpenApiHeader Header(string description) => new() { Description = description, Schema = new OpenApiSchema { Type = JsonSchemaType.String } };
}
