namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;
using System.Globalization;

/// <summary>One calendar week of the own time entries: total against the weekly target, hours per day and per ticket.</summary>
public partial class WeekOverviewViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private readonly TimeProvider _clock;
    private readonly LatestOperation _load;
    private IReadOnlyList<TimeEntryDto> _entries = [];
    private LocalizedMessage _error;

    public WeekOverviewViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService, TimeProvider? clock = null)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _clock = clock ?? TimeProvider.System;
        _load = new(appSettingsService.Connection, busy => IsBusy = busy);
        appSettingsService.Connection.Changed += OnConnectionChanged;
        monday = WorkCalendar.MondayOf(_clock.Today());
        Publish();
    }

    [ObservableProperty]
    private DateTime monday;

    [ObservableProperty]
    private bool isBusy;

    /// <summary>Whether <see cref="Monday"/>'s entries are shown; until then the figures are blank, not zero.</summary>
    [ObservableProperty]
    private bool isLoaded;

    public ObservableCollection<WeekOverviewDay> Days { get; } = [];
    public ObservableCollection<WeekOverviewTicket> Tickets { get; } = [];

    public bool IsCurrentWeek => Monday == WorkCalendar.MondayOf(_clock.Today());
    public bool CanShowNextWeek => Monday < WorkCalendar.MondayOf(_clock.Today());
    public string Title => UiText.Instance.Get(TextKeys.WeekLabel, ISOWeek.GetWeekOfYear(Monday));
    public string RangeLabel => $"{UiFormats.ShortDate(Monday)} – {UiFormats.Date(Monday.AddDays(6))}";
    public double TargetHours => WorkTargets.NormalizeWeeklyTargetHours(_appSettingsService.Load().WeeklyTargetHours);
    public double TotalHours => Math.Round(_entries.Sum(entry => entry.Hours), 2);
    public double ProgressValue => Math.Min(TotalHours, TargetHours);
    public string TotalLabel => IsLoaded
        ? UiText.Instance.Get(TextKeys.ShellProgressLabel, UiFormats.Hours(TotalHours), UiFormats.Hours(TargetHours))
        : "–";

    public string TargetCaption
    {
        get
        {
            if (!IsLoaded) return string.Empty;
            var remaining = Math.Round(TargetHours - TotalHours, 2);
            return remaining > 0
                ? UiText.Instance.Get(TextKeys.SummaryCaptionRemaining, UiFormats.Hours(remaining))
                : UiText.Instance.Get(TextKeys.SummaryCaptionTargetReached, UiFormats.Hours(-remaining));
        }
    }

    public string ErrorMessage => _error.Render();
    public bool HasError => !_error.IsEmpty;
    public bool HasTickets => Tickets.Count > 0;
    public bool IsEmpty => IsLoaded && Tickets.Count == 0;

    [RelayCommand]
    private Task ShowPreviousWeekAsync() => ShowWeekAsync(Monday.AddDays(-7));

    [RelayCommand]
    private Task ShowNextWeekAsync() => CanShowNextWeek ? ShowWeekAsync(Monday.AddDays(7)) : Task.CompletedTask;

    [RelayCommand]
    public Task ShowCurrentWeekAsync() => ShowWeekAsync(WorkCalendar.MondayOf(_clock.Today()));

    private Task ShowWeekAsync(DateTime week)
    {
        if (week != Monday)
        {
            Clear();
            Monday = week;
            Publish();
        }

        return ReloadAsync();
    }

    /// <summary>Loads the shown week again. Figures already on screen stay until the answer is there.</summary>
    [RelayCommand]
    public async Task ReloadAsync()
    {
        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            Reset();
            return;
        }

        using var operation = _load.Start();
        var week = Monday;
        try
        {
            var result = await _timeEntryService.GetMyTimeEntriesAsync(
                settings.GetConnection(), week, week.AddDays(6), operation.Token);
            if (!operation.IsCurrent)
            {
                return;
            }

            if (result.Success)
            {
                _entries = result.Entries.Where(entry =>
                    RedmineDates.TryParseSpentOn(entry.Spent_On) is { } date &&
                    date >= week && date <= week.AddDays(6)).ToList();
                _error = LocalizedMessage.None;
                IsLoaded = true;
            }
            else
            {
                _error = result.Localized;
            }

            Publish();
        }
        catch (OperationCanceledException) when (!operation.IsCurrent)
        {
            // A newer load replaced this one.
        }
    }

    private void OnConnectionChanged(object? sender, EventArgs e) => Reset();

    /// <summary>Forgets the loaded entries and returns to the current week.</summary>
    private void Reset()
    {
        _load.Cancel();
        Clear();
        Monday = WorkCalendar.MondayOf(_clock.Today());
        Publish();
    }

    public override void RefreshLocalized() => Publish();

    private void Clear()
    {
        _entries = [];
        _error = LocalizedMessage.None;
        IsLoaded = false;
    }

    private void Publish()
    {
        var settings = _appSettingsService.Load();
        var dailyTarget = WorkTargets.DailyTargetHours(settings.WeeklyTargetHours);
        var byDay = _entries
            .Select(entry => (Date: RedmineDates.TryParseSpentOn(entry.Spent_On), entry.Hours))
            .Where(item => item.Date.HasValue)
            .GroupBy(item => item.Date!.Value)
            .ToDictionary(group => group.Key, group => Math.Round(group.Sum(item => item.Hours), 2));
        // Bars are relative to the daily target, or to the longest day if one exceeds it.
        var scale = Math.Max(dailyTarget, byDay.Count == 0 ? 0 : byDay.Values.Max());

        Days.Clear();
        for (var offset = 0; offset < 7; offset++)
        {
            var date = Monday.AddDays(offset);
            var hours = byDay.GetValueOrDefault(date);
            if (offset >= WorkTargets.WorkDaysPerWeek && hours <= 0) continue;
            Days.Add(new WeekOverviewDay(
                UiFormats.ShortWeekday(date),
                IsLoaded ? UiFormats.Hours(hours) : "–",
                scale > 0 ? hours / scale : 0,
                date == _clock.Today()));
        }

        var subjects = settings.CachedTickets
            .GroupBy(ticket => ticket.Id)
            .ToDictionary(group => group.Key, group => group.First().Subject);
        Tickets.Clear();
        foreach (var ticket in WeeklySummaryBuilder.Build(_entries, subjects).SelectMany(row => row.Tickets))
        {
            Tickets.Add(new WeekOverviewTicket(
                ticket.IssueId,
                ticket.Subject ?? UiText.Instance[TextKeys.SummaryUnknownTicket],
                UiFormats.Hours(ticket.Hours)));
        }

        OnPropertyChanged(string.Empty);
    }

    public void Dispose()
    {
        _appSettingsService.Connection.Changed -= OnConnectionChanged;
        _load.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <param name="Share">Bar length between 0 and 1.</param>
public sealed record WeekOverviewDay(string Label, string HoursDisplay, double Share, bool IsToday);

public sealed record WeekOverviewTicket(int IssueId, string Subject, string HoursDisplay)
{
    public string IdLabel => $"#{IssueId}";
}
