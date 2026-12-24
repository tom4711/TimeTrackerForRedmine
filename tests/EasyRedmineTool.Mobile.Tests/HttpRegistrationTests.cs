namespace EasyRedmineTool.Mobile.Tests;

using EasyRedmineTool.Core.Api;
using Microsoft.Extensions.DependencyInjection;

public sealed class HttpRegistrationTests
{
    [Fact]
    public void Every_registered_service_can_be_built()
    {
        using var services = new ServiceCollection().AddEasyRedmineToolMobile(new FallbackMobilePlatform())
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsType<DemoAwareRedmineApiClient>(services.GetRequiredService<IEasyRedmineApiClient>());
    }
}
