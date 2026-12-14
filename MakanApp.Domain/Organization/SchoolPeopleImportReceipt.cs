namespace MakanApp.Domain.Organization;

public sealed class SchoolPeopleImportReceipt
{
    private SchoolPeopleImportReceipt() { }

    public Guid OrganizationId { get; private set; }
    public Guid ActorUserId { get; private set; }
    public Guid ClientOperationId { get; private set; }
    public string RequestHash { get; private set; } = string.Empty;
    public string ResultJson { get; private set; } = string.Empty;
    public DateTime CompletedAtUtc { get; private set; }

    public static SchoolPeopleImportReceipt Record(Guid school, Guid actor, Guid operation, string requestHash,
        string resultJson, DateTime now) => new()
    {
        OrganizationId = school, ActorUserId = actor, ClientOperationId = operation,
        RequestHash = requestHash, ResultJson = resultJson, CompletedAtUtc = now
    };
}
