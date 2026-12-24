namespace EasyRedmineTool.Mobile;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.DependencyInjection;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Mobile.ViewModels;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

public static class MobileServiceCollectionExtensions
{
    public static IServiceCollection AddEasyRedmineToolMobile(this IServiceCollection services, IMobilePlatform platform)
    {
        // Warnings go to stdout: visible with `xcrun devicectl device process launch --console` or in Xcode.
        services.AddLogging(builder => builder
            .AddSimpleConsole(options => options.SingleLine = true)
            .SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton(platform);
        services.AddEasyRedmineToolCore(new CorePlatform(
            Path.Combine(platform.DataDirectory, AppConstants.SettingsFileName), platform.SecretStore, platform.OpenUrl));

        // The built-in demo (App Store review, trying the app) answers on the device instead of a server.
        services.AddSingleton<DemoRedmineApiClient>();
        services.AddTransient<IEasyRedmineApiClient>(provider => new DemoAwareRedmineApiClient(
            provider.GetRequiredService<EasyRedmineApiClient>(),
            provider.GetRequiredService<DemoRedmineApiClient>()));

        services.AddTransient<WeekOverviewViewModel>();
        services.AddTransient<RecentWeeksViewModel>();
        services.AddTransient<MobileShellViewModel>();

        return services;
    }
}
