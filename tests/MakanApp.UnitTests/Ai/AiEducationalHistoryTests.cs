using MakanApp.Domain.Intelligence;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class AiEducationalHistoryTests
{
    [Fact]
    public void PinsAccumulateWithoutDuplicatingOrLosingEarlierAuthorizedClasses()
    {
        var now = DateTime.UtcNow; var conversation = AiConversation.Create(Guid.NewGuid(), Guid.NewGuid(), new byte[32], now);
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); conversation.BindEducationalClasses([a], now); conversation.BindEducationalClasses([b, a], now);
        Assert.Equal(new[] { a, b }.Order(), conversation.EducationalClassIds); Assert.Equal(2, conversation.EducationalClassIds.Count);
    }
    [Fact]
    public void InvalidOrUnboundedPinsCannotSilentlyReplaceHistoricalScope()
    {
        var now = DateTime.UtcNow; var conversation = AiConversation.Create(Guid.NewGuid(), Guid.NewGuid(), new byte[32], now);
        var pins = Enumerable.Range(0, 60).Select(_ => Guid.NewGuid()).ToArray(); conversation.BindEducationalClasses(pins, now);
        Assert.Throws<ArgumentException>(() => conversation.BindEducationalClasses([Guid.Empty], now));
        Assert.Throws<ArgumentException>(() => conversation.BindEducationalClasses([Guid.NewGuid()], now));
        Assert.Equal(pins.Order(), conversation.EducationalClassIds);
    }
}
