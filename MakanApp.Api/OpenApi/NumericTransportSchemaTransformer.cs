using System.Text.Json.Serialization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class NumericTransportSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        var integer = type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort) ||
            type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong);
        var number = type == typeof(float) || type == typeof(double) || type == typeof(decimal);
        if ((!integer && !number) || context.JsonPropertyInfo?.NumberHandling?.HasFlag(JsonNumberHandling.WriteAsString) == true)
            return Task.CompletedTask;

        // تحمل ورودی رشته‌ای در JSON نباید قرارداد عددی خروجی قبلی را به union رشته تغییر دهد.
        var nullable = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) is not null;
        schema.Type = (integer ? JsonSchemaType.Integer : JsonSchemaType.Number) | (nullable ? JsonSchemaType.Null : 0);
        schema.AnyOf = null;
        schema.Pattern = null;
        return Task.CompletedTask;
    }
}
