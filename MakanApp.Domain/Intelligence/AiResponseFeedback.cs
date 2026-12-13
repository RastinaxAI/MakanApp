namespace MakanApp.Domain.Intelligence;

public enum FeedbackRating { Positive = 1, Negative = 2 }

public sealed class AiResponseFeedback
{
    private AiResponseFeedback() { }
    public Guid ResponseId { get; private set; }
    public FeedbackRating Rating { get; private set; }
    public string? Comment { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? RemovedAtUtc { get; private set; }

    public static AiResponseFeedback Create(AiConversationTurn response, Guid owner, FeedbackRating rating, string? comment, DateTime now)
    {
        if (response.Role != AiConversationTurnRole.Assistant || !response.IsCompleted || response.OwnerUserId != owner)
            throw new InvalidOperationException("پاسخ کامل متعلق به مالک لازم است.");
        var result = new AiResponseFeedback { ResponseId = response.Id };
        result.Set(rating, comment, now);
        return result;
    }

    public void Set(FeedbackRating rating, string? comment, DateTime now)
    {
        if (now.Kind != DateTimeKind.Utc || !Enum.IsDefined(rating) ||
            comment is not null && !AiConversation.ValidLabel(comment, 1000))
            throw new ArgumentException("نظر معتبر نیست.");
        if (Rating == rating && Comment == comment && RemovedAtUtc is null) return;
        Rating = rating;
        Comment = comment;
        UpdatedAtUtc = now;
        RemovedAtUtc = null;
    }

    public void Remove(DateTime now)
    {
        if (now.Kind != DateTimeKind.Utc) throw new ArgumentException("زمان باید UTC باشد.");
        RemovedAtUtc ??= now;
    }
}
