namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Diagnostics;

using System.Diagnostics;

public static class RedmineLinks
{
    /// <summary>
    /// Opens a URL with the platform's handler. Platforms without shell execution (iOS) replace this at startup.
    /// </summary>
    public static Action<string> UrlOpener { get; set; } = url => Process.Start(new ProcessStartInfo
    {
        FileName = url,
        UseShellExecute = true,
    });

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
    public static bool OpenIssueInBrowser(string baseUrl, int issueId)
    {
        var url = BuildIssueUrl(baseUrl, issueId);
        return string.IsNullOrWhiteSpace(url) || TryOpen(url);
    }

    public static bool TryOpen(string target)
    {
        try
        {
            UrlOpener(target);
            return true;
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
            return false;
        }
    }
}
