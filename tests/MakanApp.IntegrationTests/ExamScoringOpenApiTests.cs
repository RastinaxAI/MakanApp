using System.Text.Json;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class ExamEndpointsTests
{
    [Fact]
    public async Task ExamScoringOpenApiMatchesNewScaleWithoutChangingAssignmentScale()
    {
        using var client = _factory.CreateClient(); using var response = await client.GetAsync("/openapi/v1.json"); response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        foreach (var name in new[] { "CreateExamDraftCommand", "UpdateExamDraftCommand" })
        { var score = schemas.GetProperty(name).GetProperty("properties").GetProperty("maxScore"); Assert.Equal(1, score.GetProperty("minimum").GetDecimal()); Assert.Equal(100, score.GetProperty("maximum").GetDecimal()); Assert.Equal(.01m, score.GetProperty("multipleOf").GetDecimal()); }
        foreach (var name in new[] { "AddExamQuestionCommand", "UpdateExamQuestionCommand" })
        { var score = schemas.GetProperty(name).GetProperty("properties").GetProperty("score"); Assert.Equal(.01m, score.GetProperty("minimum").GetDecimal()); Assert.Equal(100, score.GetProperty("maximum").GetDecimal()); }
        Assert.Equal(MakanApp.Domain.Assessment.AssignmentVersion.MaximumScoreValue, schemas.GetProperty("CreateAssignmentDraftCommand").GetProperty("properties").GetProperty("maxScore").GetProperty("maximum").GetDecimal());
    }
}
