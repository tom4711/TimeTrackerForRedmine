namespace EasyRedmineTool.Mobile;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Mobile.ViewModels;
using EasyRedmineTool.Mobile.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using System.Globalization;

public partial class App : Application
{
    /// <summary>Set by the native head before Avalonia starts.</summary>
    public static IMobilePlatform Platform { get; set; } = new FallbackMobilePlatform();

    private readonly UnexpectedErrorGuard _errorGuard = new();

    public IServiceProvider? Services { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        UiLanguages.Apply(UiLanguages.Resolve(CultureInfo.CurrentUICulture, null), persist: false, settings: null);
        RedmineLinks.UrlOpener = Platform.OpenUrl;
        Services = new ServiceCollection().AddEasyRedmineToolMobile(Platform).BuildServiceProvider();
        ErrorLog.Logger = Services.GetRequiredService<ILogger<App>>();
        ErrorLog.RegisterProcessHandlers();
        Dispatcher.UIThread.UnhandledException += OnUnhandledUiException;

        if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            var view = new MainView();
            singleView.MainView = view;
            InitializeAsync(view, Services.GetRequiredService<IAppSettingsService>()).Forget();
        }

        if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
        {
            activatable.Activated += (_, _) => CurrentShell()?.OnResumed();
            activatable.Deactivated += (_, _) =>
            {
                CurrentShell()?.OnSuspended();
                FlushQuietlyAsync().Forget();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnUnhandledUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (!_errorGuard.CanContinueAfter(e.Exception) || CurrentShell() is not { } shell) return;
        shell.HasUnexpectedError = true;
        e.Handled = true;
    }

    private MobileShellViewModel? CurrentShell() =>
        (ApplicationLifetime as ISingleViewApplicationLifetime)?.MainView?.DataContext as MobileShellViewModel;

    private async Task InitializeAsync(MainView view, IAppSettingsService settings)
    {
        try
        {
            await settings.InitializeAsync();
            var saved = settings.Load().UiLanguage;
            var resolved = UiLanguages.Resolve(CultureInfo.CurrentUICulture, saved);
            UiLanguages.Apply(resolved, persist: !string.Equals(saved, resolved, StringComparison.Ordinal), settings);
            view.DataContext = Services!.GetRequiredService<MobileShellViewModel>();
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
            view.ShowStartupError(UiText.Instance[TextKeys.StartupInitFailedMobile]);
        }
    }

    private async Task FlushQuietlyAsync()
    {
        try
        {
            if (Services?.GetService<IAppSettingsService>() is { } settings) await settings.FlushAsync();
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
            // The shell already shows persistence warnings; backgrounding must not crash the app.
        }
    }
}
