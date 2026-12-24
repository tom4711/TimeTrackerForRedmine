namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Settings without a file; writing and flushing can be made to fail or wait.</summary>
public sealed class MemorySettings(AppSettings? initial = null) : IAppSettingsService
{
    public AppSettings Value
    {
        get;
        set
        {
            field = value;
            Connection.Set(value.GetConnection());
        }
    } = initial ?? new AppSettings();

    public bool FailUpdate { get; set; }
    public bool FailFlush { get; set; }
    public TaskCompletionSource? PendingFlush { get; set; }
    public int UpdateCount { get; private set; }
    public int FlushCount { get; private set; }

    public string SettingsFilePath => "in-memory";
    public bool IsApiKeyStoredSecurely { get; init; }

    public LocalizedMessage? LastPersistenceError => null;
    public ConnectionContext Connection { get; } = new((initial ?? new AppSettings()).GetConnection());

    public event EventHandler<PersistenceFailedEventArgs>? PersistenceFailed { add { } remove { } }
    public event EventHandler? PersistenceSucceeded { add { } remove { } }

    public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public AppSettings Load() => Value;

    public void Save(AppSettings settings) => Value = settings;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        if (FailUpdate) throw new IOException("Disk unavailable");
        UpdateCount++;
        Value = change(Value);
    }

    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        FlushCount++;
        if (PendingFlush is not null) return PendingFlush.Task;
        return FailFlush ? Task.FromException(new IOException("Disk unavailable")) : Task.CompletedTask;
    }
}
