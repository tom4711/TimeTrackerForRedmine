namespace EasyRedmineTool.Mobile.Tests;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Mobile.ViewModels;
using EasyRedmineTool.Mobile.Views;

using Microsoft.Extensions.DependencyInjection;

public sealed class UnexpectedErrorTests
{
    [AvaloniaFact]
    public async Task Notice_about_an_unexpected_error_stays_until_it_is_dismissed()
    {
        await using var provider = new ServiceCollection()
            .AddEasyRedmineToolMobile(new FallbackMobilePlatform())
            .AddSingleton<IAppSettingsService>(new MemorySettings(new AppSettings()))
            .BuildServiceProvider();
        using var shell = provider.GetRequiredService<MobileShellViewModel>();
        var window = new Window { Width = 393, Height = 852, Content = new MainView { DataContext = shell } };
        window.Show();
        try
        {
            shell.Status.HasUnexpectedError = true;
            Assert.True(IsNoticeVisible(window));
            shell.Status.DismissUnexpectedErrorCommand.Execute(null);
            Assert.False(IsNoticeVisible(window));
        }
        finally { window.Close(); }
    }

    private static bool IsNoticeVisible(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        return window.GetVisualDescendants().OfType<TextBlock>()
            .Any(text => text.IsEffectivelyVisible && text.Text == UiText.Instance[TextKeys.ShellUnexpectedError]);
    }
}
