namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.Services.Persistence;

using Microsoft.Extensions.Logging;

/// <summary>Holds the current settings and writes every change in the background, in order.</summary>
public sealed class AppSettingsService : IAppSettingsService
{
    private readonly object _sync = new();
    private readonly ILogger<AppSettingsService> _logger;
    private readonly SettingsFileStore _store;
    private AppSettings _snapshot = new() { BaseUrl = AppConstants.DefaultBaseUrl };
    private Task? _initialization;
    private Task _writeTail = Task.CompletedTask;
    private bool _pendingChanges;
    private bool _pristine = true;
    private bool _writesBlocked;
    private string? _lastPersistenceErrorKey;

    public AppSettingsService(ILogger<AppSettingsService> logger)
        : this(DefaultSettingsFilePath, logger) { }

    /// <summary>Settings file in the user's application data folder (desktop).</summary>
    public static string DefaultSettingsFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        AppConstants.SettingsAppName, AppConstants.SettingsFileName);

    /// <summary>Folder of the log files, next to the settings file (desktop).</summary>
    public static string DefaultLogDirectory => Path.Combine(Path.GetDirectoryName(DefaultSettingsFilePath)!, "logs");

    internal AppSettingsService(string settingsFilePath, ILogger<AppSettingsService> logger)
        : this(settingsFilePath, logger, secretStore: null) { }

    /// <summary>
    /// With a <paramref name="secretStore"/>, the API key is kept out of the settings file and stored per
    /// connection identity in the platform store (e.g. the iOS Keychain).
    /// </summary>
    public AppSettingsService(string settingsFilePath, ILogger<AppSettingsService> logger, ISecretStore? secretStore)
    {
        _logger = logger;
        SettingsFilePath = settingsFilePath;
        IsApiKeyStoredSecurely = secretStore is not null;
        _store = new(settingsFilePath, logger, secretStore);
    }

    public string SettingsFilePath { get; }

    public bool IsApiKeyStoredSecurely { get; }

    public LocalizedMessage? LastPersistenceError
    {
        get
        {
            string? key;
            lock (_sync) key = _lastPersistenceErrorKey;
            return key is null ? null : LocalizedMessage.FromKey(key);
        }
    }

    public ConnectionContext Connection { get; } = new(new RedmineConnection(AppConstants.DefaultBaseUrl, string.Empty));

    public event EventHandler<PersistenceFailedEventArgs>? PersistenceFailed;
    public event EventHandler? PersistenceSucceeded;

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        Task initialization;
        lock (_sync) initialization = _initialization ??= Task.Run(InitializeCoreAsync, CancellationToken.None);
        // Cancellation belongs to the waiter; another consumer may still need initialization.
        return initialization.WaitAsync(cancellationToken);
    }

    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken).ConfigureAwait(false);
        Task tail;
        lock (_sync) tail = _writeTail;
        await tail.WaitAsync(cancellationToken).ConfigureAwait(false);
        if (LastPersistenceError is { } error) throw new IOException(error.Render());
    }

    public AppSettings Load()
    {
        lock (_sync) return _snapshot;
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        // The first settings are a seed, not a change of the connection.
        lock (_sync) Publish(_pristine ? settings : ConnectionSwitch.Apply(_snapshot, settings));
        AnnounceConnection();
    }

    public void Update(Func<AppSettings, AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_sync) Publish(ConnectionSwitch.Apply(_snapshot, change(_snapshot)));
        AnnounceConnection();
    }

    private void Publish(AppSettings settings)
    {
        SetSnapshot(settings);
        _pendingChanges = true;
        _initialization ??= Task.Run(InitializeCoreAsync, CancellationToken.None);
        QueueWrite(settings);
    }

    private void SetSnapshot(AppSettings settings)
    {
        _snapshot = settings;
        _pristine = false;
    }

    /// <summary>Outside the lock: listeners read and change the settings themselves.</summary>
    private void AnnounceConnection()
    {
        var settings = Load();
        var current = Connection.Current;
        if (current.BaseUrl != settings.BaseUrl || current.ApiKey != settings.ApiKey) Connection.Set(settings.GetConnection());
    }

    private async Task InitializeCoreAsync()
    {
        try
        {
            if (await _store.LoadAsync().ConfigureAwait(false) is not { } loaded) return;
            lock (_sync)
            {
                if (_pendingChanges) return;
                SetSnapshot(loaded.Settings);
                if (loaded.NeedsUpgrade) QueueWrite(loaded.Settings);
            }

            AnnounceConnection();
        }
        catch (Exception ex) when (SettingsFiles.IsStorageFailure(ex))
        {
            // A file that cannot be read must not be replaced either.
            lock (_sync) _writesBlocked = true;
            ReportFailure(TextKeys.PersistenceLoadFailed, ex);
        }
    }

    private void QueueWrite(AppSettings snapshot)
    {
        var preceding = _writeTail;
        _writeTail = Task.Run(async () =>
        {
            // Every queued task observes and handles its failures, even without a Flush caller.
            await preceding.ConfigureAwait(false);
            await _initialization!.ConfigureAwait(false);
            lock (_sync) { if (_writesBlocked) return; }
            try
            {
                await _store.SaveAsync(snapshot).ConfigureAwait(false);
                ReportSuccess();
            }
            catch (Exception ex) when (SettingsFiles.IsStorageFailure(ex))
            {
                ReportFailure(TextKeys.PersistenceSaveFailed, ex);
            }
        });
    }

    private void ReportFailure(string messageKey, Exception error)
    {
        var message = LocalizedMessage.FromKey(messageKey);
        lock (_sync) _lastPersistenceErrorKey = messageKey;
        // Do not log exception text or settings paths: these can contain user-provided values.
        if (error is SecretStoreException secretError)
            _logger.LogWarning("Settings persistence failed: secret store error ({Detail}).", secretError.Detail);
        else
            _logger.LogWarning("Settings persistence failed ({ErrorType}, 0x{HResult:X8}).", error.GetType().Name, error.HResult);
        var subscribers = PersistenceFailed;
        if (subscribers is null) return;
        foreach (EventHandler<PersistenceFailedEventArgs> subscriber in subscribers.GetInvocationList())
        {
            try { subscriber(this, new PersistenceFailedEventArgs(message)); }
            catch (Exception) { _logger.LogWarning("Settings persistence error notification failed."); }
        }
    }

    /// <summary>Only a recovery after a failure is worth telling.</summary>
    private void ReportSuccess()
    {
        lock (_sync)
        {
            if (_lastPersistenceErrorKey is null) return;
            _lastPersistenceErrorKey = null;
        }

        var subscribers = PersistenceSucceeded;
        if (subscribers is null) return;
        foreach (EventHandler subscriber in subscribers.GetInvocationList())
        {
            try { subscriber(this, EventArgs.Empty); }
            catch (Exception) { _logger.LogWarning("Settings persistence recovery notification failed."); }
        }
    }
}
