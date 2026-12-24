namespace EasyRedmineTool.Desktop.Tests;

using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Desktop.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

/// <summary>Uses the registered HTTP handler and real sockets: a stub handler would never follow a redirect.</summary>
public sealed class RedirectTests
{
    [Theory]
    [InlineData(301)]
    [InlineData(302)]
    [InlineData(307)]
    [InlineData(308)]
    public async Task Redirected_writes_fail_name_the_target_and_never_reach_it(int statusCode)
    {
        using var target = new LocalServer(context => context.Response.StatusCode = 200);
        using var origin = new LocalServer(context =>
        {
            context.Response.StatusCode = statusCode;
            context.Response.Headers["Location"] = target.Url.TrimEnd('/') + context.Request.Url!.AbsolutePath;
        });
        await using var services = new ServiceCollection().AddEasyRedmineTool().BuildServiceProvider();
        var service = services.GetRequiredService<ITimeEntryService>();
        var baseUrl = origin.Url + "redmine";
        var token = TestContext.Current.CancellationToken;

        TimeEntryOperationResult[] results =
        [
            await service.CreateTimeEntryAsync(baseUrl, "secret", new TimeEntryCreateRequest { IssueId = 1, Hours = 1, SpentOn = "2026-12-24", ActivityId = 9 }, token),
            await service.UpdateTimeEntryAsync(baseUrl, "secret", 5, new TimeEntryUpdateRequest { IssueId = 1, Hours = 1, SpentOn = "2026-12-24", ActivityId = 9 }, token),
            await service.DeleteTimeEntryAsync(baseUrl, "secret", 5, token)
        ];

        Assert.All(results, result =>
        {
            Assert.False(result.Success);
            Assert.Contains($" {target.Url}redmine/ ", result.Message, StringComparison.Ordinal);
        });
        Assert.Equal(3, origin.Requests.Count);
        Assert.Empty(target.Requests);
    }

    [Fact]
    public async Task Connection_test_names_the_redirect_target_without_sending_the_key_there()
    {
        using var target = new LocalServer(context => context.Response.StatusCode = 200);
        using var origin = new LocalServer(context =>
        {
            context.Response.StatusCode = 301;
            context.Response.Headers["Location"] = target.Url + "users/current.json";
        });
        await using var services = new ServiceCollection().AddEasyRedmineTool().BuildServiceProvider();

        var result = await services.GetRequiredService<IConnectionTestService>().TestConnectionAsync(
            new ConnectionTestRequest { BaseUrl = origin.Url, ApiKey = "secret" }, TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains(target.Url, result.Message, StringComparison.Ordinal);
        Assert.Empty(target.Requests);
    }

    private sealed class LocalServer : IDisposable
    {
        private readonly HttpListener _listener = new();

        public LocalServer(Action<HttpListenerContext> respond)
        {
            Url = $"http://127.0.0.1:{FreePort()}/";
            _listener.Prefixes.Add(Url);
            _listener.Start();
            _ = ServeAsync(respond);
        }

        public string Url { get; }

        public ConcurrentQueue<string> Requests { get; } = [];

        public void Dispose() => _listener.Close();

        private async Task ServeAsync(Action<HttpListenerContext> respond)
        {
            try
            {
                while (true)
                {
                    var context = await _listener.GetContextAsync();
                    Requests.Enqueue($"{context.Request.HttpMethod} {context.Request.Url!.AbsolutePath}");
                    // An unread body would be taken for the next request on the same connection.
                    await context.Request.InputStream.CopyToAsync(Stream.Null);
                    respond(context);
                    context.Response.Close();
                }
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                // The test is over.
            }
        }

        private static int FreePort()
        {
            using var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            return ((IPEndPoint)probe.LocalEndpoint).Port;
        }
    }
}
