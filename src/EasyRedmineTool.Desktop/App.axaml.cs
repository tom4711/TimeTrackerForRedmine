namespace EasyRedmineTool.Desktop;

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

using Avalonia.Platform;
using Avalonia.Threading;

using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Desktop.DependencyInjection;
using EasyRedmineTool.Desktop.Platform;
using EasyRedmineTool.Desktop.ViewModels;
using EasyRedmineTool.Desktop.Views;

using Microsoft.Extensions.DependencyInjection;

using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

public partial class App : Application
{
    public IServiceProvider? Services { get; private set; }
    private bool _shutdownRequested;
    private bool _shutdownComplete;
    private bool _quitConfirmed;
    private readonly UnexpectedErrorGuard _errorGuard = new();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddEasyRedmineTool();
        serviceCollection.AddLogging(builder => builder
            .AddProvider(new FileLoggerProvider(AppSettingsService.DefaultLogDirectory))
            // Request logs would fill the file and name what the user searched for.
            .AddFilter<FileLoggerProvider>("System.Net.Http", LogLevel.Warning));
        Services = serviceCollection.BuildServiceProvider();
        ErrorLog.Logger = Services.GetRequiredService<ILogger<App>>();
        ErrorLog.RegisterProcessHandlers();
        Dispatcher.UIThread.UnhandledException += OnUnhandledUiException;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            UiLanguages.Apply(UiLanguages.Resolve(CultureInfo.CurrentUICulture, null), persist: false, settings: null);
            var settings = Services.GetRequiredService<IAppSettingsService>();
            var window = new MainWindow();
            var content = window.Content;
            window.Content = new TextBlock { Text = UiText.Instance[TextKeys.StartupLoading], Margin = new Thickness(24) };
            desktop.MainWindow = window;
            InitializeDesktopAsync(window, content, settings).Forget();
            // The close button of the window: ask before the window is gone.
            window.Closing += (_, e) =>
            {
                if (_shutdownComplete || e.CloseReason == WindowCloseReason.OSShutdown) return;
                if (AskAboutRunningTimer(window)) e.Cancel = true;
            };
            desktop.ShutdownRequested += (_, e) =>
            {
                if (_shutdownComplete) return;
                if (AskAboutRunningTimer(window))
                {
                    e.Cancel = true;
                    return;
                }

                (window.DataContext as MainWindowViewModel)?.TimeEntriesViewModel.Timers.MarkAppClosed();
                e.Cancel = true;
                if (_shutdownRequested) return;
                _shutdownRequested = true;
                FlushAndShutdownAsync(desktop, settings).Forget();
            };
            desktop.Exit += (_, _) => (Services as IDisposable)?.Dispose();
        }

        ApplyMacOsDockIcon();

        base.OnFrameworkInitializationCompleted();
    }

    private void OnUnhandledUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (!_errorGuard.CanContinueAfter(e.Exception) ||
            (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow?.DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        shell.Status.HasUnexpectedError = true;
        e.Handled = true;
    }

    private async Task InitializeDesktopAsync(MainWindow window, object? content, IAppSettingsService settings)
    {
        try
        {
            await settings.InitializeAsync();
            if (_shutdownRequested) return;
            var saved = settings.Load().UiLanguage;
            var resolved = UiLanguages.Resolve(CultureInfo.CurrentUICulture, saved);
            UiLanguages.Apply(resolved, persist: !string.Equals(saved, resolved, StringComparison.Ordinal), settings);
            var viewModel = Services!.GetRequiredService<MainWindowViewModel>();
            viewModel.TimeEntriesViewModel.Timers.QuitConfirmed += (_, _) =>
            {
                _quitConfirmed = true;
                (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.TryShutdown();
            };
            window.DataContext = viewModel;
            window.Content = content;
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
            window.Content = new TextBlock
            {
                Text = UiText.Instance[TextKeys.StartupInitFailedDesktop],
                TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Thickness(24)
            };
        }
    }

    /// <summary>Shows the question about a running timer; true means quitting has to wait for the answer.</summary>
    private bool AskAboutRunningTimer(Window window)
    {
        if (_quitConfirmed || window.DataContext is not MainWindowViewModel { TimeEntriesViewModel.Timers: var timers } ||
            !timers.ShouldAskBeforeQuit)
        {
            return false;
        }

        timers.AskBeforeQuit();
        window.Activate();
        return true;
    }

    private async Task FlushAndShutdownAsync(IClassicDesktopStyleApplicationLifetime desktop, IAppSettingsService settings)
    {
        while (true)
        {
            try
            {
                var flushTask = settings.FlushAsync();
                using var timeout = new CancellationTokenSource();
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(10), timeout.Token);
                var completedTask = await Task.WhenAny(flushTask, timeoutTask);
                if (completedTask == flushTask)
                {
                    timeout.Cancel();
                    await flushTask;
                    break;
                }

                _ = flushTask.ContinueWith(
                    task => _ = task.Exception,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
            }
            catch (Exception ex)
            {
                ErrorLog.Report(ex);
                // Offer a retry or an explicit choice to exit without the pending settings.
            }

            Services?.GetService<ILogger<App>>()?.LogWarning("Pending settings could not be persisted at shutdown.");
            if (!await ShowPersistenceFailureDialogAsync(desktop.MainWindow)) break;
        }

        _shutdownComplete = true;
        desktop.Shutdown();
    }

    private static async Task<bool> ShowPersistenceFailureDialogAsync(Window? owner)
    {
        if (owner is null) return false;

        var dialog = new Window
        {
            Title = UiText.Instance[TextKeys.StartupPersistTitle],
            Width = 440,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right
        };
        var retry = new Button { Content = UiText.Instance[TextKeys.StartupRetry] };
        retry.Click += (_, _) => dialog.Close(true);
        var exit = new Button { Content = UiText.Instance[TextKeys.StartupQuitAnyway] };
        exit.Click += (_, _) => dialog.Close(false);
        buttons.Children.Add(retry);
        buttons.Children.Add(exit);
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = UiText.Instance[TextKeys.StartupPersistBody],
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                buttons
            }
        };
        return await dialog.ShowDialog<bool>(owner);
    }

    private static void ApplyMacOsDockIcon()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        try
        {
            using var icnsStream = AssetLoader.Open(new Uri("avares://EasyRedmineTool.Desktop/Assets/app-icon.icns"));
            MacOsDockIcon.ApplyFromStream(icnsStream, ".icns");
        }
        catch
        {
            try
            {
                using var pngStream = AssetLoader.Open(new Uri("avares://EasyRedmineTool.Desktop/Assets/app-icon.png"));
                MacOsDockIcon.ApplyFromStream(pngStream, ".png");
            }
            catch
            {
                // Dock icon is optional; .app bundles use Info.plist instead.
            }
        }
    }
}
