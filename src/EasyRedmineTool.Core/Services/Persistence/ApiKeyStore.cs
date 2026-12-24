namespace EasyRedmineTool.Core.Services.Persistence;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services.Interfaces;

using Microsoft.Extensions.Logging;

internal enum ApiKeyState
{
    NotUsed,
    FromStore,
    FromPlaintext,
    Missing
}

/// <summary>
/// Moves the API keys between the settings document and the platform store. Without a store they stay in the document.
/// Not thread-safe; the settings writer calls it one operation at a time.
/// </summary>
internal sealed class ApiKeyStore(ISecretStore? store, ILogger logger)
{
    private const string KeyPrefix = "RedmineApiKey.";

    // A fixed account, so that removing the key of the previous connection cannot drop the parked one.
    private const string ParkedKey = KeyPrefix + "suspended";

    /// <summary>Connection whose key the committed settings document refers to.</summary>
    private string? _committedIdentity;

    /// <summary>Restores the keys of a document before its connection is validated.</summary>
    public ApiKeyState ReadInto(SettingsDocument document)
    {
        if (store is null || document.AppSettings is not { } settings) return ApiKeyState.NotUsed;
        _committedIdentity = document.ConnectionIdentity;
        if (string.IsNullOrEmpty(settings.SuspendedApiKey)) settings.SuspendedApiKey = Invoke(s => s.Get(ParkedKey));
        if (!string.IsNullOrEmpty(settings.ApiKey)) return ApiKeyState.FromPlaintext;
        if (document.ConnectionIdentity is not { } identity) return ApiKeyState.NotUsed;
        if (Invoke(s => s.Get(KeyPrefix + identity)) is { Length: > 0 } stored)
        {
            settings.ApiKey = stored;
            return ApiKeyState.FromStore;
        }

        // A document without a key is consistent if it was written for an empty key.
        return identity == ConnectionIdentity.Get(settings.BaseUrl ?? string.Empty, string.Empty) ? ApiKeyState.NotUsed : ApiKeyState.Missing;
    }

    /// <summary>
    /// Stores the keys before a document refers to them and takes them out of it. The old entry stays until
    /// <see cref="Commit"/>.
    /// </summary>
    public void MoveOutOf(StoredSettings settings, string identity)
    {
        if (store is null) return;
        if (!string.IsNullOrEmpty(settings.SuspendedApiKey)) Write(ParkedKey, settings.SuspendedApiKey);
        else Invoke(s => { s.Remove(ParkedKey); return true; });
        if (!string.IsNullOrEmpty(settings.ApiKey)) Write(KeyPrefix + identity, settings.ApiKey);
        settings.SuspendedApiKey = settings.ApiKey = string.Empty;
    }

    /// <summary>Removes keys that the document just written no longer refers to.</summary>
    public void Commit(string identity, bool hasKey)
    {
        if (store is null) return;
        var previous = _committedIdentity;
        _committedIdentity = identity;
        try
        {
            if (previous is not null && previous != identity) store.Remove(KeyPrefix + previous);
            if (!hasKey) store.Remove(KeyPrefix + identity);
        }
        catch (Exception ex)
        {
            // A leftover entry is harmless: documents only ever refer to the key of their own connection.
            logger.LogWarning("Obsolete API key cleanup failed ({ErrorType}).", ex.GetType().Name);
        }
    }

    private void Write(string key, string value) => Invoke(s => { s.Set(key, value); return true; });

    private T Invoke<T>(Func<ISecretStore, T> action)
    {
        try { return action(store!); }
        catch (Exception ex) when (ex is not IOException) { throw new SecretStoreException(ex); }
    }
}

/// <summary>A secret store failure; <see cref="Detail"/> names the inner error and never contains the secret.</summary>
internal sealed class SecretStoreException(Exception inner) : IOException("Secret store access failed.", inner)
{
    public string Detail { get; } = inner.GetType().Name + ": " + inner.Message;
}
