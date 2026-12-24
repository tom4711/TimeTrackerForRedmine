namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;

using System.ComponentModel;

/// <summary>One bar of the weekly hours chart in the summary view.</summary>
public partial class WeeklyChartBarViewModel : ObservableObject, ILocalizedRefresh
{
    public WeeklyChartBarViewModel(int year, int week, DateTime monday, double hours, WeekSummary? source)
    {
        Year = year;
        Week = week;
        Monday = monday;
        Hours = hours;
        Source = source;
        UiText.Track(this);
    }

    public int Year { get; }

    public int Week { get; }

    public DateTime Monday { get; }

    public double Hours { get; }

    public WeekSummary? Source { get; }

    public string Label => UiText.Instance.Get(TextKeys.WeekLabel, Week);

    public string HoursLabel => IsFuture ? string.Empty : UiFormats.Hours(Hours);

    public string ToolTip => $"{Label} / {Year}: {UiFormats.Hours(Hours)}";

    public bool HasTickets => Source?.Tickets.Count > 0;

    public double BarHeight { get; init; }

    public bool IsCurrentWeek { get; init; }

    public bool IsFuture { get; init; }

    public bool IsBelowTarget { get; init; }

    public bool IsRegular => !IsCurrentWeek && !IsFuture && !IsBelowTarget;

    [ObservableProperty]
    private bool isSelected;

    public void RefreshLocalized() => OnPropertyChanged(string.Empty);
}

/// <summary>A ticket with its hours and its share of the shown total.</summary>
public sealed class TicketShareRowViewModel : INotifyPropertyChanged, ILocalizedRefresh
{
    public TicketShareRowViewModel() => UiText.Track(this);

    public event PropertyChangedEventHandler? PropertyChanged;

    public required int IssueId { get; init; }

    /// <summary>Null when the ticket is unknown.</summary>
    public required string? KnownSubject { get; init; }

    public string Subject => KnownSubject ?? UiText.Instance[TextKeys.SummaryUnknownTicket];

    public required double Hours { get; init; }

    public required double Share { get; init; }

    public string IdLabel => $"#{IssueId}";

    public string HoursDisplay => UiFormats.Hours(Hours);

    public void RefreshLocalized() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
