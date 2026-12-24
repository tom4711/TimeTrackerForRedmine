namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class AppSettingsSecretStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ert-secrets-" + Guid.NewGuid().ToString("N"));
    private readonly InMemorySecretStore _store = new();
    private string SettingsPath => Path.Combine(_directory, "settings.json");

    public AppSettingsSecretStoreTests() => Directory.CreateDirectory(_directory);
    public void Dispose() => Directory.Delete(_directory, true);

    private AppSettingsService Create(ISecretStore? store = null) =>
        new(SettingsPath, NullLogger<AppSettingsService>.Instance, store ?? _store);

    [Fact]
    public async Task Api_key_is_kept_out_of_the_settings_file_and_restored_after_restart()
    {
        var service = Create();
        await service.InitializeAsync();
        service.Update(s => s with { BaseUrl = "https://redmine.example", ApiKey = "top-secret" });
        service.Update(s => s with { FavoriteTicketIds = [7] });
        await service.FlushAsync();

        Assert.True(service.IsApiKeyStoredSecurely);
        Assert.DoesNotContain("top-secret", await File.ReadAllTextAsync(SettingsPath));
        Assert.Single(_store.Values);
        Assert.Equal("top-secret", _store.Values.Values.Single());

        var restarted = Create();
        await restarted.InitializeAsync();
        Assert.Null(restarted.LastPersistenceError);
        Assert.Equal("top-secret", restarted.Load().ApiKey);
        Assert.Equal([7], restarted.Load().FavoriteTicketIds);
    }

    [Fact]
    public async Task Switching_to_the_demo_keeps_the_previous_key_and_restores_it()
    {
        var service = Create();
        await service.InitializeAsync();
        service.Update(s => s with
        {
            BaseUrl = "https://redmine.example",
            ApiKey = "top-secret"
        });
        service.Update(s => s with
        {
            FavoriteTicketIds = [7],
            TimeEntryCustomFieldDefaults = [new TimeEntryCustomFieldDefault { Id = 3, Name = "Ort", Value = "Büro" }]
        });
        await service.FlushAsync();

        service.Update(s => s with
        {
            BaseUrl = DemoMode.BaseUrl,
            ApiKey = DemoMode.ApiKey
        });
        await service.FlushAsync();

        var parked = service.Load();
        Assert.Equal(DemoMode.BaseUrl, parked.BaseUrl);
        Assert.Equal(DemoMode.ApiKey, parked.ApiKey);
        Assert.Empty(parked.FavoriteTicketIds);
        Assert.Equal("https://redmine.example", parked.ParkedConnection!.BaseUrl);
        Assert.Equal("top-secret", parked.ParkedConnection!.ApiKey);
        Assert.Equal([7], parked.ParkedConnection!.FavoriteTicketIds);
        Assert.Equal("Büro", Assert.Single(parked.ParkedConnection!.TimeEntryCustomFieldDefaults).Value);
        Assert.DoesNotContain("top-secret", await File.ReadAllTextAsync(SettingsPath));
        Assert.Contains("top-secret", _store.Values.Values);

        var restarted = Create();
        await restarted.InitializeAsync();
        Assert.Equal("top-secret", restarted.Load().ParkedConnection!.ApiKey);
        Assert.Equal([7], restarted.Load().ParkedConnection!.FavoriteTicketIds);

        restarted.Update(s => s with
        {
            BaseUrl = s.ParkedConnection!.BaseUrl,
            ApiKey = s.ParkedConnection!.ApiKey
        });
        await restarted.FlushAsync();

        var restored = restarted.Load();
        Assert.Equal("https://redmine.example", restored.BaseUrl);
        Assert.Equal("top-secret", restored.ApiKey);
        Assert.Equal([7], restored.FavoriteTicketIds);
        Assert.Equal("Büro", Assert.Single(restored.TimeEntryCustomFieldDefaults).Value);
        Assert.Null(restored.ParkedConnection);
        Assert.DoesNotContain("top-secret", await File.ReadAllTextAsync(SettingsPath));
        Assert.Equal(["top-secret"], _store.Values.Values);
    }

    [Fact]
    public async Task Leaving_the_demo_for_a_different_server_drops_the_parked_key()
    {
        var service = Create();
        await service.InitializeAsync();
        service.Update(s => s with { BaseUrl = "https://redmine.example", ApiKey = "top-secret" });
        await service.FlushAsync();
        service.Update(s => s with { BaseUrl = DemoMode.BaseUrl, ApiKey = DemoMode.ApiKey });
        await service.FlushAsync();
        service.Update(s => s with { BaseUrl = "https://other.example", ApiKey = "other-key" });
        await service.FlushAsync();

        var current = service.Load();
        Assert.Equal("https://other.example", current.BaseUrl);
        Assert.Null(current.ParkedConnection);
        Assert.Equal(["other-key"], _store.Values.Values);
    }

    [Fact]
    public async Task Rotating_the_key_removes_the_previous_entry()
    {
        var service = Create();
        await service.InitializeAsync();
        service.Update(s => s with { BaseUrl = "https://redmine.example", ApiKey = "first" });
        await service.FlushAsync();
        service.Update(s => s with { ApiKey = "second" });
        await service.FlushAsync();

        Assert.Equal(["second"], _store.Values.Values);

        service.Update(s => s with { ApiKey = string.Empty });
        await service.FlushAsync();
        Assert.Empty(_store.Values);

        var restarted = Create();
        await restarted.InitializeAsync();
        Assert.Null(restarted.LastPersistenceError);
        Assert.Equal(string.Empty, restarted.Load().ApiKey);
    }

    [Fact]
    public async Task Plaintext_key_from_an_existing_file_moves_into_the_store()
    {
        var plain = new AppSettingsService(SettingsPath, NullLogger<AppSettingsService>.Instance);
        await plain.InitializeAsync();
        plain.Update(s => s with { BaseUrl = "https://redmine.example", ApiKey = "legacy" });
        await plain.FlushAsync();
        Assert.Contains("legacy", await File.ReadAllTextAsync(SettingsPath));

        var service = Create();
        await service.InitializeAsync();
        Assert.Equal("legacy", service.Load().ApiKey);
        await service.FlushAsync();

        Assert.DoesNotContain("legacy", await File.ReadAllTextAsync(SettingsPath));
        Assert.Equal(["legacy"], _store.Values.Values);
    }

    [Fact]
    public async Task Missing_stored_key_keeps_preferences_and_allows_reconfiguration()
    {
        var service = Create();
        await service.InitializeAsync();
        service.Update(s => s with { BaseUrl = "https://redmine.example", ApiKey = "gone", WeeklyTargetHours = 30 });
        service.Update(s => s with { FavoriteTicketIds = [1] });
        await service.FlushAsync();
        _store.Values.Clear();

        var restarted = Create();
        await restarted.InitializeAsync();
        var loaded = restarted.Load();
        Assert.Null(restarted.LastPersistenceError);
        Assert.Equal(string.Empty, loaded.ApiKey);
        Assert.Equal("https://redmine.example", loaded.BaseUrl);
        Assert.Equal(30, loaded.WeeklyTargetHours);
        Assert.Empty(loaded.FavoriteTicketIds);

        restarted.Update(s => s with { ApiKey = "new" });
        await restarted.FlushAsync();
        var again = Create();
        await again.InitializeAsync();
        Assert.Equal("new", again.Load().ApiKey);
    }

    [Fact]
    public async Task Failing_store_reports_a_persistence_error_without_writing_plaintext()
    {
        var service = Create(new FailingSecretStore());
        await service.InitializeAsync();
        service.Update(s => s with { BaseUrl = "https://redmine.example", ApiKey = "secret" });
        await Assert.ThrowsAsync<IOException>(() => service.FlushAsync());
        Assert.NotNull(service.LastPersistenceError);
        Assert.False(File.Exists(SettingsPath) && (await File.ReadAllTextAsync(SettingsPath)).Contains("secret", StringComparison.Ordinal));
    }

    [Fact]
    public void Settings_view_model_describes_protected_storage()
    {
        var plain = new SettingsViewModel(new NoConnectionTest(), new AppSettingsService(SettingsPath, NullLogger<AppSettingsService>.Instance));
        var secure = new SettingsViewModel(new NoConnectionTest(), Create());
        Assert.Contains("unverschlüsselt", plain.ApiKeyStorageWarning, StringComparison.Ordinal);
        Assert.Contains("Schlüsselbund", secure.ApiKeyStorageWarning, StringComparison.Ordinal);
    }

    private sealed class NoConnectionTest : IConnectionTestService
    {
        public Task<ConnectionTestResult> TestConnectionAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ConnectionTestResult(true, LocalizedMessage.Literal("ok")));
    }

    internal sealed class InMemorySecretStore : ISecretStore
    {
        public Dictionary<string, string> Values { get; } = [];
        public string? Get(string key) => Values.TryGetValue(key, out var value) ? value : null;
        public void Set(string key, string value) => Values[key] = value;
        public void Remove(string key) => Values.Remove(key);
    }

    private sealed class FailingSecretStore : ISecretStore
    {
        public string? Get(string key) => throw new InvalidOperationException("locked");
        public void Set(string key, string value) => throw new InvalidOperationException("locked");
        public void Remove(string key) => throw new InvalidOperationException("locked");
    }
}
