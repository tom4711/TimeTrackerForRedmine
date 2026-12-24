namespace EasyRedmineTool.Core.Services.Persistence;

using EasyRedmineTool.Core.Models.Tickets;

using Microsoft.Extensions.Logging;

using System.Text.Json;

/// <summary>
/// Keeps the tickets of each connection in immutable revision files, so a failed settings write leaves the previous
/// pair of settings and tickets intact. Not thread-safe; the settings writer calls it one operation at a time.
/// </summary>
internal sealed class TicketCacheFiles(string settingsFilePath, ILogger logger)
{
    private const string Extension = ".json";
    private const int RevisionLength = 32;

    private readonly Dictionary<string, (IReadOnlyList<IssueDto> Tickets, string Revision)> _written = [];
    private readonly Dictionary<string, TicketRevisionHistory> _committed = [];

    /// <summary>Reads the tickets a document refers to. Schema 2 had one file per connection without a revision.</summary>
    public async Task<IReadOnlyList<IssueDto>> ReadAsync(SettingsDocument document, string identity)
    {
        if (document.ConnectionIdentity != identity) throw new JsonException("Connection scope mismatch.");
        if (document.SchemaVersion < SettingsDocument.CurrentSchema) return await ReadFileAsync(identity, revision: null).ConfigureAwait(false);
        if (!IsRevision(document.TicketCacheRevision)) throw new JsonException("Invalid ticket cache revision.");

        var tickets = await ReadFileAsync(identity, document.TicketCacheRevision).ConfigureAwait(false);
        _written[identity] = (tickets, document.TicketCacheRevision!);
        ImportHistory(document, identity);
        return tickets;
    }

    /// <summary>Writes the tickets unless the file already holds them, and returns the revision that does.</summary>
    public async Task<string> WriteAsync(string identity, IReadOnlyList<IssueDto> tickets)
    {
        if (_written.TryGetValue(identity, out var written)
            && AreEqual(written.Tickets, tickets)
            && await IsIntactAsync(identity, written.Revision, tickets).ConfigureAwait(false))
        {
            return written.Revision;
        }

        var revision = Guid.NewGuid().ToString("N");
        await SettingsFiles.WriteAtomicallyAsync(
            PathOf(identity, revision),
            new TicketDocument { ConnectionIdentity = identity, TicketCacheRevision = revision, CachedTickets = [.. tickets] },
            SettingsJsonContext.Default.TicketDocument,
            overwrite: false).ConfigureAwait(false);

        // A retry after a failed settings write can use this complete but uncommitted revision.
        _written[identity] = (tickets, revision);
        return revision;
    }

    /// <summary>The history to store together with a revision; it takes effect with <see cref="CommitAsync"/>.</summary>
    public Dictionary<string, TicketRevisionHistory> HistoryWith(string identity, string revision) =>
        new(_committed) { [identity] = Next(identity, revision) };

    /// <summary>Called once the settings refer to the revision; only then may older files go.</summary>
    public async Task CommitAsync(string identity, string revision)
    {
        var history = _committed[identity] = Next(identity, revision);
        await DeleteObsoleteAsync(identity, history).ConfigureAwait(false);
    }

    /// <summary>Takes over the history of a document that another instance of the app may have written.</summary>
    public void ImportHistory(SettingsDocument document, string identity)
    {
        var histories = new Dictionary<string, TicketRevisionHistory>();
        if (document.SchemaVersion == SettingsDocument.CurrentSchema)
        {
            var revision = document.TicketCacheRevision;
            if (document.ConnectionIdentity != identity || !IsRevision(revision)) throw new JsonException("Invalid ticket cache reference.");
            foreach (var (scope, history) in document.TicketCacheHistory ?? [])
            {
                if (scope.Length != 64 || !scope.All(char.IsAsciiHexDigitLower) || history is null || !IsRevision(history.Current)
                    || (history.Previous is not null && !IsRevision(history.Previous)))
                    throw new JsonException("Invalid ticket cache history.");
                histories[scope] = history;
            }

            if (histories.TryGetValue(identity, out var active) && active.Current != revision)
                throw new JsonException("Ticket cache history mismatch.");
            histories.TryAdd(identity, new(revision!, null));
        }

        ForgetHistory();
        foreach (var (scope, history) in histories) _committed[scope] = history;
    }

    public void ForgetHistory() => _committed.Clear();

    private static bool IsRevision(string? value) => Guid.TryParseExact(value, "N", out _);

    private static bool AreEqual(IReadOnlyList<IssueDto> left, IReadOnlyList<IssueDto> right) =>
        ReferenceEquals(left, right) || left.SequenceEqual(right);

    private string PathOf(string identity, string? revision) =>
        settingsFilePath + ".tickets." + identity + (revision is null ? string.Empty : "." + revision) + Extension;

    private TicketRevisionHistory Next(string identity, string revision) =>
        _committed.TryGetValue(identity, out var committed)
            ? committed.Current == revision ? committed : new(revision, committed.Current)
            : new(revision, null);

    private async Task<bool> IsIntactAsync(string identity, string revision, IReadOnlyList<IssueDto> tickets)
    {
        try
        {
            return AreEqual(await ReadFileAsync(identity, revision).ConfigureAwait(false), tickets);
        }
        catch (Exception ex) when (SettingsFiles.IsStorageFailure(ex))
        {
            return false;
        }
    }

    private async Task<IReadOnlyList<IssueDto>> ReadFileAsync(string identity, string? revision)
    {
        string json;
        try { json = await File.ReadAllTextAsync(PathOf(identity, revision)).ConfigureAwait(false); }
        catch (FileNotFoundException) when (revision is null) { return []; }
        catch (DirectoryNotFoundException) when (revision is null) { return []; }

        var document = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.TicketDocument)
            ?? throw new JsonException("Invalid ticket document.");
        if (document.ConnectionIdentity != identity || (revision is not null && document.TicketCacheRevision != revision)
            || document.CachedTickets is null || document.CachedTickets.Any(ticket => ticket is null))
            throw new JsonException("Invalid ticket connection scope.");
        return document.CachedTickets;
    }

    private async Task DeleteObsoleteAsync(string identity, TicketRevisionHistory committed)
    {
        try
        {
            var prefix = Path.GetFileName(PathOf(identity, string.Empty))[..^Extension.Length];
            foreach (var path in Directory.EnumerateFiles(Path.GetDirectoryName(Path.GetFullPath(settingsFilePath))!))
            {
                var name = Path.GetFileName(path);
                if (name.Length != prefix.Length + RevisionLength + Extension.Length || !name.StartsWith(prefix, StringComparison.Ordinal)
                    || !name.EndsWith(Extension, StringComparison.Ordinal)) continue;
                var revision = name[prefix.Length..^Extension.Length];
                if (!IsRevision(revision) || revision == committed.Current || revision == committed.Previous) continue;
                try
                {
                    // A matching file name alone does not justify deleting an unrelated or broken document.
                    if (await IsTicketDocumentAsync(path, identity, revision).ConfigureAwait(false)) File.Delete(path);
                }
                catch (Exception ex) when (SettingsFiles.IsStorageFailure(ex))
                {
                    LogCleanupFailure(ex);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LogCleanupFailure(ex);
        }
    }

    private static async Task<bool> IsTicketDocumentAsync(string path, string identity, string revision)
    {
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path).ConfigureAwait(false));
        var root = document.RootElement;
        return root.ValueKind == JsonValueKind.Object
            && HasText(root, nameof(TicketDocument.ConnectionIdentity), identity)
            && HasText(root, nameof(TicketDocument.TicketCacheRevision), revision);
    }

    private static bool HasText(JsonElement root, string name, string expected) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() == expected;

    private void LogCleanupFailure(Exception error) =>
        logger.LogWarning("Obsolete ticket cache cleanup failed ({ErrorType}).", error.GetType().Name);
}
