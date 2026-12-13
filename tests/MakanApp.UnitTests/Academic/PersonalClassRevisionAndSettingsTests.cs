using MakanApp.Domain.Academic;
using Xunit;

namespace MakanApp.UnitTests.Academic;

public sealed class PersonalClassRevisionAndSettingsTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc);
    private static PersonalClassRequest Draft() => PersonalClassRequest.Create(Guid.NewGuid(), Guid.NewGuid(),
        new string('A', 64), "ادبیات", "نوشتن", "متن اصلی", 12, Guid.NewGuid(), Guid.NewGuid(), Now, "قواعد اولیه");

    [Fact]
    public void PersonalClassSnapshotFollowsOnlyEffectiveSubmissions()
    {
        var request = Draft();
        Assert.Throws<InvalidOperationException>(() => PersonalClassRequestRevision.Capture(request));
        request.Edit("نگارش", request.Purpose, request.Description, 14, request.SuggestedManagerUserId, request.SuggestedTeacherUserId, Now);
        Assert.Null(request.LatestSubmittedRevisionNumber);
        Assert.True(request.Submit(Now));
        var first = PersonalClassRequestRevision.Capture(request);
        Assert.False(request.Submit(Now));
        request.BeginReview(Now);
        Assert.True(first.Matches(request));
        request.Decide(PersonalClassRequestStatus.NeedsChanges, Guid.NewGuid(), "اصلاح ظرفیت", Now);
        request.Edit("داستان", "هدف دوم", null, 8, null, null, Now);
        Assert.False(first.Matches(request));
        Assert.Equal(1, request.LatestSubmittedRevisionNumber);
        Assert.True(request.Submit(Now.AddSeconds(1)));
        var second = PersonalClassRequestRevision.Capture(request);
        Assert.Equal(first.RequestId, second.RequestId);
        Assert.Equal(2, second.RevisionNumber);
        Assert.Equal("نگارش", first.Title);
        Assert.Equal(14, first.SuggestedCapacity);
        Assert.NotNull(first.SuggestedTeacherUserId);
        Assert.Null(second.SuggestedTeacherUserId);
        Assert.True(second.Matches(request));
    }

    [Fact]
    public void PersonalClassSettingsRespectLifecycleAndNeverMutateFormation()
    {
        var request = Draft();
        request.Submit(Now);
        var classroom = PersonalClass.FromApproval(request, Now);
        Assert.Equal(request.Description, classroom.Description);
        Assert.Equal("قواعد اولیه", classroom.Rules);
        Assert.Throws<InvalidOperationException>(() => classroom.ChangeSettings("تازه", "هدف", null, null, Now));
        classroom.RecordProvisioning(false);
        Assert.Throws<InvalidOperationException>(() => classroom.ChangeSettings("تازه", "هدف", null, null, Now));
        classroom.RecordProvisioning(true);
        var later = Now.AddMinutes(2);
        Assert.Equal(new[] { "Title", "Purpose", "Description", "Rules" },
            classroom.ChangeSettings(" تازه ", " هدف ", " ", " مشارکت ", later));
        Assert.Equal("ادبیات", request.Title);
        Assert.Equal("تازه", classroom.Title);
        Assert.Equal("مشارکت", classroom.Rules);
        Assert.Null(classroom.Description);
        Assert.Empty(classroom.ChangeSettings("تازه", "هدف", null, "مشارکت", later.AddMinutes(1)));
        Assert.Equal(later, classroom.SettingsUpdatedAtUtc);
        Assert.Throws<ArgumentException>(() => classroom.ChangeSettings("تازه", "هدف", null, null, Now));
        Assert.NotNull(classroom.Rules);
        Assert.Equal(new[] { "Rules" }, classroom.ChangeSettings("تازه", "هدف", null, null, later.AddMinutes(2)));
        Assert.Null(classroom.Rules);
    }

    [Theory]
    [InlineData(0, 1, 0, 0)]
    [InlineData(201, 1, 0, 0)]
    [InlineData(1, 0, 0, 0)]
    [InlineData(1, 2001, 0, 0)]
    [InlineData(1, 1, 4001, 0)]
    [InlineData(1, 1, 0, 4001)]
    public void PersonalClassSettingsInvalidContentIsAtomic(int title, int purpose, int description, int rules)
    {
        var classroom = PersonalClass.Create(Guid.NewGuid(), "قدیمی", Guid.NewGuid(), Now);
        Assert.Throws<ArgumentException>(() => classroom.ChangeSettings(new string('t', title), new string('p', purpose),
            new string('d', description), new string('r', rules), Now));
        Assert.Equal("قدیمی", classroom.Title);
        Assert.Null(classroom.SettingsUpdatedAtUtc);
        Assert.Null(classroom.Purpose);
        Assert.Null(classroom.Rules);
    }
}
