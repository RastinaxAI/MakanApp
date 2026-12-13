namespace MakanApp.Application.Identity;

public interface ISessionActivityRecorder
{
    Task RecordAsync(SessionIdentity session, CancellationToken ct);
}
