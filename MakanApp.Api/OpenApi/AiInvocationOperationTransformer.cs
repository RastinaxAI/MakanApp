using Microsoft.AspNetCore.OpenApi;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using MakanApp.Application.Ai;

namespace MakanApp.Api.OpenApi;

public sealed class AiInvocationOperationTransformer(AiUsageOptions aiUsage) : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        operation.Responses ??= new();
        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        var route = context.Description.RelativePath?.Split('?')[0] ?? "";
        if (route == "api/v1/ai/operations/{operationId}")
        {
            operation.Description = "رسید فقط‌خواندنی Chat یا Stream همان مالک و زمینهٔ مجاز. اعتبار هفت روز است. در حالت Unknown عملیات تازه نسازید. برای پاسخ کامل از transcript استفاده کنید.";
            return Task.CompletedTask;
        }
        if (route == "api/v1/ai/conversations" || route.StartsWith("api/v1/ai/conversations/", StringComparison.Ordinal))
        {
            operation.Description = route switch
            {
                "api/v1/ai/conversations/search" => "جست‌وجوی عنوان و متن تکمیل‌شده با کنترل مجوز جاری، بدون پیش‌نمایش. صفحهٔ ۱ تا ۲۵ موردی و مکان‌نمای مرکب فهرست.",
                "api/v1/ai/conversations/{conversationId}/title" => "عنوان خصوصی حداکثر ۱۶۰ نویسه. ترتیب فعالیت و متن پاسخ تغییر نمی‌کنند.",
                "api/v1/ai/conversations/{conversationId}" => "حذف منطقی و تکرارپذیر گفت‌وگوی مالک از تاریخچه و زمینهٔ دستیار.",
                "api/v1/ai/conversations/{conversationId}/responses/{responseId}/feedback" =>
                    "بازخورد مالک روی پاسخ کامل و قابل مشاهده. شناسهٔ پاسخ از transcript است. نظر اختیاری حداکثر ۱۰۰۰ نویسه.",
                "api/v1/ai/conversations" => "فهرست خصوصی زمینهٔ جاری، به ترتیب فعالیت و شناسهٔ نزولی. برای صفحهٔ بعد UpdatedAtUtc و ConversationId از next را با هم بفرستید.",
                "api/v1/ai/conversations/{conversationId}/transcript" => "زوج‌های تکمیل‌شدهٔ همان مالک، جدیدتر به قدیمی‌تر. nextBeforeSequence صفحهٔ قدیمی‌تر را برمی‌گرداند. دسترسی منبع و کلاس در هر خواندن بررسی می‌شود.",
                _ => "پنجرهٔ زمینهٔ مدل در گفت‌وگوی مجاز مالک؛ حداکثر ۲۰ نوبت و ۱۲۰۰۰ کاراکتر."
            };
            var limit = operation.Parameters?.OfType<OpenApiParameter>().SingleOrDefault(p => p.Name == "limit");
            if (limit is not null)
            {
                limit.MutableSchema().Minimum = "1";
                limit.MutableSchema().Maximum = "25";
                limit.MutableSchema().Default = JsonValue.Create(10);
            }
            return Task.CompletedTask;
        }
        if (!route.StartsWith("api/v1/ai/", StringComparison.Ordinal) || route == "api/v1/ai/sources/preflight" ||
            route.StartsWith("api/v1/ai/knowledge/", StringComparison.Ordinal)) return Task.CompletedTask;
        operation.Parameters ??= new List<IOpenApiParameter>();
        operation.Responses ??= new OpenApiResponses();
        operation.Parameters.Add(new OpenApiParameter { Name = "X-AI-Operation-Id", In = ParameterLocation.Header, Required = false,
            Description = "شناسهٔ ثابت intent برای Retry؛ در صورت وجود OperationId در body باید یکسان باشد. شناسهٔ تازه فقط در نبود هر دو مقدار ساخته می‌شود. در نتیجهٔ نامعلوم ارسال مجدد خودکار مجاز نیست.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" } });
        operation.Parameters.Add(new OpenApiParameter { Name = "X-AI-Payer", In = ParameterLocation.Header, Required = false,
            Description = aiUsage.IsUnmetered
                ? "در Unmetered این Header اختیاری فقط از نظر syntax/enum بررسی می‌شود؛ Subscription، پرداخت، سهمیه یا انتخاب Payer لازم نیست و اثر تجاری ندارد. مجوز نشست، نقش، Context و Source مستقل باقی‌اند."
                : "Context از Assistant selection می‌آید: در Organization پیش‌فرض Organization و در Personal پیش‌فرض Individual است؛ FreeTrial صریح است. Payer مجوز داده را تغییر نمی‌دهد؛ Organization در Personal ممنوع و fallback خودکار بسته است.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = new List<JsonNode> { JsonValue.Create("Organization"), JsonValue.Create("Individual"), JsonValue.Create("FreeTrial") } } });
        operation.Responses.TryAdd("409", new OpenApiResponse { Description = (aiUsage.IsUnmetered ? "تعارض عملیات؛ " : "تعارض عملیات/سهمیه؛ ") +
            "AI_OPERATION_ALREADY_COMPLETED / IN_PROGRESS / OUTCOME_UNKNOWN / PREVIOUSLY_FAILED. پاسخ خصوصی AI cache نمی‌شود و Provider دوباره صدا زده نمی‌شود." });
        if (route is "api/v1/ai/chat" or "api/v1/ai/chat/stream")
        {
            operation.Description = (operation.Description ?? "") + " زمینهٔ Personal با Actor رسمی Personal و scope تهی به سرویس AI v1 ارسال می‌شود؛ نقش سازمانی لازم نیست. " +
                (aiUsage.IsUnmetered
                    ? "در Unmetered ورود و Context معتبر لازم است؛ Subscription/Entitlement تجاری، سهمیه، Trial روزانه و سقف محلی ai-chat اعمال نمی‌شوند. رکورد عملیات پایدار پیش از AI ثبت می‌شود و مصرف تجاری ندارد. "
                    : "Assistant مستقل از School Workspace است. Individual پیش‌فرض و FreeTrial صریح است؛ Organization در Personal مجاز نیست. رزرو معتبر پیش از تماس AI لازم است. ") +
                "Profile اختیاری فقط سبک پاسخ را تغییر می‌دهد. History از SQL متعلق به مالک و Context جاری ساخته می‌شود؛ history کلاینت مجوز یا حافظهٔ معتبر نیست. ConversationId پاسخ canonical است. Mode=General بدون Knowledge، Auto با SourceIntent صریح General مجاز به fallback شفاف، SourcesOnly بدون fallback است. selectedSources نسخهٔ دقیق و selectedSourceIds انتخاب اولیه را pin می‌کنند؛ تغییر نسخهٔ گفت‌وگوی grounded به گفت‌وگوی تازه نیاز دارد.";
            if (route.EndsWith("/stream", StringComparison.Ordinal))
            {
                operation.Description += " SSE واقعی: start یک‌بار، delta با sequence متوالی از ۱، done موفق بدون متن تکراری، error شکست نهایی. EOF بدون terminal شکست است؛ قطع Client به upstream می‌رسد. RAG جریان رسمی ندارد و AI_SOURCE_STREAMING_NOT_SUPPORTED نیاز به chat غیرجریانی را اعلام می‌کند. پس از آغاز HTTP، error event معیار شکست است حتی با HTTP 200.";
                operation.Responses["200"] = new OpenApiResponse { Description = "پیش از شروع پاسخ، خطا با HTTP و ProblemDetails برمی‌گردد. پس از شروع، وضعیت HTTP ثابت است. " +
                    "رخداد error در صورت باز بودن اتصال با کد محدود یا AI_STREAM_FAILED جریان را خاتمه می‌دهد. " +
                    "قطع یا لغو ممکن است بدون رخداد پایانی باشد. پاسخ ناقص موفق نیست و تأیید لغو از آن نتیجه نمی‌شود. فقط done معتبر نشانهٔ موفقیت است.",
                    Headers = new Dictionary<string, IOpenApiHeader>
                    {
                        ["Cache-Control"] = new OpenApiHeader { Description = "no-store", Schema = new OpenApiSchema { Type = JsonSchemaType.String } },
                        ["X-Accel-Buffering"] = new OpenApiHeader { Description = "no", Schema = new OpenApiSchema { Type = JsonSchemaType.String } }
                    },
                    Content = new Dictionary<string, OpenApiMediaType> {
                    ["text/event-stream"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Description = "event: start|delta|done|error و data: JSON؛ پس از هر event flush می‌شود." } } } };
            }
        }
        foreach (var response in operation.Responses.Values.OfType<OpenApiResponse>())
        {
            response.Headers ??= new Dictionary<string, IOpenApiHeader>();
            response.Headers.TryAdd("X-AI-Operation-Id", new OpenApiHeader { Description = "در صورت ارائهٔ شناسهٔ معتبر در درخواست، ممکن است شناسه در پاسخ بازگردد. این شناسه مجوز دسترسی نیست.", Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" } });
        }
        return Task.CompletedTask;
    }
}
