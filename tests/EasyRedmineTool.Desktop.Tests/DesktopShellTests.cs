namespace EasyRedmineTool.Desktop.Tests;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Desktop.DependencyInjection;
using EasyRedmineTool.Desktop.ViewModels;
using EasyRedmineTool.Desktop.Views;
using EasyRedmineTool.Testing;

using Microsoft.Extensions.DependencyInjection;

public sealed class DesktopShellTests
{
    [Fact]
    public void Every_registered_service_can_be_built()
    {
        using var services = new ServiceCollection().AddEasyRedmineTool()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.NotNull(services);
    }

    [AvaloniaFact]
    public void Exactly_one_page_is_open()
    {
        using var services = new ServiceCollection().AddEasyRedmineTool()
            .AddSingleton<IAppSettingsService>(new MemorySettings(new AppSettings { WeeklyTargetHours = 30 }))
            .AddSingleton<IUpdateCheckService, NoUpdates>()
            .BuildServiceProvider();
        using var shell = services.GetRequiredService<MainWindowViewModel>();

        Assert.Equal([MainPage.Settings], Visible(shell));
        Assert.Equal(6, shell.Status.DailyTargetHours);

        shell.OpenTicketListCommand.Execute(null);
        Assert.Equal([MainPage.TicketList], Visible(shell));
        shell.OpenTeamBoardCommand.Execute(null);
        Assert.Equal([MainPage.TeamBoard], Visible(shell));
        shell.OpenTimeEntriesCommand.Execute(null);
        Assert.Equal([MainPage.TimeEntries], Visible(shell));
        shell.OpenWeeklySummaryCommand.Execute(null);
        Assert.Equal([MainPage.WeeklySummary], Visible(shell));
        shell.OpenSeriesBookingCommand.Execute(null);
        Assert.Equal([MainPage.SeriesBooking], Visible(shell));
        shell.OpenAboutCommand.Execute(null);
        Assert.Equal([MainPage.About], Visible(shell));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_team_board_is_in_the_menu_only_when_switched_on(bool isEnabled)
    {
        var settings = new MemorySettings(new AppSettings { IsTeamBoardEnabled = isEnabled });
        using var services = new ServiceCollection().AddEasyRedmineTool()
            .AddSingleton<IAppSettingsService>(settings)
            .AddSingleton<IUpdateCheckService, NoUpdates>()
            .BuildServiceProvider();
        using var shell = services.GetRequiredService<MainWindowViewModel>();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        var entry = window.GetVisualDescendants().OfType<Button>().Single(button => button.Command == shell.OpenTeamBoardCommand);
        Assert.Equal(isEnabled, entry.IsVisible);

        shell.SettingsViewModel.IsTeamBoardEnabled = !isEnabled;

        Assert.Equal(!isEnabled, entry.IsVisible);
        Assert.Equal(!isEnabled, settings.Value.IsTeamBoardEnabled);
        window.Close();
    }

    private static MainPage[] Visible(MainWindowViewModel shell) =>
        [.. new (MainPage Page, bool IsVisible)[]
        {
            (MainPage.Settings, shell.IsSettingsVisible),
            (MainPage.TicketList, shell.IsTicketListVisible),
            (MainPage.TeamBoard, shell.IsTeamBoardVisible),
            (MainPage.TimeEntries, shell.IsTimeEntriesVisible),
            (MainPage.WeeklySummary, shell.IsWeeklySummaryVisible),
            (MainPage.SeriesBooking, shell.IsSeriesBookingVisible),
            (MainPage.About, shell.IsAboutVisible)
        }.Where(item => item.IsVisible).Select(item => item.Page)];

    private sealed class NoUpdates : IUpdateCheckService
    {
        public Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(UpdateCheckResult.UpToDate);
    }
}
