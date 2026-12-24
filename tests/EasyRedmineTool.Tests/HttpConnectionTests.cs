namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

public sealed class HttpConnectionTests
{
    /// <summary>Singletons keep the client, so its connections rotate instead of its handler.</summary>
    [Fact]
    public void Desktop_and_phone_talk_to_Redmine_the_same_way()
    {
        using var services = new ServiceCollection()
            .AddEasyRedmineToolCore(new CorePlatform("settings.json", SecretStore: null))
            .BuildServiceProvider();
        const string name = nameof(EasyRedmineApiClient);
        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(name);
        while (handler is DelegatingHandler wrapper) handler = wrapper.InnerHandler!;
        var sockets = Assert.IsType<SocketsHttpHandler>(handler);

        Assert.False(sockets.AllowAutoRedirect);
        Assert.Equal(TimeSpan.FromMinutes(5), sockets.PooledConnectionLifetime);
        Assert.Equal(TimeSpan.FromSeconds(15), sockets.ConnectTimeout);
        Assert.Equal(Timeout.InfiniteTimeSpan,
            services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(name).HandlerLifetime);
        Assert.Equal(TimeSpan.FromSeconds(60), services.GetRequiredService<IHttpClientFactory>().CreateClient(name).Timeout);
    }
}
