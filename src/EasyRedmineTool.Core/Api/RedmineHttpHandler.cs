namespace EasyRedmineTool.Core.Api;

/// <summary>Handler settings every platform needs for the Redmine client.</summary>
public static class RedmineHttpHandler
{
    /// <summary>
    /// Following a redirect turns a POST into a GET, so a booking would look successful without being created.
    /// It would also send the API key header to whatever address the server names.
    /// </summary>
    public static void DisableRedirects(HttpMessageHandler handler)
    {
        switch (handler)
        {
            case SocketsHttpHandler sockets:
                sockets.AllowAutoRedirect = false;
                break;
            case HttpClientHandler client:
                client.AllowAutoRedirect = false;
                break;
            default:
                throw new NotSupportedException($"Redirects cannot be disabled for {handler?.GetType().Name ?? "null"}.");
        }
    }
}
