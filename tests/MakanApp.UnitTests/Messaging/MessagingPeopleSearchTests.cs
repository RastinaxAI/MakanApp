using MakanApp.Application.Messaging;
using Xunit;

namespace MakanApp.UnitTests.Messaging;

public sealed class MessagingPeopleSearchTests
{
    [Theory]
    [InlineData("  @Test_User ", "Test_User")]
    [InlineData("علي كاظمي", "علی کاظمی")]
    [InlineData(" علی   کاظمی ", "علی کاظمی")]
    [InlineData("علی\u200cرضا", "علی رضا")]
    [InlineData("\tعلی\r\nکاظمی", "علی کاظمی")]
    [InlineData(null, "")]
    public void NormalizesSearchWithoutChangingStoredIdentity(string? query, string expected) => Assert.Equal(expected, MessagingPeopleSearch.Normalize(query));
}
