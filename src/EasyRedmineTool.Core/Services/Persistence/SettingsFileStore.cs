namespace EasyRedmineTool.Core.Services.Persistence;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services.Interfaces;

using Microsoft.Extensions.Logging;

using System.Text.Json;

/// <summary>
/// Reads and writes the settings file together with the ticket files and the API keys it refers to.
/// Not thread-safe; the caller runs one operation at a time.
/// </summary>
internal sealed class SettingsFileStore(string path, ILogger logger, ISecretStore? secretStore)
{
    private readonly ApiKeyStore _keys = new(secretStore, logger);
    private readonly TicketCacheFiles _tickets = new(path, logger);

    /// <summary>Null when there is no file yet. <c>NeedsUpgrade</c> asks for a write in the current form.</summary>
    public async Task<(AppSettings Settings, bool NeedsUpgrade)?> LoadAsync()
    {
        await using var ownership = await SettingsFiles.LockAsync(path).ConfigureAwait(false);
        if (await ReadDocumentAsync().ConfigureAwait(false) is not { } document) return null;

        var keyState = _keys.ReadInto(document);
        var settings = document.AppSettings!.ToSettings();
        if (keyState == ApiKeyState.Missing)
        {
            // The protected key is gone (e.g. restored onto a new device): keep preferences, drop the
            // connection-scoped data and let the user enter the key again instead of blocking all writes.
            logger.LogWarning("Stored API key is unavailable; the connection must be configured again.");
            settings = settings with { Connection = settings.Connection.WithoutData(), CachedTickets = [] };
        }
        else if (document.SchemaVersion >= 2)
        {
            settings = settings with { CachedTickets = await _tickets.ReadAsync(document, settings.GetConnection().Id).ConfigureAwait(false) };
        }

        // A plaintext key found next to a secret store is moved into the store by the next write.
        return (settings, document.SchemaVersion < SettingsDocument.CurrentSchema || keyState == ApiKeyState.FromPlaintext);
    }

    public async Task SaveAsync(AppSettings settings)
    {
        await using var ownership = await SettingsFiles.LockAsync(path).ConfigureAwait(false);
        await RefreshHistoryAsync().ConfigureAwait(false);

        // Tickets first, then the small document: a failure leaves the previous pair in place.
        var identity = settings.GetConnection().Id;
        var revision = await _tickets.WriteAsync(identity, settings.CachedTickets).ConfigureAwait(false);
        var stored = StoredSettings.From(settings);
        _keys.MoveOutOf(stored, identity);
        await SettingsFiles.WriteAtomicallyAsync(path, new SettingsDocument
        {
            SchemaVersion = SettingsDocument.CurrentSchema,
            ConnectionIdentity = identity,
            TicketCacheRevision = revision,
            TicketCacheHistory = _tickets.HistoryWith(identity, revision),
            AppSettings = stored
        }, SettingsJsonContext.Default.SettingsDocument).ConfigureAwait(false);

        _keys.Commit(identity, hasKey: settings.ApiKey.Length > 0);
        await _tickets.CommitAsync(identity, revision).ConfigureAwait(false);
    }

    private async Task RefreshHistoryAsync()
    {
        // Without its key a document cannot prove its scope; it is about to be replaced anyway.
        if (await ReadDocumentAsync().ConfigureAwait(false) is not { } document || _keys.ReadInto(document) == ApiKeyState.Missing)
        {
            _tickets.ForgetHistory();
            return;
        }

        _tickets.ImportHistory(document, document.AppSettings!.ToSettings().GetConnection().Id);
    }

    private async Task<SettingsDocument?> ReadDocumentAsync()
    {
        try { return SettingsDocument.Parse(await File.ReadAllTextAsync(path).ConfigureAwait(false)); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }
}
