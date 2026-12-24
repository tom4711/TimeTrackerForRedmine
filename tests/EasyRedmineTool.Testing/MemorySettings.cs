namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Settings without a file; writing and flushing can be made to fail or wait.</summary>
public sealed class MemorySettings(AppSettings? initial = null) : IAppSettingsService
{
    public AppSettings Value { get; private set; } = initial ?? new AppSettings();

    public bool FailUpdate { get; set; }
    public bool FailFlush { get; set; }
    public TaskCompletionSource? PendingFlush { get; set; }
    public int UpdateCount { get; private set; }
    public int FlushCount { get; private set; }

    public string SettingsFilePath => "in-memory";
    public bool IsApiKeyStoredSecurely { get; init; }

    public AppSettings Load() => Value;

    public void Save(AppSettings settings) => Value = settings;

    public void Update(Action<AppSettings> configure)
    {
        if (FailUpdate) throw new IOException("Disk unavailable");
        UpdateCount++;
        configure(Value);
    }

    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        FlushCount++;
        if (PendingFlush is not null) return PendingFlush.Task;
        return FailFlush ? Task.FromException(new IOException("Disk unavailable")) : Task.CompletedTask;
    }
}
