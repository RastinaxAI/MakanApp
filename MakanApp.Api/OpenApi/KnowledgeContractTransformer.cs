using MakanApp.Application.Knowledge;
using MakanApp.Application.Ai;
using Microsoft.AspNetCore.OpenApi;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class KnowledgeContractTransformer(AiUsageOptions aiUsage) : IOpenApiSchemaTransformer, IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Required ??= new HashSet<string>();
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        var type = context.JsonTypeInfo.Type;
        if (type == typeof(KnowledgeProcessingStatus)) SetEnum("state", Enum.GetNames<KnowledgeProcessingState>());
        if (type == typeof(KnowledgeRetrieveResponse)) SetEnum("status", ["Ok", "Empty"]);
        if (type == typeof(KnowledgeRagResponse)) SetEnum("status", ["Ok", "InsufficientEvidence"]);
        if (type == typeof(KnowledgeQueryCommand))
        {
            if (schema.TryGetEditableProperty("payer", out var payer)) payer.Description = aiUsage.IsUnmetered
                ? "در Unmetered اختیاری و فقط برای سازگاری enum است؛ پرداخت، Subscription، سهمیه و انتخاب Payer لازم نیست."
                : "انتخاب تجاری مستقل از ACL منبع؛ FreeTrial باید صریح باشد.";
            if (schema.TryGetEditableProperty("query", out var query)) { query.MinLength = 1; query.MaxLength = 4000; }
            if (schema.TryGetEditableProperty("sources", out var sources)) { sources.MinItems = 1; sources.MaxItems = 32; }
            if (schema.TryGetEditableProperty("maxResults", out var maximum)) { maximum.Minimum = System.Convert.ToString(1, System.Globalization.CultureInfo.InvariantCulture); maximum.Maximum = System.Convert.ToString(20, System.Globalization.CultureInfo.InvariantCulture); }
        }
        if (type == typeof(KnowledgeSourceVersion) && schema.TryGetEditableProperty("version", out var version)) version.Minimum = System.Convert.ToString(1, System.Globalization.CultureInfo.InvariantCulture);
        if (type == typeof(SetSourceAllocationCommand))
        {
            if (schema.TryGetEditableProperty("publishedVersion", out var published)) published.Minimum = "1";
            if (schema.TryGetEditableProperty("reason", out var reason)) { reason.MinLength = 1; reason.MaxLength = 500; }
            if (schema.TryGetEditableProperty("expectedVersion", out var expected)) expected.Format = "byte";
        }
        return Task.CompletedTask;
        void SetEnum(string name, string[] values)
        {
            if (schema.TryGetEditableProperty(name, out var property))
                property.Enum = values.Select(value => (JsonNode)JsonValue.Create(value)!).ToList();
        }
    }

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        operation.Responses ??= new();
        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        var route = context.Description.RelativePath?.Split('?')[0] ?? string.Empty;
        if (route.StartsWith("api/v1/sources/", StringComparison.Ordinal) && route.Contains("/allocations", StringComparison.Ordinal))
        {
            operation.Description = "نشست سازمانی و اختیار جاری همان منبع و مقصد لازم‌اند. تخصیص کلاس فقط همان نسخهٔ منتشرشده را مجاز می‌کند. تخصیص درس برای فهرست مدیریتی است.";
            var statuses = context.Description.HttpMethod == "GET"
                ? new[] { ("400", "SOURCE_REQUEST_INVALID"), ("401", "AUTH_REQUIRED"), ("404", "SOURCE_NOT_FOUND") }
                : new[] { ("400", "SOURCE_REQUEST_INVALID"), ("401", "AUTH_REQUIRED"), ("404", "SOURCE_NOT_FOUND"),
                    ("409", "SOURCE_NOT_READY یا SOURCE_VERSION_CONFLICT") };
            foreach (var (status, code) in statuses)
                operation.Responses.TryAdd(status, new OpenApiResponse { Description = code,
                    Content = new Dictionary<string, OpenApiMediaType>
                    { ["application/problem+json"] = new() { Schema = new OpenApiSchemaReference("ProblemDetails", context.Document) } } });
            return Task.CompletedTask;
        }
        if (!route.StartsWith("api/v1/ai/knowledge/", StringComparison.Ordinal) &&
            !(route.StartsWith("api/v1/sources/", StringComparison.Ordinal) && route.Contains("/knowledge/", StringComparison.Ordinal))) return Task.CompletedTask;
        operation.Description = "نشست فعال، Context و SourceVersion دقیق در Backend بازبینی می‌شوند؛ Library بسته است. " +
            "Feature Gate باید فعال باشد. ClientOperationId در body کلید intent است؛ Headerهای Operation/Payer مسیر Business AI برای این API استفاده نمی‌شوند. " +
            (aiUsage.IsUnmetered ? "در Unmetered شرط تجاری Subscription/Entitlement، سقف سهمیه و Trial و سقف محلی ai-chat اعمال نمی‌شود؛ رکورد عملیات پایدار، مصرف تجاری نیست. "
                : "RAG از سهمیهٔ SimpleText موجود استفاده می‌کند. ") +
            "replay تکمیل‌شده409 است و پاسخ خصوصی ذخیره نمی‌شود. " +
            "Citation مجوز نیست؛ پس از پاسخ نیز دسترسی دوباره بررسی می‌شود. Ingest و lifecycle به writer و ExpectedVersion جاری نیاز دارند.";
        operation.Responses ??= new();
        foreach (var (status, description) in new[]
        {
            ("401", "نشست نامعتبر."), ("403", aiUsage.IsUnmetered ? "مجوز منبع یا زمینه وجود ندارد." : "مجوز مدیریت منبع یا Entitlement تجاری وجود ندارد."),
            ("404", "منبع ناموجود یا خارج از دسترسی جاری؛ concealment."),
            ("409", aiUsage.IsUnmetered ? "نسخه/intent یا وضعیت پردازش ناسازگار است؛ منبع قابل استفاده نیست." : "نسخه/intent/وضعیت پردازش یا سهمیه ناسازگار است."),
            ("422", "قرارداد Knowledge یا Query معتبر نیست."), ("429", aiUsage.IsUnmetered ? "سرویس بالادستی درخواست را محدود کرده است؛ Retry خودکار انجام نمی‌شود." : "محدودیت درخواست حساب یا بالادستی."),
            ("502", "پاسخ یا Citation معتبر و grounded نیست."), ("503", "Feature یا dependency آماده نیست."),
            ("504", "مهلت HTTP یا polling تمام شده است؛ retry خودکار وجود ندارد.")
        }) operation.Responses.TryAdd(status, new OpenApiResponse { Description = description, Content = new Dictionary<string, OpenApiMediaType>
        { ["application/problem+json"] = new() { Schema = new OpenApiSchemaReference("ProblemDetails", context.Document) } } });
        return Task.CompletedTask;
    }
}
