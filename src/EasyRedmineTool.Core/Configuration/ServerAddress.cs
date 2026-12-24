namespace EasyRedmineTool.Core.Configuration;

using EasyRedmineTool.Core.Api;

/// <summary>Checks the address the user typed and completes a missing scheme.</summary>
public static class ServerAddress
{
    private const string SchemeSeparator = "://";

    /// <summary>
    /// Leaves an address that already works as typed, because the identity of a saved connection depends on it.
    /// </summary>
    public static bool TryNormalize(string? input, out string address)
    {
        address = (input ?? string.Empty).Trim();
        if (address.Length == 0)
        {
            return false;
        }

        if (DemoMode.IsDemo(address))
        {
            return true;
        }

        if (!address.Contains(SchemeSeparator, StringComparison.Ordinal))
        {
            address = Uri.UriSchemeHttps + SchemeSeparator + address;
        }

        return Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && uri.Host.Length > 0
            && uri.Query.Length == 0
            && uri.Fragment.Length == 0;
    }

    /// <summary>True when the API key would travel unencrypted.</summary>
    public static bool IsInsecure(string? input) =>
        (input ?? string.Empty).TrimStart().StartsWith(Uri.UriSchemeHttp + SchemeSeparator, StringComparison.OrdinalIgnoreCase);
}
