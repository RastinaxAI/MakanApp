using MakanApp.Domain.Identity;
using MakanApp.Domain.Intelligence;
using Xunit;

namespace MakanApp.UnitTests;

public sealed class Step10DomainTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ConsentNeedsPublicationAndEffectiveTimeAndPreservesFirstPublication()
    {
        var release = TermsRelease.Draft("v1.0", "p-1", "fixture-a", "fixture-b", Now.AddMinutes(2), Now);
        var account = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => TermsAcceptance.Accept(account, release, Now.AddMinutes(3)));
        release.Publish(Now);
        release.Publish(Now.AddMinutes(1));
        Assert.Equal(Now, release.PublishedAtUtc);
        Assert.Throws<InvalidOperationException>(() => TermsAcceptance.Accept(account, release, Now));
        Assert.Throws<InvalidOperationException>(() => TermsAcceptance.Accept(Guid.Empty, release, release.EffectiveAtUtc));
        var accepted = TermsAcceptance.Accept(account, release, release.EffectiveAtUtc);
        Assert.Equal(release.Id, accepted.ReleaseId);
        Assert.Equal(account, accepted.UserId);
        Assert.Equal(release.EffectiveAtUtc, accepted.AcceptedAtUtc);
    }

    [Fact]
    public void LegalPackageRejectsAmbiguousVersionMissingTextOrUnspecifiedClock()
    {
        Assert.Throws<ArgumentException>(() => TermsRelease.Draft("v 1", "v2", "a", "b", Now, Now));
        Assert.Throws<ArgumentException>(() => TermsRelease.Draft("v1", new string('b', 65), "a", "b", Now, Now));
        Assert.Throws<ArgumentException>(() => TermsRelease.Draft("v1", "v2", "a", " ", Now, Now));
        Assert.Throws<ArgumentException>(() => TermsRelease.Draft("v1", "v2", "a", "b", DateTime.SpecifyKind(Now, DateTimeKind.Unspecified), Now));
    }

    [Fact]
    public void RenameDoesNotChangeHistoryOrderAndDeletionCannotBeReversedByRename()
    {
        var conversation = AiConversation.Create(Guid.NewGuid(), Guid.NewGuid(), new byte[32], Now);
        Assert.Null(conversation.Title);
        Assert.Throws<ArgumentException>(() => conversation.Rename("a\u202eb"));
        conversation.Rename("  گفت‌وگو  ");
        Assert.Equal("گفت‌وگو", conversation.Title);
        Assert.Equal(Now, conversation.UpdatedAtUtc);
        conversation.Delete(Now.AddSeconds(1));
        conversation.Delete(Now.AddSeconds(2));
        Assert.Equal(Now.AddSeconds(1), conversation.DeletedAtUtc);
        Assert.Throws<ArgumentException>(() => conversation.Rename("other"));
    }

    [Fact]
    public void OnlyCompletedAssistantResponseOfOwnerCanReceiveFeedback()
    {
        var owner = Guid.NewGuid();
        var turn = AiConversationTurn.ReserveUser(owner, Guid.NewGuid(), Guid.NewGuid(), 1, new byte[32], Now);
        Assert.Throws<InvalidOperationException>(() => AiResponseFeedback.Create(turn, owner, FeedbackRating.Positive, null, Now));
        var answer = turn.Complete("q", "a", Now);
        Assert.Throws<InvalidOperationException>(() => AiResponseFeedback.Create(turn, owner, FeedbackRating.Positive, null, Now));
        Assert.Throws<InvalidOperationException>(() => AiResponseFeedback.Create(answer, Guid.NewGuid(), FeedbackRating.Positive, null, Now));
        var rating = AiResponseFeedback.Create(answer, owner, FeedbackRating.Positive, null, Now);
        Assert.Throws<ArgumentException>(() => rating.Set(FeedbackRating.Negative, "a\0b", Now));
        rating.Set(FeedbackRating.Positive, null, Now.AddSeconds(1));
        Assert.Equal(Now, rating.UpdatedAtUtc);
        rating.Remove(Now.AddSeconds(2));
        rating.Remove(Now.AddSeconds(3));
        Assert.Equal(Now.AddSeconds(2), rating.RemovedAtUtc);
        rating.Set(FeedbackRating.Negative, "نظر", Now.AddSeconds(4));
        Assert.Null(rating.RemovedAtUtc);
        Assert.Equal(answer.Id, rating.ResponseId);
        Assert.Equal("a", answer.Text);
    }
}
