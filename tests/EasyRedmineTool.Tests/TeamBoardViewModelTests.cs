namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;

public sealed class TeamBoardViewModelTests : IDisposable
{
    private static readonly StatusDto New = new() { Id = 1, Name = "Neu" };
    private static readonly StatusDto Active = new() { Id = 2, Name = "Aktiv" };
    private static readonly StatusDto Done = new() { Id = 5, Name = "Abgeschlossen", IsClosed = true };

    private readonly BoardService _service = new();
    private readonly MemorySettings _settings = new(new AppSettings { BaseUrl = "https://a.example", ApiKey = "a" });
    private TeamBoardViewModel? _board;

    private TeamBoardViewModel Board => _board ??= new(_service, _settings, new ManualClock());

    public void Dispose()
    {
        _board?.Dispose();
        UiLanguages.Use("de");
    }

    private void Remember(TeamBoardSelection selection) => _settings.Update(settings => settings with { TeamBoard = selection });

    private string[] Shown() => [.. Board.Columns.Select(column => $"{column.Title}: {string.Join(',', column.Cards.Select(card => card.Id))}")];

    private static IssueDto Ticket(int id, StatusDto? status, int projectId = 1, string project = "Website") =>
        new() { Id = id, Subject = $"Ticket {id}", Status = status, Project = new() { Id = projectId, Name = project } };

    [Fact]
    public async Task Without_a_connection_nothing_is_requested()
    {
        _settings.Value = new AppSettings();

        await Board.LoadAsync();

        Assert.Equal(0, _service.ProjectCalls);
        Assert.Equal(UiText.Instance[TextKeys.BoardStatusNotConfigured], Board.StatusMessage);
    }

    [Fact]
    public async Task Only_tickets_of_chosen_projects_are_requested_and_shown_by_status()
    {
        Remember(new() { ProjectIds = [1, 2] });
        _service.Tickets[1] = [Ticket(12, New), Ticket(11, Done), Ticket(10, New)];
        _service.Tickets[2] = [Ticket(20, Active, 2, "App")];

        await Board.LoadAsync();

        Assert.Equal([1, 2], Assert.Single(_service.TicketCalls).Order());
        Assert.Equal(["Aktiv: 20", "Neu: 10,12", "Abgeschlossen: 11"], Shown());
        Assert.Equal(["App", "Intern", "Website"], Board.Projects.Select(project => project.Name));
        Assert.Equal(["App", "Website"], Board.Projects.Where(project => project.IsSelected).Select(project => project.Name));
        Assert.Equal(UiText.Instance.Get(TextKeys.BoardStatusLoaded, 4), Board.StatusMessage);
        Assert.False(Board.IsBusy);
        Assert.False(Board.IsConfigurationOpen);
    }

    [Fact]
    public async Task Without_a_choice_the_configuration_opens_and_no_ticket_is_requested()
    {
        await Board.LoadAsync();

        Assert.Empty(_service.TicketCalls);
        Assert.Empty(Board.Columns);
        Assert.True(Board.IsEmpty);
        Assert.True(Board.IsConfigurationOpen);
        Assert.Equal(3, Board.Projects.Count);
    }

    [Fact]
    public async Task Tickets_with_an_unknown_status_get_columns_of_their_own()
    {
        Remember(new() { ProjectIds = [1] });
        _service.Tickets[1] = [Ticket(1, new StatusDto { Id = 99, Name = "Intern" }), Ticket(2, null)];

        await Board.LoadAsync();

        Assert.Equal(["Intern: 1", $"{UiText.Instance[TextKeys.BoardUnknownStatus]}: 2"], Shown().Skip(3));
    }

    [Fact]
    public async Task Choosing_a_project_requests_only_its_tickets_and_is_remembered()
    {
        Remember(new() { ProjectIds = [1, 77] });
        _service.Tickets[1] = [Ticket(10, New)];
        _service.Tickets[2] = [Ticket(20, New, 2, "App")];
        await Board.LoadAsync();

        Board.Projects.Single(project => project.Id == 2).IsSelected = true;

        Assert.Equal([2], _service.TicketCalls[^1]);
        Assert.Contains("Neu: 20,10", Shown());
        // 77 is not in the list right now, for example archived; that is no reason to forget it.
        Assert.Equal([1, 77, 2], _settings.Value.TeamBoard.ProjectIds);

        Board.Projects.Single(project => project.Id == 1).IsSelected = false;

        Assert.Equal(2, _service.TicketCalls.Count);
        Assert.Contains("Neu: 20", Shown());
        Assert.Equal([77, 2], _settings.Value.TeamBoard.ProjectIds);
    }

    [Fact]
    public async Task Changing_the_choice_while_loading_ends_with_the_newest_choice()
    {
        Remember(new() { ProjectIds = [1] });
        _service.Tickets[1] = [Ticket(10, New)];
        _service.Tickets[2] = [Ticket(20, New, 2, "App")];
        _service.PendingTickets = new();
        var first = Board.LoadAsync();
        Assert.True(Board.IsBusy);
        Assert.Equal(3, Board.Projects.Count);

        var pending = _service.PendingTickets;
        _service.PendingTickets = null;
        Board.Projects.Single(project => project.Id == 2).IsSelected = true;
        pending.SetResult();
        await first;

        Assert.Contains("Neu: 20,10", Shown());
        Assert.False(Board.IsBusy);
    }

    [Fact]
    public async Task A_project_that_cannot_be_read_is_named()
    {
        Remember(new() { ProjectIds = [1, 3] });
        _service.Tickets[1] = [Ticket(10, New)];

        await Board.LoadAsync();

        Assert.Contains("Neu: 10", Shown());
        Assert.Contains(UiText.Instance.Get(TextKeys.BoardStatusUnreadable, "Intern"), Board.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_load_keeps_the_board_and_says_why()
    {
        Remember(new() { ProjectIds = [1] });
        _service.Tickets[1] = [Ticket(10, New)];
        await Board.LoadAsync();
        _service.Failure = new InvalidOperationException("Server weg");

        await Board.ReloadCommand.ExecuteAsync(null);

        Assert.Contains("Neu: 10", Shown());
        Assert.Equal(UiText.Instance.Get(TextKeys.BoardStatusLoadFailed, "Server weg"), Board.StatusMessage);
        Assert.False(Board.IsBusy);
    }

    [Fact]
    public async Task The_project_list_can_be_filtered_by_every_field_without_changing_the_choice()
    {
        Remember(new() { ProjectIds = [1] });
        await Board.LoadAsync();
        Assert.Equal(["name", "identifier", "status", "public", "parent", "cf_4"], Board.FilterFields.Select(field => field.Value));
        Assert.Equal("Kunde", Board.FilterFields[^1].Label);

        Board.SelectedFilterField = Board.FilterFields.Single(field => field.Value == "cf_4");
        Assert.Equal(["ACME", "Beta"], Board.FilterValues.Select(value => value.Label));
        Assert.Equal(3, Board.Projects.Count);

        Board.SelectedFilterValue = Board.FilterValues.Single(value => value.Value == "Beta");

        // The App project has both customers.
        Assert.Equal(["App", "Intern"], Board.Projects.Select(project => project.Name));
        Assert.Equal(UiText.Instance.Get(TextKeys.BoardProjectCount, 2, 3), Board.ProjectCountText);
        Assert.Equal([1], _settings.Value.TeamBoard.ProjectIds);
        Assert.Equal(("cf_4", "Beta"), (_settings.Value.TeamBoard.FilterField, _settings.Value.TeamBoard.FilterValue));

        Board.SelectedFilterField = Board.FilterFields.Single(field => field.Value == "status");
        Assert.Null(Board.SelectedFilterValue);
        Assert.Equal(["Aktiv", "Geschlossen"], Board.FilterValues.Select(value => value.Label));

        Board.ClearFilterCommand.Execute(null);
        Assert.Null(Board.SelectedFilterField);
        Assert.Empty(Board.FilterValues);
        Assert.Equal(3, Board.Projects.Count);
        Assert.Null(_settings.Value.TeamBoard.FilterField);
    }

    [Fact]
    public async Task The_filter_returns_after_a_restart()
    {
        Remember(new() { FilterField = "public", FilterValue = "false" });

        await Board.LoadAsync();

        Assert.Equal(("public", "nein"), (Board.SelectedFilterField?.Value, Board.SelectedFilterValue?.Label));
        Assert.Equal(["Intern"], Board.Projects.Select(project => project.Name));
    }

    [Fact]
    public async Task A_single_ticket_can_be_added_and_removed()
    {
        await Board.LoadAsync();
        _service.Single[500] = Ticket(500, Active, 9, "Fremd");
        Board.TicketIdToAdd = " #500 ";

        await Board.AddTicketCommand.ExecuteAsync(null);

        Assert.Contains("Aktiv: 500", Shown());
        Assert.False(Board.IsEmpty);
        Assert.Equal(string.Empty, Board.TicketIdToAdd);
        Assert.Equal([500], _settings.Value.TeamBoard.TicketIds);
        Assert.Equal(UiText.Instance.Get(TextKeys.BoardTicketAdded, 500), Board.StatusMessage);

        var choice = Assert.Single(Board.ExtraTickets);
        choice.IsSelected = false;
        Assert.Empty(Board.Columns);
        Assert.Empty(_settings.Value.TeamBoard.TicketIds);

        Board.TicketIdToAdd = "500";
        await Board.AddTicketCommand.ExecuteAsync(null);
        Assert.True(Assert.Single(Board.ExtraTickets).IsSelected);
        Assert.Contains("Aktiv: 500", Shown());
    }

    [Theory]
    [InlineData("abc", TextKeys.TicketsStatusInvalidId)]
    [InlineData("0", TextKeys.TicketsStatusInvalidId)]
    [InlineData("41", TextKeys.TicketsStatusNotFound)]
    public async Task A_ticket_that_cannot_be_added_is_explained(string input, string message)
    {
        await Board.LoadAsync();
        Board.TicketIdToAdd = input;

        await Board.AddTicketCommand.ExecuteAsync(null);

        Assert.Equal(UiText.Instance[message], Board.StatusMessage);
        Assert.Empty(_settings.Value.TeamBoard.TicketIds);
    }

    [Fact]
    public async Task A_remembered_ticket_that_became_unreadable_stays_in_the_list()
    {
        Remember(new() { TicketIds = [500, 501] });
        _service.Single[500] = Ticket(500, Active);

        await Board.LoadAsync();

        Assert.Contains("Aktiv: 500", Shown());
        Assert.Equal(["Ticket 500", UiText.Instance[TextKeys.BoardTicketUnreadable]], Board.ExtraTickets.Select(ticket => ticket.Subject));
        Assert.Equal([500, 501], _settings.Value.TeamBoard.TicketIds);
    }

    [Fact]
    public async Task A_ticket_that_belongs_to_a_chosen_project_is_shown_once()
    {
        Remember(new() { ProjectIds = [1], TicketIds = [10] });
        _service.Tickets[1] = [Ticket(10, New)];
        _service.Single[10] = Ticket(10, New);

        await Board.LoadAsync();

        Assert.Contains("Neu: 10", Shown());
    }

    [Fact]
    public async Task Another_connection_empties_the_board()
    {
        Remember(new() { ProjectIds = [1], TicketIds = [500], FilterField = "public", FilterValue = "true" });
        _service.Tickets[1] = [Ticket(10, New)];
        await Board.LoadAsync();
        var requests = _service.ProjectCalls;

        _settings.Value = new AppSettings { BaseUrl = "https://b.example", ApiKey = "b" };

        Assert.Empty(Board.Projects);
        Assert.Empty(Board.ExtraTickets);
        Assert.Empty(Board.Columns);
        Assert.Empty(Board.FilterFields);
        Assert.Equal(string.Empty, Board.StatusMessage);
        Assert.Equal(new TeamBoardSelection().FilterField, _settings.Value.TeamBoard.FilterField);
        Assert.Equal(requests, _service.ProjectCalls);
    }

    [Fact]
    public async Task A_late_answer_of_the_old_connection_is_ignored()
    {
        Remember(new() { ProjectIds = [1] });
        _service.Tickets[1] = [Ticket(10, New)];
        _service.PendingTickets = new();
        var load = Board.LoadAsync();

        _settings.Value = new AppSettings { BaseUrl = "https://b.example", ApiKey = "b" };
        _service.PendingTickets.SetResult();
        await load;

        Assert.Empty(Board.Columns);
        Assert.False(Board.IsBusy);
    }

    [Fact]
    public async Task Everything_follows_the_language()
    {
        Remember(new() { ProjectIds = [1], FilterField = "status", FilterValue = "1" });
        _service.Tickets[1] = [Ticket(10, null) with { DueDate = "2026-12-31" }];
        await Board.LoadAsync();
        Assert.Equal("fällig 31.12.2026", Board.Columns[^1].Cards[0].Due);

        UiLanguages.Use("en");

        Assert.Equal("due 31 Dec 2026", Board.Columns[^1].Cards[0].Due);
        Assert.Equal(UiText.Instance[TextKeys.BoardUnknownStatus], Board.Columns[^1].Title);
        Assert.Equal("Active", Board.SelectedFilterValue!.Label);
        Assert.Equal(UiText.Instance.Get(TextKeys.BoardStatusLoaded, 1), Board.StatusMessage);
    }

    [Fact]
    public async Task Details_show_readable_values()
    {
        await Board.LoadAsync();
        var status = Board.StatusMessage;
        _service.Details = new IssueDetailsDto
        {
            Id = 10, Subject = "Banner", Description = "Text", Status = New, Author = new() { Name = "Kim" },
            StartDate = "2026-12-01", CreatedOn = new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.FromHours(2))
        };

        var details = await Board.LoadDetailsAsync(10);

        Assert.Equal(("#10", "Banner", "Text"), (details!.IdLabel, details.Subject, details.Description));
        Assert.Equal("Neu", Value(TextKeys.TicketDetailsStatus));
        Assert.Equal("Kim", Value(TextKeys.TicketDetailsAuthor));
        Assert.Equal("01.12.2026", Value(TextKeys.TicketDetailsStart));
        Assert.Equal("01.12.2026, 08:30", Value(TextKeys.TicketDetailsCreated));
        Assert.Equal("–", Value(TextKeys.TicketDetailsCategory));
        Assert.Equal(status, Board.StatusMessage);

        string Value(string key) => details.Fields.Single(field => field.Label == UiText.Instance[key]).Value;
    }

    [Fact]
    public async Task Details_that_cannot_be_loaded_are_explained()
    {
        await Board.LoadAsync();

        Assert.Null(await Board.LoadDetailsAsync(10));
        Assert.Equal(UiText.Instance[TextKeys.TicketsStatusNotFound], Board.StatusMessage);

        _service.Failure = new InvalidOperationException("Server weg");
        Assert.Null(await Board.LoadDetailsAsync(10));
        Assert.Equal(UiText.Instance.Get(TextKeys.TicketDetailsLoadFailed, 10, "Server weg"), Board.StatusMessage);
    }

    private sealed class BoardService : TicketServiceStub
    {
        public Dictionary<int, IReadOnlyList<IssueDto>> Tickets { get; } = new() { [1] = [], [2] = [] };
        public Dictionary<int, IssueDto> Single { get; } = [];
        public List<IReadOnlyList<int>> TicketCalls { get; } = [];
        public int ProjectCalls { get; private set; }
        public TaskCompletionSource? PendingTickets { get; set; }
        public Exception? Failure { get; set; }
        public IssueDetailsDto? Details { get; set; }

        public override Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(RedmineConnection connection, CancellationToken cancellationToken = default)
        {
            ProjectCalls++;
            return Failure is not null ? Task.FromException<IReadOnlyList<ProjectDto>>(Failure) : Task.FromResult<IReadOnlyList<ProjectDto>>(
            [
                new() { Id = 1, Name = "Website", Identifier = "web", Status = 1, IsPublic = true, Parent = new() { Name = "Marketing" }, CustomFields = [Customer("ACME")] },
                new() { Id = 2, Name = "App", Identifier = "app", Status = 5, IsPublic = true, CustomFields = [Customer("Beta", "ACME")] },
                new() { Id = 3, Name = "Intern", Status = 1, IsPublic = false, CustomFields = [Customer("Beta")] }
            ]);
        }

        private static ProjectCustomFieldDto Customer(params string[] values) => new() { Id = 4, Name = "Kunde", Values = values };

        public override Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StatusDto>>([Done, New, Active]);

        public override async Task<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>> GetTicketsByProjectAsync(
            RedmineConnection connection, IReadOnlyList<int> projectIds, CancellationToken cancellationToken = default)
        {
            TicketCalls.Add(projectIds);
            if (PendingTickets is { } pending) await pending.Task;
            return projectIds.Where(Tickets.ContainsKey).ToDictionary(id => id, id => Tickets[id]);
        }

        public override Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
            RedmineConnection connection, IReadOnlyList<int> issueIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IssueDto>>([.. issueIds.Where(Single.ContainsKey).Select(id => Single[id])]);

        public override Task<IssueDto?> GetIssueByIdAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Single.GetValueOrDefault(issueId));

        public override Task<IssueDetailsDto?> GetIssueDetailsAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default) =>
            Failure is not null ? Task.FromException<IssueDetailsDto?>(Failure) : Task.FromResult(Details);
    }
}
