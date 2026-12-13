namespace MakanApp.Domain.Identity;

// فعالیت عمر نشست و نسخهٔ امنیتی آن را تغییر نمی‌دهد.
public sealed class SessionActivity
{
    private SessionActivity() { }
    public Guid SessionId { get; private set; }
    public DateTime LastActivityAtUtc { get; private set; }
}
