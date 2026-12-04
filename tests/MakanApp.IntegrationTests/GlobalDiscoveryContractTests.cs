using System.Net.Http.Json;
using System.Text.Json;
using MakanApp.Application.Messaging;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class MessagingEndpointsTests
{
    [Fact]
    public async Task GlobalDiscoveryOpenApiDocumentsRealBatchBoundsPrivacyRateHttpsAndExistingDirectShape()
    {
        using var client = factory.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = document.RootElement; var paths = root.GetProperty("paths");
        var operation = paths.GetProperty("/api/v1/people/resolve-batch").GetProperty("post");
        Assert.Equal(ContactDiscoveryBatch.MaximumRequestBodyBytes, operation.GetProperty("x-max-request-bytes").GetInt32());
        Assert.Equal(ContactDiscoveryBatch.RequestsPerMinute, operation.GetProperty("x-account-requests-per-minute").GetInt32());
        var responses = operation.GetProperty("responses");
        foreach (var status in new[] { "200", "400", "401", "403", "413", "429" }) Assert.True(responses.TryGetProperty(status, out _));
        Assert.Contains(AddressBookErrorCodes.ConsentRequired, responses.GetProperty("403").GetProperty("x-error-codes").EnumerateArray().Select(value => value.GetString()));
        Assert.True(responses.GetProperty("429").GetProperty("headers").TryGetProperty("Retry-After", out _));
        var schemas = root.GetProperty("components").GetProperty("schemas");
        var contacts = schemas.GetProperty("ResolvePeopleBatchCommand").GetProperty("properties").GetProperty("contacts");
        Assert.Equal(1, contacts.GetProperty("minItems").GetInt32()); Assert.Equal(100, contacts.GetProperty("maxItems").GetInt32());
        var item = schemas.GetProperty("ContactDiscoveryItem").GetProperty("properties");
        Assert.Equal(5, item.GetProperty("phoneNumbers").GetProperty("maxItems").GetInt32());
        Assert.Equal(100, item.GetProperty("clientContactId").GetProperty("maxLength").GetInt32());
        var matchFields = schemas.GetProperty("ContactAccountMatchResult").GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
        Assert.DoesNotContain("phoneNumber", matchFields); Assert.DoesNotContain("organizationId", matchFields); Assert.DoesNotContain("bio", matchFields);
        var direct = paths.GetProperty("/api/v1/conversations/direct").GetProperty("post");
        Assert.Contains("Personal", direct.GetProperty("description").GetString());
        var input = schemas.GetProperty("StartDirectConversationCommand").GetProperty("properties");
        Assert.True(input.TryGetProperty("targetUserId", out _)); Assert.True(input.TryGetProperty("scope", out _));
    }

    [Fact]
    public async Task RequiredEnumSchemaDoesNotInheritNullFromANullableReferenceAndOptionalRoleStillAllowsNull()
    {
        using var client = factory.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        var role = schemas.GetProperty("OrganizationRole");
        Assert.Equal("string", role.GetProperty("type").GetString());
        Assert.False(role.TryGetProperty("nullable", out var requiredNullable) && requiredNullable.GetBoolean());
        Assert.DoesNotContain(role.GetProperty("enum").EnumerateArray(), value => value.ValueKind == JsonValueKind.Null);
        var optional = schemas.GetProperty("AccessContext").GetProperty("properties").GetProperty("activeRole");
        Assert.Equal("string", optional.GetProperty("type").GetString());
        Assert.True(optional.GetProperty("nullable").GetBoolean());
        Assert.Contains(optional.GetProperty("enum").EnumerateArray(), value => value.ValueKind == JsonValueKind.Null);
    }
}
