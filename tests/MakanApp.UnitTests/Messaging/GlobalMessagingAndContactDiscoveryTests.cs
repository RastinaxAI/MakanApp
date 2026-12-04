using MakanApp.Application.Messaging;
using MakanApp.Application.Organization;
using MakanApp.Domain.Identity;
using MakanApp.Domain.Messaging;
using MakanApp.Domain.Organization;
using Xunit;

namespace MakanApp.UnitTests.Messaging;

public sealed class GlobalMessagingAndContactDiscoveryTests
{
    public static IEnumerable<object[]> RolePairs() =>
        from sender in new[] { "Ordinary", "Student", "Teacher", "Parent", "Manager" }
        from receiver in new[] { "Ordinary", "Student", "Teacher", "Parent", "Manager" }
        select new object[] { sender, receiver };

    [Theory]
    [MemberData(nameof(RolePairs))]
    public void GlobalPersonalDirectIgnoresRoleEnrollmentAndSelectedOrganization(string sender, string receiver)
    {
        var facts = Facts(sender, receiver);
        var policy = new CommunicationEligibilityPolicy();
        Assert.True(policy.CanStartOrSend(facts, MessagingEligibilityOperation.Start));
        Assert.True(policy.CanStartOrSend(facts, MessagingEligibilityOperation.Send));
        Assert.False(policy.CanStartOrSend(facts with { TargetAllowsPersonalDirect = false }, MessagingEligibilityOperation.Start));
        Assert.False(policy.CanStartOrSend(facts with { OrganizationId = Guid.NewGuid() }, MessagingEligibilityOperation.Send));
    }

    [Theory]
    [InlineData("suspended-sender")]
    [InlineData("suspended-recipient")]
    [InlineData("missing-sender")]
    [InlineData("missing-recipient")]
    [InlineData("self")]
    public void GlobalAccessKeepsValidIdentityAndAccountStatusGuards(string state)
    {
        var facts = Facts("Ordinary", "Ordinary");
        facts = state switch
        {
            "suspended-sender" => facts with { ActorAccountAvailable = false },
            "suspended-recipient" => facts with { TargetAccountAvailable = false },
            "missing-sender" => facts with { ActorUserId = Guid.Empty },
            "missing-recipient" => facts with { TargetUserId = Guid.Empty },
            _ => facts with { TargetUserId = facts.ActorUserId }
        };
        Assert.False(new CommunicationEligibilityPolicy().CanStartOrSend(facts, MessagingEligibilityOperation.Start));
    }

    [Fact]
    public void BatchCanonicalizesIranianFormatsAndDeduplicatesWithinAndAcrossContactsWithoutGuessingCountry()
    {
        var batch = ContactDiscoveryBatch.Normalize(new(Guid.NewGuid(),
        [new("one", ["09123456789", "+989123456789", "989123456789", "00989123456789", null]),
         new("two", ["۰۹۱۲۳۴۵۶۷۸۹", "٠٩١٢٣٤٥٦٧٨٩", "+44 (7911) 123456", "00447911123456", "07911123456"])]));
        Assert.Equal(new[] { "+989123456789", "+447911123456" }, batch.PhoneNumbers);
        Assert.Single(batch.Contacts[0].PhoneNumbers);
        Assert.Equal(2, batch.Contacts[1].PhoneNumbers.Count);
        Assert.All(batch.Contacts, item => Assert.Equal(1, item.InvalidPhoneCount));
    }

    [Theory]
    [InlineData("device")]
    [InlineData("empty")]
    [InlineData("oversize")]
    [InlineData("null-contacts")]
    [InlineData("null-item")]
    [InlineData("duplicate-id")]
    [InlineData("empty-id")]
    [InlineData("long-id")]
    [InlineData("control-id")]
    [InlineData("empty-phones")]
    [InlineData("null-phones")]
    [InlineData("too-many-phones")]
    public void BatchRejectsInvalidEnvelopeWithoutPartialSideEffects(string state)
    {
        var item = new ContactDiscoveryItem("contact-1", ["09123456789"]);
        var command = new ResolvePeopleBatchCommand(Guid.NewGuid(), [item]);
        command = state switch
        {
            "device" => command with { DeviceId = Guid.Empty },
            "empty" => command with { Contacts = [] },
            "oversize" => command with { Contacts = Enumerable.Range(0, 101).Select(i => item with { ClientContactId = i.ToString() }).ToArray() },
            "null-contacts" => command with { Contacts = null! },
            "null-item" => command with { Contacts = [null!] },
            "duplicate-id" => command with { Contacts = [item, item] },
            "empty-id" => command with { Contacts = [item with { ClientContactId = " " }] },
            "long-id" => command with { Contacts = [item with { ClientContactId = new string('a', 101) }] },
            "control-id" => command with { Contacts = [item with { ClientContactId = "line\nbreak" }] },
            "empty-phones" => command with { Contacts = [item with { PhoneNumbers = [] }] },
            "null-phones" => command with { Contacts = [item with { PhoneNumbers = null! }] },
            _ => command with { Contacts = [item with { PhoneNumbers = Enumerable.Repeat<string?>("09123456789", 6).ToArray() }] }
        };
        Assert.Equal(MessagingErrorCodes.PeopleResolveInvalid,
            Assert.Throws<MessagingException>(() => ContactDiscoveryBatch.Normalize(command)).Code);
    }

    [Fact]
    public void BatchSupportsFullBoundAndCountsInvalidNumbersWithoutReturningOriginalInput()
    {
        var entries = Enumerable.Range(0, 100).Select(i => new ContactDiscoveryItem($"contact-{i}",
            Enumerable.Range(0, 5).Select(j => (string?)$"+9891{(80000000 + i * 5 + j):D8}").ToArray())).ToArray();
        var batch = ContactDiscoveryBatch.Normalize(new(Guid.NewGuid(), entries));
        Assert.Equal(100, batch.Contacts.Count);
        Assert.Equal(500, batch.PhoneNumbers.Count);
        var invalid = ContactDiscoveryBatch.Normalize(new(Guid.NewGuid(), [new("invalid", ["not-phone", new string('9', 81), "9123456789"])]));
        Assert.Empty(invalid.PhoneNumbers);
        Assert.Equal(3, Assert.Single(invalid.Contacts).InvalidPhoneCount);
    }

    [Theory]
    [InlineData("0912\u00a03456789")]
    [InlineData("0912\u202f3456789")]
    public void CommonNonBreakingPhoneSeparatorsUseTheCentralNormalizer(string value)
    {
        Assert.True(MakanApp.Application.Identity.PhoneNumberNormalizer.TryNormalize(value, out var phone));
        Assert.Equal("+989123456789", phone);
    }
    private static CommunicationEligibilityFacts Facts(string sender, string recipient)
    {
        OrganizationRole? Role(string value) => Enum.TryParse<OrganizationRole>(value, out var role) ? role : null;
        var actor = Guid.NewGuid(); var target = Guid.NewGuid(); var actorRole = Role(sender); var targetRole = Role(recipient);
        var context = new AccessContext(actor, actor, Guid.NewGuid(), WorkspaceType.Organization, Guid.NewGuid(),
            Guid.NewGuid(), actorRole, null);
        return new(actor, target, ConversationScope.Personal, null, context, true, true,
            CommunicationAgeCategory.Unknown, CommunicationAgeCategory.Minor, true, false,
            actorRole.HasValue, actorRole.HasValue, targetRole.HasValue,
            targetRole.HasValue ? new HashSet<OrganizationRole> { targetRole.Value } : new HashSet<OrganizationRole>(),
            false, false, false, false);
    }
}
