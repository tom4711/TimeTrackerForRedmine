namespace EasyRedmineTool.Desktop.Platform;

using EasyRedmineTool.Core.Services.Interfaces;

using System;

/// <summary>Picks the protected API key storage of the current desktop operating system.</summary>
public static class DesktopSecretStore
{
    /// <summary>Service (macOS) or target prefix (Windows) under which the entries are listed by the system tools.</summary>
    internal const string ServiceName = "Time Tracker for Redmine";

    /// <summary>
    /// The macOS Keychain or the Windows Credential Manager. Null on other systems, which have no
    /// dependable built-in store: the key then stays in the settings file and the app says so.
    /// </summary>
    public static ISecretStore? CreateForCurrentPlatform(string serviceName = ServiceName)
    {
        if (OperatingSystem.IsMacOS()) return new MacKeychainSecretStore(serviceName);
        if (OperatingSystem.IsWindows()) return new WindowsCredentialSecretStore(serviceName);
        return null;
    }
}
