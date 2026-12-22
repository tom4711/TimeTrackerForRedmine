namespace EasyRedmineTool.Desktop.Platform;

using EasyRedmineTool.Core.Services.Interfaces;

using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

/// <summary>
/// Generic-password items in the user's login Keychain. Uses the SecKeychain calls because, unlike the
/// data protection Keychain, they need no entitlements for an app distributed outside the App Store.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed class MacKeychainSecretStore(string serviceName) : ISecretStore
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const int Success = 0;
    private const int ItemNotFound = -25300;

    private readonly byte[] _service = Encoding.UTF8.GetBytes(serviceName);

    public string? Get(string key)
    {
        var account = Encoding.UTF8.GetBytes(key);
        var status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)_service.Length, _service,
            (uint)account.Length, account, out var length, out var data, IntPtr.Zero);
        if (status == ItemNotFound) return null;
        Ensure(status, "read");
        try
        {
            var bytes = new byte[length];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally { _ = SecKeychainItemFreeContent(IntPtr.Zero, data); }
    }

    public void Set(string key, string value)
    {
        var account = Encoding.UTF8.GetBytes(key);
        var secret = Encoding.UTF8.GetBytes(value);
        var status = Find(account, out var item);
        if (status == ItemNotFound)
        {
            Ensure(SecKeychainAddGenericPassword(IntPtr.Zero, (uint)_service.Length, _service,
                (uint)account.Length, account, (uint)secret.Length, secret, IntPtr.Zero), "write");
            return;
        }

        Ensure(status, "read");
        try
        {
            // An unchanged key is not rewritten: every settings save passes through here.
            if (Get(key) == value) return;
            Ensure(SecKeychainItemModifyAttributesAndData(item, IntPtr.Zero, (uint)secret.Length, secret), "write");
        }
        finally { CFRelease(item); }
    }

    public void Remove(string key)
    {
        var status = Find(Encoding.UTF8.GetBytes(key), out var item);
        if (status == ItemNotFound) return;
        Ensure(status, "read");
        try { Ensure(SecKeychainItemDelete(item), "delete"); }
        finally { CFRelease(item); }
    }

    private int Find(byte[] account, out IntPtr item) =>
        SecKeychainFindGenericPasswordItem(IntPtr.Zero, (uint)_service.Length, _service,
            (uint)account.Length, account, IntPtr.Zero, IntPtr.Zero, out item);

    private static void Ensure(int status, string operation)
    {
        if (status != Success) throw new InvalidOperationException($"Keychain {operation} failed ({status}).");
    }

    [DllImport(Security)]
    private static extern int SecKeychainAddGenericPassword(IntPtr keychain, uint serviceLength, byte[] service,
        uint accountLength, byte[] account, uint passwordLength, byte[] password, IntPtr item);

    [DllImport(Security)]
    private static extern int SecKeychainFindGenericPassword(IntPtr keychain, uint serviceLength, byte[] service,
        uint accountLength, byte[] account, out uint passwordLength, out IntPtr password, IntPtr item);

    [DllImport(Security, EntryPoint = "SecKeychainFindGenericPassword")]
    private static extern int SecKeychainFindGenericPasswordItem(IntPtr keychain, uint serviceLength, byte[] service,
        uint accountLength, byte[] account, IntPtr passwordLength, IntPtr password, out IntPtr item);

    [DllImport(Security)]
    private static extern int SecKeychainItemModifyAttributesAndData(IntPtr item, IntPtr attributes, uint length, byte[] data);

    [DllImport(Security)]
    private static extern int SecKeychainItemDelete(IntPtr item);

    [DllImport(Security)]
    private static extern int SecKeychainItemFreeContent(IntPtr attributes, IntPtr data);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr reference);
}
