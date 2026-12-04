using System.Diagnostics.CodeAnalysis;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

internal static class OpenApiMutation
{
    // Reference در مدل جدید read-only است؛ قید اختصاصی property با allOf حفظ می‌شود.
    internal static bool TryGetEditableProperty(this OpenApiSchema schema, string name,
        [NotNullWhen(true)] out OpenApiSchema? property)
    {
        property = null;
        if (schema.Properties?.TryGetValue(name, out var current) != true) return false;
        property = Editable(current);
        schema.Properties[name] = property;
        return true;
    }

    internal static OpenApiSchema MutableSchema(this OpenApiParameter parameter)
    {
        var schema = Editable(parameter.Schema);
        parameter.Schema = schema;
        return schema;
    }

    internal static OpenApiSchema MutableSchema(this OpenApiMediaType media)
    {
        var schema = Editable(media.Schema);
        media.Schema = schema;
        return schema;
    }

    internal static OpenApiResponse MutableResponse(this OpenApiOperation operation, string status)
    {
        var value = operation.Responses![status];
        var response = value as OpenApiResponse ?? new OpenApiResponse
        {
            Description = value.Description, Content = value.Content, Headers = value.Headers,
            Links = value.Links, Extensions = value.Extensions
        };
        response.Content ??= new Dictionary<string, OpenApiMediaType>();
        response.Headers ??= new Dictionary<string, IOpenApiHeader>();
        response.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        operation.Responses[status] = response;
        return response;
    }

    private static OpenApiSchema Editable(IOpenApiSchema? current)
    {
        var schema = current as OpenApiSchema ?? new OpenApiSchema
        {
            AllOf = current is null ? null : [current]
        };
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Required ??= new HashSet<string>();
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        return schema;
    }
}
