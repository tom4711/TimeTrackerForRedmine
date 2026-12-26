namespace EasyRedmineTool.Desktop.DependencyInjection;

using EasyRedmineTool.Core.DependencyInjection;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Desktop.Platform;
using EasyRedmineTool.Desktop.ViewModels;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using System;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddEasyRedmineTool(this IServiceCollection services)
    {
        services.AddLogging(builder =>
        {
            builder.AddSimpleConsole(options => options.SingleLine = true);
            builder.SetMinimumLevel(LogLevel.Information);
        });

        services.AddEasyRedmineToolCore(new CorePlatform(
            AppSettingsService.DefaultSettingsFilePath, DesktopSecretStore.CreateForCurrentPlatform()));

        services.AddHttpClient<IUpdateCheckService, UpdateCheckService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        services.AddTransient(provider => new AboutViewModel(provider.GetRequiredService<ILinkOpener>(), LibraryVersions.All));
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<TeamBoardViewModel>();
        services.AddTransient<WeeklySummaryViewModel>();
        services.AddTransient<SeriesBookingViewModel>();

        return services;
    }
}

