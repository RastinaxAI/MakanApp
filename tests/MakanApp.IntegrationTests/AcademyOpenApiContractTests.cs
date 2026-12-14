using System.Text.Json;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class CommercialSubscriptionEndpointsTests
{
    [Fact]
    public async Task AcademyOpenApiPublishesActualLifecycleMultipartAndSettingsContracts()
    {
        using var client = factory.CreateClient();
        using var document = await ReadContractAsync(client, "fa-IR");
        var paths = document.RootElement.GetProperty("paths");
        foreach (var (path, method) in new (string, string)[]
        {
            ("/api/v1/academic/periods/{periodId}", "get"), ("/api/v1/academic/periods/{periodId}", "patch"),
            ("/api/v1/academic/periods/{periodId}/close", "post"), ("/api/v1/academic/courses/{courseId}", "get"),
            ("/api/v1/academic/courses/{courseId}", "patch"), ("/api/v1/academic/courses/{courseId}/archive", "post"),
            ("/api/v1/academic/classes/{classId}/complete", "post"), ("/api/v1/academic/classes/{classId}/archive", "post"),
            ("/api/v1/organizations/{organizationId}/settings", "get"), ("/api/v1/organizations/{organizationId}/settings", "put"),
            ("/api/v1/organization/people/import/preview", "post"), ("/api/v1/organization/people/import/execute", "post")
        })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            if (path.Contains("/people/import/", StringComparison.Ordinal))
            {
                var body = operation.GetProperty("requestBody");
                Assert.True(body.GetProperty("required").GetBoolean());
                var multipart = body.GetProperty("content").GetProperty("multipart/form-data");
                var required = multipart.GetProperty("schema").GetProperty("required").EnumerateArray().Select(p => p.GetString()).ToArray();
                var expected = path.EndsWith("/execute", StringComparison.Ordinal) ? new[] { "file", "clientOperationId" } : ["file"];
                Assert.Equal(expected.Order(), required.Order());
                Assert.True(operation.GetProperty("responses").TryGetProperty("413", out _));
            }
        }
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        Assert.False(schemas.GetProperty("UpdateSchoolSettingsCommand").GetProperty("additionalProperties").GetBoolean());
        foreach (var name in new[] { "CreateSessionCommand", "UpdateSessionCommand" })
        {
            var session = schemas.GetProperty(name);
            Assert.True(session.GetProperty("properties").TryGetProperty("physicalLocation", out _));
            Assert.DoesNotContain("physicalLocation", session.GetProperty("required").EnumerateArray().Select(p => p.GetString()));
        }
    }
}
