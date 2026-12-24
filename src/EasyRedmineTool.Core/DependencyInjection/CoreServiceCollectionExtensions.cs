namespace EasyRedmineTool.Core.DependencyInjection;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>What differs between desktop and phone.</summary>
/// <param name="SecretStore">Null keeps the API key in the settings file.</param>
/// <param name="OpenUrl">Null opens links with the shell of the operating system.</param>
public sealed record CorePlatform(string SettingsFilePath, ISecretStore? SecretStore, Action<string>? OpenUrl = null);

public static class CoreServiceCollectionExtensions
{
    /// <summary>Everything desktop and phone have in common. A platform may replace a registration afterwards.</summary>
    public static IServiceCollection AddEasyRedmineToolCore(this IServiceCollection services, CorePlatform platform)
    {
        // The same managed handler everywhere, also on iOS. Redirects stay off: following one turns a POST into a
        // GET, so a booking would look successful without being created, and the API key would go to another address.
        // Singletons keep the client: its connections rotate for DNS and VPN changes, the handler itself stays.
        services.AddHttpClient<EasyRedmineApiClient>(client => client.Timeout = TimeSpan.FromSeconds(60))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                ConnectTimeout = TimeSpan.FromSeconds(15),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        services.AddTransient<IEasyRedmineApiClient>(provider => provider.GetRequiredService<EasyRedmineApiClient>());

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ILinkOpener>(new LinkOpener(platform.OpenUrl));
        services.AddSingleton<IAppSettingsService>(provider => new AppSettingsService(
            platform.SettingsFilePath,
            provider.GetRequiredService<ILogger<AppSettingsService>>(),
            platform.SecretStore));
        services.AddSingleton<IConnectionTestService, ConnectionTestService>();
        services.AddSingleton<ITicketService, TicketService>();
        services.AddSingleton<ITimeEntryService, TimeEntryService>();
        services.AddSingleton<SeriesBookingService>();

        services.AddTransient<SettingsViewModel>();
        services.AddTransient<TicketListViewModel>();
        services.AddTransient<TimeEntriesViewModel>();

        return services;
    }
}
