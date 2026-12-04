using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MakanApp.Api.OpenApi;

public sealed class ApiContractDocumentTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "Opaque",
            Description = "accessToken همان credential تصادفی و opaque نشست است؛ JWT نیست و نباید decode شود. Refresh با refreshToken بدنه انجام می‌شود. مجوز Platform، عضویت و capability مستقل از Bearer بررسی می‌شوند."
        };
        document.Components.Schemas["MakanProblemDetails"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object, AdditionalPropertiesAllowed = true,
            Required = new HashSet<string> { "status", "code", "traceId", "correlationId" },
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["type"] = new OpenApiSchema { Type = JsonSchemaType.String }, ["title"] = new OpenApiSchema { Type = JsonSchemaType.String },
                ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = System.Convert.ToString(400, System.Globalization.CultureInfo.InvariantCulture), Maximum = System.Convert.ToString(599 , System.Globalization.CultureInfo.InvariantCulture)},
                ["detail"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null }, ["instance"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null },
                ["code"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "کد پایدار ماشین‌خوان؛ متن detail را برای تصمیم برنامه parse نکنید." },
                ["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String }, ["correlationId"] = new OpenApiSchema { Type = JsonSchemaType.String },
                ["errors"] = new OpenApiSchema { Type = JsonSchemaType.Object | JsonSchemaType.Null, AdditionalProperties = new OpenApiSchema
                    { Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.String } } }
            }
        };
        return Task.CompletedTask;
    }

    internal static OpenApiSchemaReference ProblemReference() => new("MakanProblemDetails");
}
