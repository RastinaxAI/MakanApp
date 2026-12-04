using MakanApp.Application.Ai;
using Microsoft.AspNetCore.OpenApi;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class AdaptiveAiSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Required ??= new HashSet<string>();
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        if (context.JsonTypeInfo.Type == typeof(AiAssistantProfile))
        {
            if (schema.TryGetEditableProperty("gradeLevel", out var grade)) { grade.Type = JsonSchemaType.Integer; grade.Minimum = System.Convert.ToString(1, System.Globalization.CultureInfo.InvariantCulture); grade.Maximum = System.Convert.ToString(12, System.Globalization.CultureInfo.InvariantCulture); grade.Type |= JsonSchemaType.Null; }
            if (schema.TryGetEditableProperty("proficiency", out var proficiency))
            { proficiency.Type = JsonSchemaType.String; proficiency.Type |= JsonSchemaType.Null; proficiency.Enum = Enum.GetNames<AiAssistantProficiency>().Select(x => (JsonNode)JsonValue.Create(x)!).ToList(); }
            if (schema.TryGetEditableProperty("goals", out var goals))
            { goals.MaxItems = 8; goals.Type |= JsonSchemaType.Null; goals.Items = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = 80 }; }
            schema.Description = "اختیاری و مستقل از Authorization؛ grade عدد صحیح سخت‌گیرانه، proficiency با حروف دقیق، goals حداکثر ۸ متن غیرخالی با سقف ۸۰ Unicode code point. null goals به آرایهٔ خالی wire تبدیل می‌شود.";
            schema.AdditionalPropertiesAllowed = false;
        }
        if (context.JsonTypeInfo.Type == typeof(SendAiChatCommand))
        {
            if (schema.TryGetEditableProperty("message", out var message)) { message.MinLength = 1; message.MaxLength = 4000; }
            if (schema.TryGetEditableProperty("selectedSources", out var sources)) sources.MaxItems = 32;
            if (schema.TryGetEditableProperty("selectedSourceIds", out var ids)) ids.MaxItems = 32;
            schema.Description = "History را Backend می‌خواند؛ ورودی history authority نیست. پیش‌فرض بدون Source برابر General و با Source برابر Auto/SourceFocused است. SourceIntent.General فقط در Auto اجازهٔ fallback با provenance می‌دهد. SourcesOnly بدون fallback است.";
        }
        return Task.CompletedTask;
    }
}
