namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.Tickets;

/// <summary>A project that can be put on the team board.</summary>
public sealed partial class TeamBoardProjectViewModel(ProjectDto project, bool isSelected) : ObservableObject
{
    [ObservableProperty]
    private bool isSelected = isSelected;

    public int Id => project.Id;
    public string Name => project.Name;

    internal IReadOnlyList<ProjectAttribute> Attributes { get; } = ProjectAttribute.Of(project);
}

/// <summary>A single ticket on the team board, whatever its project. Without a ticket it is not readable right now.</summary>
public sealed partial class TeamBoardTicketViewModel(int id, IssueDto? ticket) : ObservableObject
{
    [ObservableProperty]
    private bool isSelected = true;

    public int Id => id;
    public string IdLabel => $"#{id}";
    public string Subject => ticket?.Subject ?? UiText.Instance[TextKeys.BoardTicketUnreadable];

    internal IssueDto? Ticket => ticket;

    internal void RefreshLabel() => OnPropertyChanged(nameof(Subject));
}

/// <summary>One status of the team board.</summary>
public sealed record TeamBoardColumn(string Title, IReadOnlyList<TeamBoardCard> Cards)
{
    public int Count => Cards.Count;
    public bool IsEmpty => Cards.Count == 0;
}

/// <summary>A ticket as shown in a column, rendered in the language at that time.</summary>
public sealed record TeamBoardCard(IssueDto Ticket)
{
    public int Id => Ticket.Id;
    public string IdLabel => $"#{Ticket.Id}";
    public string Subject => Ticket.Subject;
    public string Project => Ticket.Project?.Name ?? string.Empty;
    public string Tracker => Ticket.Tracker?.Name ?? string.Empty;
    public string Assignee => Ticket.AssignedTo?.Name ?? UiText.Instance[TextKeys.TicketsAssigneeUnassigned];
    public string Due { get; } = RedmineDates.TryParseSpentOn(Ticket.DueDate, out var due)
        ? UiText.Instance.Get(TextKeys.TicketsRowDue, UiFormats.Date(due))
        : string.Empty;
}
