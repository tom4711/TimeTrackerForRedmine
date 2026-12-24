namespace EasyRedmineTool.Core.Services.Interfaces;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;

public interface IAppSettingsService
{
    string SettingsFilePath { get; }

    /// <summary>True when the API key is kept in a platform secret store instead of the settings file.</summary>
    bool IsApiKeyStoredSecurely { get; }

    LocalizedMessage? LastPersistenceError { get; }

    /// <summary>Server and key in use right now, and the news when they change.</summary>
    ConnectionContext Connection { get; }

    event EventHandler<PersistenceFailedEventArgs>? PersistenceFailed;
    event EventHandler? PersistenceSucceeded;

    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>Waits until every change so far is written; throws when the last write failed.</summary>
    Task FlushAsync(CancellationToken cancellationToken = default);

    AppSettings Load();
    void Save(AppSettings settings);

    /// <summary>Replaces the settings with a changed copy. No other change can come in between.</summary>
    void Update(Func<AppSettings, AppSettings> change);
}
