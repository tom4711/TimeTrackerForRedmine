namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Localization;

/// <summary>
/// The only error the API client reports. A cancellation by the caller stays an
/// <see cref="OperationCanceledException"/>, because it only means that a newer request took over.
/// </summary>
public sealed class RedmineApiException(string endpoint, Exception? innerException = null) : Exception(endpoint, innerException)
{
    public string Endpoint { get; } = endpoint;

    /// <summary>Null when no answer arrived.</summary>
    public int? StatusCode { get; init; }

    public LocalizedMessage StatusText { get; init; }

    /// <summary>What Redmine objected to, in its own words.</summary>
    public IReadOnlyList<LocalizedMessage> Errors { get; init; } = [];

    /// <summary>The app's own explanation, such as where a redirect leads.</summary>
    public LocalizedMessage Detail { get; init; }

    /// <summary>True when the server may have carried out the request although it was not confirmed.</summary>
    public bool MayHaveBeenProcessed { get; init; }

    /// <summary>The shortest text that tells the user what went wrong.</summary>
    public LocalizedMessage Reason => this switch
    {
        { Errors.Count: > 0 } => LocalizedMessage.Join(Errors),
        { Detail.IsEmpty: false } => Detail,
        _ => LocalizedMessage.Literal($"{StatusCode} {StatusText}".Trim())
    };

    public override string Message
    {
        get
        {
            if (StatusCode is null)
            {
                return Reason.Render();
            }

            var status = $"{StatusCode} {StatusText}".Trim();
            var summary = LocalizedMessage.FromKey(TextKeys.ApiRequestFailed, status, Endpoint).Render();
            return Errors.Count == 0 && Detail.IsEmpty ? summary : $"{summary} — {Reason}";
        }
    }

    internal static RedmineApiException Timeout(string endpoint, Exception innerException) => new(endpoint, innerException)
    {
        Detail = LocalizedMessage.FromKey(TextKeys.ApiTimeout),
        MayHaveBeenProcessed = true
    };

    /// <summary>A lost connection says nothing about whether the server already saved a change.</summary>
    internal static RedmineApiException Unreachable(string endpoint, Exception innerException) => new(endpoint, innerException)
    {
        Detail = LocalizedMessage.FromException(innerException),
        MayHaveBeenProcessed = innerException is not HttpRequestException
        {
            HttpRequestError: HttpRequestError.NameResolutionError
                or HttpRequestError.ConnectionError
                or HttpRequestError.SecureConnectionError
                or HttpRequestError.ProxyTunnelError
        }
    };
}
