namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Services.Interfaces;

public static class RedmineLinks
{
    public static string BuildIssueUrl(string baseUrl, int issueId)
    {
        // The built-in demo has no web pages to open.
        if (Api.DemoMode.IsDemo(baseUrl) || !Configuration.ServerAddress.TryNormalize(baseUrl, out var address))
        {
            return string.Empty;
        }

        return $"{address.TrimEnd('/')}/issues/{issueId}";
    }

    /// <summary>False when the ticket's page could not be opened, for example without a default browser.</summary>
    public static bool TryOpenIssue(this ILinkOpener links, string baseUrl, int issueId)
    {
        var url = BuildIssueUrl(baseUrl, issueId);
        return string.IsNullOrWhiteSpace(url) || links.TryOpen(url);
    }
}
