namespace MakanApp.Application.Messaging;

public static class MessagingPeopleSearch
{
    public static string Normalize(string? value)
    {
        var normalized = (value ?? string.Empty).Trim();
        if (normalized.StartsWith('@')) normalized = normalized[1..].Trim();
        normalized = normalized.Replace('ي', 'ی').Replace('ك', 'ک').Replace('\u200c', ' ');
        return string.Join(" ", normalized.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
