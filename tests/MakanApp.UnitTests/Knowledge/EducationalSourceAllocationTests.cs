using MakanApp.Domain.Knowledge;
using Xunit;

namespace MakanApp.UnitTests.Knowledge;

public sealed class EducationalSourceAllocationTests
{
    [Fact]
    public void SourceAllocationRegrantUsesSameIdentityAndRequiresExplicitVersion()
    {
        var clock = new DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc);
        var actor = Guid.NewGuid();
        var cls = Guid.NewGuid();
        var row = EducationalSourceAllocation.Create(Guid.NewGuid(), Guid.NewGuid(), SourceAllocationTarget.Class, cls, 1, actor, clock);
        var identity = row.Id;
        Assert.Equal(cls, row.ClassId);
        Assert.Null(row.CourseId);
        row.Revoke(actor, clock.AddMinutes(1));
        row.Revoke(Guid.NewGuid(), clock.AddMinutes(2));
        Assert.Equal(actor, row.RevokedByUserId);
        Assert.Throws<ArgumentException>(() => row.Assign(0, actor, clock.AddMinutes(3)));
        Assert.Equal(1, row.SourceVersion);
        row.Assign(2, actor, clock.AddMinutes(3));
        Assert.Equal(identity, row.Id);
        Assert.Null(row.RevokedAtUtc);
        Assert.Equal(2, row.SourceVersion);
    }
}
