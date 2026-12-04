using MakanApp.Application.Common;
using MakanApp.Domain.Common;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class NullableEnumDocumentTransformer : IOpenApiDocumentTransformer
{
    private static readonly HashSet<string> EnumNames = typeof(DomainAssembly).Assembly.GetTypes()
        .Concat(typeof(ApplicationAssembly).Assembly.GetTypes()).Where(type => type.IsEnum)
        .Select(type => type.Name).ToHashSet(StringComparer.Ordinal);

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var visited = new HashSet<OpenApiSchema>(ReferenceEqualityComparer.Instance);
        foreach (var schema in document.Components?.Schemas?.Values ?? []) Visit(schema);
        return Task.CompletedTask;

        void Visit(IOpenApiSchema input)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (input is not OpenApiSchema schema || !visited.Add(schema)) return;
            // Framework پس از SchemaTransformer، مرجع nullable را با oneOf می‌پوشاند؛ سازگاری در سند نهایی اعمال می‌شود.
            if (schema.OneOf is { Count: 2 } alternatives &&
                alternatives.OfType<OpenApiSchemaReference>().SingleOrDefault() is { } reference &&
                reference.Reference.Id is { } id && EnumNames.Contains(id) &&
                reference.Target is { Type: JsonSchemaType.String } target &&
                alternatives.Any(item => item.Type == JsonSchemaType.Null))
            {
                schema.Type = JsonSchemaType.String | JsonSchemaType.Null;
                schema.Format = target.Format;
                schema.Pattern = target.Pattern;
                schema.Description ??= target.Description;
                schema.Enum = target.Enum is { Count: > 0 } values ? [.. values, null!] : null;
                schema.OneOf = null;
            }
            foreach (var property in schema.Properties?.Values ?? []) Visit(property);
            foreach (var child in (schema.AllOf ?? []).Concat(schema.AnyOf ?? []).Concat(schema.OneOf ?? [])) Visit(child);
            if (schema.Items is not null) Visit(schema.Items);
            if (schema.AdditionalProperties is not null) Visit(schema.AdditionalProperties);
            if (schema.Not is not null) Visit(schema.Not);
        }
    }
}
