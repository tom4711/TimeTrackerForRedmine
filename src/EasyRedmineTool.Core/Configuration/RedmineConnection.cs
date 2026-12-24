namespace EasyRedmineTool.Core.Configuration;

using EasyRedmineTool.Core.Api;

/// <summary>The server and the key that every request needs. The text form never contains the key.</summary>
public sealed class RedmineConnection(string? baseUrl, string? apiKey)
{
    /// <summary>The address as typed; it may be empty or unusable.</summary>
    public string BaseUrl { get; } = (baseUrl ?? string.Empty).Trim();

    public string ApiKey { get; } = apiKey ?? string.Empty;

    /// <summary>The checked address requests are relative to, or null when no request can use it.</summary>
    public Uri? Address { get; } = ServerAddress.TryNormalize(baseUrl, out var address)
        && Uri.TryCreate(address.TrimEnd('/') + "/", UriKind.Absolute, out var uri)
            ? uri
            : null;

    /// <summary>Changes with the address and the key; the same for spellings of the same address.</summary>
    public string Id => field ??= ConnectionIdentity.Get(BaseUrl, ApiKey);

    public bool IsDemo => DemoMode.IsDemo(BaseUrl);

    public override string ToString() => BaseUrl;
}
