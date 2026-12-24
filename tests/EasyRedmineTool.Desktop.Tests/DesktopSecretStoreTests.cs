namespace EasyRedmineTool.Desktop.Tests;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Desktop.Platform;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Run against the real Keychain / Credential Manager (CI jobs on macOS and Windows), with a service name
/// of their own so that a developer's stored API key is never touched.
/// </summary>
public sealed class DesktopSecretStoreTests
{
    private const string TestService = "Time Tracker for Redmine (tests)";
    private static bool HasStore => OperatingSystem.IsMacOS() || OperatingSystem.IsWindows();

    [Fact]
    public void Round_trips_updates_and_removes_a_secret()
    {
        Assert.SkipUnless(HasStore, "No platform secret store on this system.");
        var store = DesktopSecretStore.CreateForCurrentPlatform(TestService)!;
        var key = "test." + Guid.NewGuid().ToString("N");
        try
        {
            Assert.Null(store.Get(key));
            store.Set(key, "first-ä-value");
            Assert.Equal("first-ä-value", store.Get(key));
            store.Set(key, "second");
            store.Set(key, "second");
            Assert.Equal("second", store.Get(key));
        }
        finally { store.Remove(key); }

        Assert.Null(store.Get(key));
        store.Remove(key);
    }

    [Fact]
    public async Task Moves_a_plaintext_key_out_of_the_settings_file()
    {
        Assert.SkipUnless(HasStore, "No platform secret store on this system.");
        var store = DesktopSecretStore.CreateForCurrentPlatform(TestService)!;
        var directory = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(directory, "settings.json");
        var apiKey = "plain-" + Guid.NewGuid().ToString("N");
        var account = "RedmineApiKey." + ConnectionIdentity.Get("https://redmine.example", apiKey);
        var logger = NullLogger<AppSettingsService>.Instance;
        var token = TestContext.Current.CancellationToken;
        try
        {
            var before = new AppSettingsService(path, logger, secretStore: null);
            before.Update(settings => { settings.BaseUrl = "https://redmine.example"; settings.ApiKey = apiKey; });
            await before.FlushAsync(token);
            Assert.Contains(apiKey, await File.ReadAllTextAsync(path, token));

            var after = new AppSettingsService(path, logger, store);
            await after.InitializeAsync(token);
            await after.FlushAsync(token);

            Assert.Equal(apiKey, after.Load().ApiKey);
            Assert.DoesNotContain(apiKey, await File.ReadAllTextAsync(path, token));
            Assert.Equal(apiKey, store.Get(account));
        }
        finally
        {
            store.Remove(account);
            Directory.Delete(directory, recursive: true);
        }
    }
}
