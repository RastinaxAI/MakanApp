namespace MakanApp.Domain.Identity;

public sealed class OtpDispatchReservation
{
    private OtpDispatchReservation() { }

    public Guid Id { get; private set; }
    public string RecipientKey { get; private set; } = string.Empty;
    public DateTime ReservedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }

    public static OtpDispatchReservation Create(string recipientKey, DateTime now, TimeSpan window)
    {
        if (recipientKey.Length != 64 || !recipientKey.All(Uri.IsHexDigit) || window <= TimeSpan.Zero)
            throw new ArgumentException("کلید یا بازهٔ رزرو ارسال نامعتبر است.");
        return new() { Id = Guid.NewGuid(), RecipientKey = recipientKey, ReservedAtUtc = now, ExpiresAtUtc = now + window };
    }
}
