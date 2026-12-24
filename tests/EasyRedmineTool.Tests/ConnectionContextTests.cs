namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services;

using Microsoft.Extensions.Logging.Abstractions;

public class ConnectionContextTests
{
    private static readonly RedmineConnection First = new("https://first.example", "key");
    private static readonly RedmineConnection Second = new("https://second.example", "key");

    [Fact]
    public void Another_connection_cancels_the_old_token_and_is_announced_once()
    {
        var context = new ConnectionContext(First);
        var old = context.Token;
        var seen = new List<RedmineConnection>();
        context.Changed += (_, _) =>
        {
            Assert.True(old.IsCancellationRequested);
            Assert.False(context.Token.IsCancellationRequested);
            seen.Add(context.Current);
        };

        context.Set(Second);

        Assert.Equal([Second], seen);
    }

    [Fact]
    public void Another_spelling_of_the_same_connection_keeps_running_requests()
    {
        var context = new ConnectionContext(First);
        var token = context.Token;
        context.Changed += (_, _) => Assert.Fail("The connection did not change.");
        var sameServer = new RedmineConnection("https://FIRST.example/", "key");

        context.Set(sameServer);

        Assert.Same(sameServer, context.Current);
        Assert.False(token.IsCancellationRequested);
    }

    [Fact]
    public void Returning_to_a_connection_does_not_revive_its_old_requests()
    {
        var context = new ConnectionContext(First);
        var old = context.Token;

        context.Set(Second);
        context.Set(First);

        Assert.True(old.IsCancellationRequested);
        Assert.False(context.Token.IsCancellationRequested);
    }

    [Fact]
    public async Task The_settings_service_announces_only_changes_of_the_connection()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var service = new AppSettingsService(Path.Combine(folder.FullName, "settings.json"), NullLogger<AppSettingsService>.Instance);
            service.Save(new AppSettings { BaseUrl = First.BaseUrl, ApiKey = First.ApiKey });
            var changes = 0;
            service.Connection.Changed += (_, _) =>
            {
                changes++;
                // Whoever listens finds the settings of the new connection.
                Assert.Equal(service.Connection.Current.BaseUrl, service.Load().BaseUrl);
            };

            service.Update(settings => settings with { IsDarkMode = !settings.IsDarkMode });
            Assert.Equal(0, changes);

            service.Update(settings => settings with { BaseUrl = Second.BaseUrl });
            Assert.Equal(1, changes);
            Assert.Equal(Second.Id, service.Connection.Current.Id);
            await service.FlushAsync();
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
