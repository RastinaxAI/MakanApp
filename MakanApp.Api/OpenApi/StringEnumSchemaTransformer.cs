using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class StringEnumSchemaTransformer(IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> mvcOptions)
    : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Required ??= new HashSet<string>();
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        cancellationToken.ThrowIfCancellationRequested();
        var nullableType = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type);
        var enumType = nullableType ?? context.JsonTypeInfo.Type;
        if (enumType.IsEnum && Enum.GetValues(enumType).Cast<object>().FirstOrDefault() is { } sample &&
            JsonSerializer.SerializeToElement(sample, enumType, mvcOptions.Value.JsonSerializerOptions).ValueKind == JsonValueKind.String)
        {
            // Exporter نسخهٔ ۱۰، nullable را با wrapper جدا نشان می‌دهد؛ Schema مشترک enum نباید nullable شود.
            // wrapper در NullableEnumDocumentTransformer اصلاح می‌شود و به property اجباری دیگر سرایت نمی‌کند.
            schema.Type = JsonSchemaType.String;
            schema.Format = null;
            if (nullableType is not null)
            {
                schema.OneOf = null;
                schema.AnyOf = null;
                // Flags ترکیبی هستند؛ enum بستهٔ تک‌مقداری برای آن‌ها معتبر نیست.
                schema.Enum = enumType.IsDefined(typeof(FlagsAttribute), false) ? null :
                    Enum.GetValues(enumType).Cast<object>().Select(value =>
                        JsonSerializer.SerializeToNode(value, enumType, mvcOptions.Value.JsonSerializerOptions)!).ToList();
            }
        }
        return Task.CompletedTask;
    }
}
