namespace EasyRedmineTool.Mobile.Tests;

using EasyRedmineTool.Core.Api;
using Microsoft.Extensions.DependencyInjection;

public sealed class HttpRegistrationTests
{
    [Fact]
    public void Redmine_client_does_not_follow_redirects()
    {
        using var services = new ServiceCollection().AddEasyRedmineToolMobile(new FallbackMobilePlatform()).BuildServiceProvider();
        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(nameof(EasyRedmineApiClient));
        while (handler is DelegatingHandler wrapper) handler = wrapper.InnerHandler!;

        Assert.False(Assert.IsType<SocketsHttpHandler>(handler).AllowAutoRedirect);
    }
}
