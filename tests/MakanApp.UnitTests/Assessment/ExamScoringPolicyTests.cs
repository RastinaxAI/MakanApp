using System.Globalization;
using MakanApp.Domain.Assessment;
using Xunit;

namespace MakanApp.UnitTests.Assessment;

public sealed class ExamScoringPolicyTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    [Theory]
    [InlineData("-1")][InlineData("0")][InlineData("0.001")][InlineData("0.01")][InlineData("0.99")]
    [InlineData("100.01")][InlineData("101")][InlineData("10.123")][InlineData("9999999.99")]
    public void NewVersionRejectsInvalidCeilingWithoutRounding(string value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Version(Decimal(value)));

    [Theory]
    [InlineData("1")][InlineData("17.25")][InlineData("99.99")][InlineData("100")]
    public void NewVersionPreservesExactValidCeiling(string value) => Assert.Equal(Decimal(value), Version(Decimal(value)).MaxScore);

    [Theory]
    [InlineData("-1")][InlineData("0")][InlineData("0.001")][InlineData("20.01")][InlineData("10.123")]
    public void QuestionWeightMustFitCurrentVersion(string value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Version(20).ValidateQuestionScore(Decimal(value)));

    [Theory]
    [InlineData("0.01")][InlineData("0.99")][InlineData("1")][InlineData("17.25")][InlineData("20")]
    public void QuestionWeightKeepsExactDecimalPrecision(string value)
    {
        var version = Version(20); var score = Decimal(value);
        version.ValidateQuestionScore(score); Assert.Equal(score, Question(version, score).Score);
    }
    [Fact]
    public void LoweringDraftCeilingCannotInvalidateExistingQuestion()
    {
        var version = Version(20); var question = Question(version, 17.25m);
        Assert.Throws<ArgumentOutOfRangeException>(() => version.ValidateQuestionScores([question], 10));
        Assert.Equal(20, version.MaxScore); Assert.Equal(17.25m, question.Score);
    }
    [Theory][InlineData("19.99")][InlineData("20.01")]
    public void PublishRequiresExactSum(string sum)
    {
        var version = Version(20); var score = Decimal(sum);
        var questions = new[] { Question(version, score - 1, 1), Question(version, 1, 2) };
        Assert.Throws<ExamScoreTotalInvalidException>(() => version.Publish(questions, Now));
    }
    [Fact]
    public void PublishDecimalWeightsAndNextVersionDoNotMutateHistory()
    {
        var version = Version(20); var questions = new[] { Question(version, 17.25m, 1), Question(version, 2.75m, 2) };
        version.Publish(questions, Now); var next = version.CreateNextDraft(2, Guid.NewGuid(), Now.AddMinutes(1));
        next.UpdateDraft("نسخه جدید", null, Now, Now.AddHours(1), 30, 1, 100, ExamRandomizationPolicy.None, Now.AddMinutes(1));
        Assert.Equal(20, version.MaxScore); Assert.Equal(100, next.MaxScore); Assert.True(version.IsPublished);
    }
    [Theory]
    [InlineData("-1")][InlineData("0.001")][InlineData("20.01")][InlineData("10.123")]
    public void AwardRejectsOutOfRangeOrInvalidPrecision(string value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ExamQuestionGrade.ValidateAwardedScore(Decimal(value), 20));
    [Theory][InlineData("0")][InlineData("0.01")][InlineData("17.25")][InlineData("20")]
    public void AwardAllowsZeroAndExactDecimals(string value) => ExamQuestionGrade.ValidateAwardedScore(Decimal(value), 20);
    [Fact]
    public void ExistingHistoricalScaleCanStillBeGradedWithoutRewritingIt() => ExamQuestionGrade.ValidateAwardedScore(125.25m, 200);
    private static decimal Decimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
    private static ExamVersion Version(decimal maxScore) => ExamVersion.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), 1,
        "آزمون", null, Now, Now.AddHours(1), 30, 1, maxScore, ExamRandomizationPolicy.None, Guid.NewGuid(), Now);
    private static QuestionVersion Question(ExamVersion version, decimal score, int order = 1) => QuestionVersion.CreateDraft(
        version.Scope, version.Id, order, ExamQuestionType.Descriptive, "پرسش", score, null, Now);
}
