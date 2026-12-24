namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services;

using Microsoft.Extensions.Logging.Abstractions;


public class ConnectionTestServiceTests
{
    [Fact]
    public async Task TestConnectionAsync_returns_error_when_base_url_missing()
    {
        var service = CreateService(new FakeApiClient());

        var result = await service.TestConnectionAsync(new RedmineConnection("", "secret"));

        Assert.False(result.Success);
        Assert.Equal("BaseUrl fehlt.", result.Message.Render());
    }

    [Fact]
    public async Task TestConnectionAsync_explains_an_unusable_address()
    {
        var service = new ConnectionTestService(
            new EasyRedmineApiClient(new HttpClient()), NullLogger<ConnectionTestService>.Instance);

        var result = await service.TestConnectionAsync(new RedmineConnection("ftp://redmine.example", "secret"));

        Assert.False(result.Success);
        Assert.Contains("Die Adresse ist ungültig", result.Message.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestConnectionAsync_returns_error_when_api_key_missing()
    {
        var service = CreateService(new FakeApiClient());

        var result = await service.TestConnectionAsync(new RedmineConnection("https://redmine.example/", ""));

        Assert.False(result.Success);
        Assert.Equal("API-Key fehlt.", result.Message.Render());
    }

    [Fact]
    public async Task TestConnectionAsync_returns_success_for_ok_response()
    {
        var service = CreateService(new FakeApiClient());

        var result = await service.TestConnectionAsync(TestConnection.Redmine);

        Assert.True(result.Success);
        Assert.Equal("Verbindung erfolgreich.", result.Message.Render());
    }

    [Fact]
    public async Task TestConnectionAsync_returns_error_for_failed_response()
    {
        var service = CreateService(new FakeApiClient
        {
            CurrentUserException = new RedmineApiException("users/current.json") { StatusCode = 401, StatusText = LocalizedMessage.Literal("Unauthorized") }
        });

        var result = await service.TestConnectionAsync(TestConnection.Redmine);

        Assert.False(result.Success);
        Assert.Contains("401", result.Message.Render(), StringComparison.Ordinal);
        Assert.Contains("Unauthorized", result.Message.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestConnectionAsync_returns_error_when_api_call_throws()
    {
        var service = CreateService(new FakeApiClient
        {
            CurrentUserException = new HttpRequestException("network down")
        });

        var result = await service.TestConnectionAsync(TestConnection.Redmine);

        Assert.False(result.Success);
        Assert.Contains("network down", result.Message.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestConnectionAsync_passes_a_cancellation_on()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var service = CreateService(new FakeApiClient { CurrentUserException = new OperationCanceledException(cancelled.Token) });

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.TestConnectionAsync(TestConnection.Redmine, cancelled.Token));
    }

    private static ConnectionTestService CreateService(FakeApiClient apiClient) =>
        new(apiClient, NullLogger<ConnectionTestService>.Instance);

    private sealed class FakeApiClient : ApiClientStub
    {
        public Exception? CurrentUserException { get; set; }

        public override Task<int?> GetCurrentUserIdAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            CurrentUserException is null ? Task.FromResult<int?>(1) : Task.FromException<int?>(CurrentUserException);
    }
}
