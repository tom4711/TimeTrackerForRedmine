namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;

public partial class TicketListItemViewModel : ObservableObject, ILocalizedRefresh
{
    private readonly TimeProvider _clock;

    public IssueDto Ticket { get; }

    [ObservableProperty]
    private bool isFavorite;

    public TicketListItemViewModel(IssueDto ticket, bool isFavorite, TimeProvider clock)
    {
        Ticket = ticket;
        _clock = clock;
        IsFavorite = isFavorite;
        UiText.Track(this);
    }

    public void RefreshLocalized() => OnPropertyChanged(string.Empty);

    public string IdLabel => $"#{Ticket.Id}";

    public string StatusLabel => Ticket.Status?.Name ?? string.Empty;

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusLabel);

    /// <summary>Project, tracker and priority for the compact second line of a ticket row.</summary>
    public string SecondaryLine
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Ticket.Project?.Name)) parts.Add(Ticket.Project.Name);
            if (!string.IsNullOrWhiteSpace(Ticket.Tracker?.Name)) parts.Add(Ticket.Tracker.Name);
            if (!string.IsNullOrWhiteSpace(Ticket.Priority?.Name)) parts.Add(Ticket.Priority.Name);
            if (TryGetDueDate(out var due)) parts.Add(UiText.Instance.Get(TextKeys.TicketsRowDue, UiFormats.Date(due)));
            return string.Join(" · ", parts);
        }
    }

    public string LastBookedShort =>
        Ticket.LastTimeEntryOn is { } last
            ? last.Date == _clock.Today() ? UiText.Instance[TextKeys.TicketsRowLastBookedToday]
            : last.Date == _clock.Today().AddDays(-1) ? UiText.Instance[TextKeys.TicketsRowLastBookedYesterday]
            : UiFormats.Date(last)
            : "–";

    public string FavoriteToggleLabel => UiText.Instance[IsFavorite ? TextKeys.TicketsRowFavoriteRemove : TextKeys.TicketsRowFavoriteAdd];

    partial void OnIsFavoriteChanged(bool value) => OnPropertyChanged(nameof(FavoriteToggleLabel));

    private bool TryGetDueDate(out DateTime dueDate)
    {
        dueDate = default;

        if (string.IsNullOrWhiteSpace(Ticket.DueDate))
        {
            return false;
        }

        return RedmineDates.TryParseSpentOn(Ticket.DueDate, out dueDate);
    }
}
