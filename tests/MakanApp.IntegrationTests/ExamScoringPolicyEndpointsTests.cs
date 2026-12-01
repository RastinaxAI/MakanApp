using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using MakanApp.Application.Assessment;
using MakanApp.Domain.Assessment;
using Xunit;

namespace MakanApp.IntegrationTests;

public sealed partial class ExamEndpointsTests
{
    [Fact]
    public async Task ExamScoringNewDraftBoundariesReturnSafeStableErrorsWithoutPersistingInvalidScores()
    {
        using var client = _factory.CreateClient(); var manager = await CreateManagerAsync(client);
        var academicClass = await _factory.CreateAcademicClassAsync(manager.OrganizationId);
        foreach (var value in new[] { -1m, 0m, 0.001m, 0.01m, 0.99m, 100.01m, 101m, 10.123m, decimal.MaxValue })
        {
            using var invalid = await client.PostAsJsonAsync($"/api/v1/academic/classes/{academicClass.ClassId}/exams", NewDraftCommand(maxScore: value), JsonOptions);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(AssessmentErrorCodes.ExamMaxScoreInvalid, await ReadProblemCodeAsync(invalid));
            var json = await invalid.Content.ReadAsStringAsync(); Assert.Contains("correlationId", json); Assert.Contains("traceId", json);
            Assert.DoesNotContain("StackTrace", json, StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("SqlException", json, StringComparison.OrdinalIgnoreCase);
        }
        foreach (var value in new[] { 1m, 17.25m, 99.99m, 100m })
            Assert.Equal(value, (await CreateDraftAsync(client, academicClass.ClassId, value)).MaxScore);
    }
    [Fact]
    public async Task ExamScoringMalformedJsonNeverBecomesInternalServerError()
    {
        using var client = _factory.CreateClient(); var manager = await CreateManagerAsync(client);
        var academicClass = await _factory.CreateAcademicClassAsync(manager.OrganizationId);
        foreach (var score in new[] { "null", "\"NaN\"", "\"Infinity\"", "{}", "1e1000" })
        {
            using var body = new StringContent("{\"title\":\"fixture\",\"maxScore\":" + score + "}", Encoding.UTF8, "application/json");
            using var invalid = await client.PostAsync($"/api/v1/academic/classes/{academicClass.ClassId}/exams", body);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode); Assert.Equal("REQUEST_INVALID", await ReadProblemCodeAsync(invalid));
        }
    }
    [Fact]
    public async Task ExamScoringWeightAndCeilingUpdatesAreAtomicAndDoNotRewritePublishedVersion()
    {
        using var client = _factory.CreateClient(); var manager = await CreateManagerAsync(client);
        var academicClass = await _factory.CreateAcademicClassAsync(manager.OrganizationId);
        var draft = await CreateDraftAsync(client, academicClass.ClassId, 20);
        foreach (var score in new[] { -1m, 0m, 0.001m, 20.01m, 10.123m })
        {
            using var invalid = await client.PostAsJsonAsync($"/api/v1/academic/exams/{draft.Id}/questions",
                new AddExamQuestionCommand(1, ExamQuestionType.Descriptive, "پرسش", score, null, draft.VersionRowVersion), JsonOptions);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode); Assert.Equal(AssessmentErrorCodes.ExamQuestionScoreInvalid, await ReadProblemCodeAsync(invalid));
        }
        var first = await AddDescriptiveQuestionAsync(client, draft, score: 17.25m);
        var question = Assert.Single(first.Questions);
        foreach (var score in new[] { 0m, 20.01m, 10.123m })
        {
            using var invalid = await client.PatchAsJsonAsync($"/api/v1/academic/exams/{draft.Id}/questions/{question.Id}",
                new UpdateExamQuestionCommand(question.Order, question.Type, question.Prompt, score, null, first.VersionRowVersion, question.RowVersion), JsonOptions);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(AssessmentErrorCodes.ExamQuestionScoreInvalid, await ReadProblemCodeAsync(invalid));
        }
        using (var lowered = await client.PatchAsJsonAsync($"/api/v1/academic/exams/{draft.Id}", NewUpdateCommand(first) with { MaxScore = 10 }, JsonOptions))
        { Assert.Equal(HttpStatusCode.BadRequest, lowered.StatusCode); Assert.Equal(AssessmentErrorCodes.ExamMaxScoreInvalid, await ReadProblemCodeAsync(lowered)); }
        var second = await AddDescriptiveQuestionAsync(client, first, order: 2, score: 2.75m);
        using (var stale = await client.PatchAsJsonAsync($"/api/v1/academic/exams/{draft.Id}", NewUpdateCommand(first), JsonOptions))
            Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        var published = await PublishAsync(client, second); Assert.Equal(20, published.MaxScore);
        using var mutate = await client.PatchAsJsonAsync($"/api/v1/academic/exams/{draft.Id}", NewUpdateCommand(published) with { MaxScore = 100 }, JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, mutate.StatusCode); Assert.Equal(AssessmentErrorCodes.ExamVersionLocked, await ReadProblemCodeAsync(mutate));
    }
}
