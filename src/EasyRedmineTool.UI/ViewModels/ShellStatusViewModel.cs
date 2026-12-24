namespace EasyRedmineTool.UI.ViewModels;

using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

using System.ComponentModel;

/// <summary>What every shell shows around its pages: progress of the day and notices about problems.</summary>
public sealed partial class ShellStatusViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _settings;
    private readonly TodayEntriesViewModel _today;
    private LocalizedMessage _persistenceWarning;
    private bool _disposed;

    /// <summary>An error nobody expected; the app goes on, but the last action may not have finished.</summary>
    [ObservableProperty]
    private bool hasUnexpectedError;

    [ObservableProperty]
    private double dailyTargetHours;

    public ShellStatusViewModel(IAppSettingsService settings, TodayEntriesViewModel today)
    {
        _settings = settings;
        _today = today;
        _settings.PersistenceFailed += OnPersistenceFailed;
        _settings.PersistenceSucceeded += OnPersistenceSucceeded;
        _today.PropertyChanged += OnTodayChanged;
        RefreshPersistenceWarning();
        RefreshDailyTarget();
    }

    public string DailyTargetDisplay => UiText.Instance.Get(TextKeys.ShellDailyTarget, UiFormats.Hours(DailyTargetHours));

    public string TodayBookedDisplay => _today.BookedHoursDisplay;

    public string TodayProgressLabel =>
        UiText.Instance.Get(TextKeys.ShellProgressLabel, _today.BookedHoursDisplay, UiFormats.Hours(DailyTargetHours));

    public double TodayProgressValue => Math.Min(_today.BookedHours, DailyTargetHours);

    public string TodayProgressSummary
    {
        get
        {
            var remaining = DailyTargetHours - _today.BookedHours;
            return remaining > 0
                ? UiText.Instance.Get(TextKeys.ShellProgressRemaining, _today.Summary, UiFormats.Hours(Math.Round(remaining, 2)))
                : UiText.Instance.Get(TextKeys.ShellProgressReached, _today.Summary);
        }
    }

    public string PersistenceWarning => _persistenceWarning.Render();

    public bool HasPersistenceWarning => !_persistenceWarning.IsEmpty;

    /// <summary>The user changed the weekly target.</summary>
    public void RefreshDailyTarget() =>
        DailyTargetHours = WorkTargets.DailyTargetHours(_settings.Load().WeeklyTargetHours);

    public void RefreshPersistenceWarning() => SetPersistenceWarning(_settings.LastPersistenceError ?? LocalizedMessage.None);

    [RelayCommand]
    private void DismissUnexpectedError() => HasUnexpectedError = false;

    partial void OnDailyTargetHoursChanged(double value)
    {
        OnPropertyChanged(nameof(DailyTargetDisplay));
        NotifyTodayProgress();
    }

    private void OnTodayChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TodayEntriesViewModel.BookedHours) or nameof(TodayEntriesViewModel.Summary))
        {
            NotifyTodayProgress();
        }
    }

    private void NotifyTodayProgress()
    {
        OnPropertyChanged(nameof(TodayBookedDisplay));
        OnPropertyChanged(nameof(TodayProgressLabel));
        OnPropertyChanged(nameof(TodayProgressValue));
        OnPropertyChanged(nameof(TodayProgressSummary));
    }

    // Saving happens in the background. By the time the notice arrives, a later save may have changed the result.
    private void OnPersistenceFailed(object? sender, PersistenceFailedEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (!_disposed && _settings.LastPersistenceError is not null) SetPersistenceWarning(e.Message);
    });

    private void OnPersistenceSucceeded(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (!_disposed && _settings.LastPersistenceError is null) SetPersistenceWarning(LocalizedMessage.None);
    });

    private void SetPersistenceWarning(LocalizedMessage message)
    {
        _persistenceWarning = message;
        OnPropertyChanged(nameof(PersistenceWarning));
        OnPropertyChanged(nameof(HasPersistenceWarning));
    }

    public void Dispose()
    {
        _disposed = true;
        _settings.PersistenceFailed -= OnPersistenceFailed;
        _settings.PersistenceSucceeded -= OnPersistenceSucceeded;
        _today.PropertyChanged -= OnTodayChanged;
    }
}
