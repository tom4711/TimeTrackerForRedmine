namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;

/// <summary>
/// Tickets of chosen projects, and single ones, side by side by status. Reads only; nothing is changed in Redmine.
/// </summary>
public sealed partial class TeamBoardViewModel : ViewModelBase, IDisposable
{
    private readonly ITicketService _ticketService;
    private readonly IAppSettingsService _settings;
    private readonly TimeProvider _clock;
    private readonly LatestOperation _load;
    private readonly LatestOperation _add;
    private readonly LatestOperation _details;

    private List<TeamBoardProjectViewModel> _projects = [];
    private IReadOnlyList<StatusDto> _statuses = [];
    private Dictionary<int, IReadOnlyList<IssueDto>> _ticketsByProject = [];
    private bool _isIncomplete = true;
    private bool _isRestoringFilter;
    private Func<string> _statusBuilder = static () => string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool isBusy;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private string ticketIdToAdd = string.Empty;

    [ObservableProperty]
    private bool isConfigurationOpen;

    [ObservableProperty]
    private TicketFilterOption<string>? selectedFilterField;

    [ObservableProperty]
    private TicketFilterOption<string>? selectedFilterValue;

    public TeamBoardViewModel(ITicketService ticketService, IAppSettingsService settings, TimeProvider? clock = null)
    {
        _ticketService = ticketService;
        _settings = settings;
        _clock = clock ?? TimeProvider.System;
        _load = new(settings.Connection, _ => UpdateBusy());
        _add = new(settings.Connection, _ => UpdateBusy());
        _details = new(settings.Connection);
        settings.Connection.Changed += OnConnectionChanged;
    }

    /// <summary>The projects that pass the filter. Hidden ones keep their choice.</summary>
    public ObservableCollection<TeamBoardProjectViewModel> Projects { get; } = [];

    public ObservableCollection<TicketFilterOption<string>> FilterFields { get; } = [];

    public ObservableCollection<TicketFilterOption<string>> FilterValues { get; } = [];

    /// <summary>Single tickets in addition to those of the projects.</summary>
    public ObservableCollection<TeamBoardTicketViewModel> ExtraTickets { get; } = [];

    public ObservableCollection<TeamBoardColumn> Columns { get; } = [];

    /// <summary>True when there is nothing to show and nothing on its way.</summary>
    public bool IsEmpty => Columns.Count == 0 && !IsBusy;

    public string ProjectCountText => UiText.Instance.Get(TextKeys.BoardProjectCount, Projects.Count, _projects.Count);

    public override void RefreshLocalized()
    {
        base.RefreshLocalized();
        foreach (var option in FilterFields.Concat(FilterValues)) option.RefreshLabel();
        foreach (var ticket in ExtraTickets) ticket.RefreshLabel();
        RebuildColumns();
        StatusMessage = _statusBuilder();
    }

    // The status line holds a rendered sentence, so keep how to build it and rebuild it on a language change.
    private void SetStatus(Func<string> builder)
    {
        _statusBuilder = builder;
        StatusMessage = builder();
    }

    private void UpdateBusy() => IsBusy = _load.IsRunning || _add.IsRunning;

    /// <summary>Asks the server for everything on the board. What is shown stays until the answer arrives.</summary>
    public async Task LoadAsync()
    {
        var connection = _settings.Connection.Current;
        if (string.IsNullOrWhiteSpace(connection.BaseUrl) || string.IsNullOrWhiteSpace(connection.ApiKey))
        {
            SetStatus(static () => UiText.Instance[TextKeys.BoardStatusNotConfigured]);
            return;
        }

        _isIncomplete = true;
        using var operation = _load.Start();
        SetStatus(static () => UiText.Instance[TextKeys.BoardStatusLoading]);
        try
        {
            var projectsTask = _ticketService.GetProjectsAsync(connection, operation.Token);
            var statusesTask = _ticketService.GetIssueStatusesAsync(connection, operation.Token);
            await Task.WhenAll(projectsTask, statusesTask);
            if (!operation.IsCurrent) return;

            // The list comes first: a project whose tickets take too long or fail can be left out at once.
            var chosen = _settings.Load().TeamBoard;
            _statuses = await statusesTask;
            ShowProjects((await projectsTask)
                .OrderBy(project => project.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(project => new TeamBoardProjectViewModel(project, chosen.ProjectIds.Contains(project.Id))));

            var projectIds = SelectedProjectIds();
            var ticketsTask = LoadTicketsAsync(connection, projectIds, operation.Token);
            var extrasTask = chosen.TicketIds.Count == 0
                ? Task.FromResult<IReadOnlyList<IssueDto>>([])
                : _ticketService.GetIssuesByIdsAsync(connection, chosen.TicketIds, operation.Token);
            await Task.WhenAll(ticketsTask, extrasTask);
            if (!operation.IsCurrent) return;

            _ticketsByProject = new(await ticketsTask);
            ShowExtraTickets(await extrasTask);
            _isIncomplete = false;
            RebuildColumns();
            IsConfigurationOpen |= !HasSelection;
            SetLoadedStatus();
        }
        catch (Exception) when (!operation.IsCurrent)
        {
            // A newer load or another connection replaced this one.
        }
        catch (Exception ex)
        {
            SetStatus(() => UiText.Instance.Get(TextKeys.BoardStatusLoadFailed, ex.Message));
        }
    }

    [RelayCommand]
    private Task Reload() => LoadAsync();

    /// <summary>After a change of the choice only the tickets that are not there yet are requested.</summary>
    private async Task LoadMissingTicketsAsync()
    {
        var missing = SelectedProjectIds().Where(id => !_ticketsByProject.ContainsKey(id)).ToList();
        if (missing.Count == 0)
        {
            _load.Cancel();
            RebuildColumns();
            SetLoadedStatus();
            return;
        }

        using var operation = _load.Start();
        SetStatus(static () => UiText.Instance[TextKeys.BoardStatusLoading]);
        RebuildColumns();
        try
        {
            var tickets = await LoadTicketsAsync(_settings.Connection.Current, missing, operation.Token);
            if (!operation.IsCurrent) return;

            foreach (var (projectId, projectTickets) in tickets) _ticketsByProject[projectId] = projectTickets;
            RebuildColumns();
            SetLoadedStatus();
        }
        catch (Exception) when (!operation.IsCurrent)
        {
            // A newer load or another connection replaced this one.
        }
        catch (Exception ex)
        {
            SetStatus(() => UiText.Instance.Get(TextKeys.BoardStatusLoadFailed, ex.Message));
        }
    }

    private async Task<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>> LoadTicketsAsync(
        RedmineConnection connection,
        List<int> projectIds,
        CancellationToken cancellationToken) =>
        projectIds.Count == 0
            ? new Dictionary<int, IReadOnlyList<IssueDto>>()
            : await _ticketService.GetTicketsByProjectAsync(connection, projectIds, cancellationToken);

    [RelayCommand]
    private async Task AddTicketAsync()
    {
        if (IsBusy) return;

        if (!int.TryParse(TicketIdToAdd.Trim().TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var ticketId)
            || ticketId <= 0)
        {
            SetStatus(static () => UiText.Instance[TextKeys.TicketsStatusInvalidId]);
            return;
        }

        using var operation = _add.Start();
        try
        {
            var ticket = await _ticketService.GetIssueByIdAsync(_settings.Connection.Current, ticketId, operation.Token);
            if (!operation.IsCurrent) return;

            if (ticket is null)
            {
                SetStatus(static () => UiText.Instance[TextKeys.TicketsStatusNotFound]);
                return;
            }

            foreach (var known in ExtraTickets.Where(item => item.Id == ticketId).ToList()) RemoveExtraTicket(known);
            Remember(board => board with { TicketIds = Changed(board.TicketIds, ticketId, isSelected: true) });
            AddExtraTicket(ticketId, ticket);
            TicketIdToAdd = string.Empty;
            RebuildColumns();
            SetStatus(() => UiText.Instance.Get(TextKeys.BoardTicketAdded, ticketId));
        }
        catch (Exception) when (!operation.IsCurrent)
        {
            // Another connection replaced this request.
        }
        catch (Exception ex)
        {
            SetStatus(() => UiText.Instance.Get(TextKeys.TicketsStatusAddFailed, ex.Message));
        }
    }

    /// <summary>Null when the ticket could not be loaded; the status line says why.</summary>
    public async Task<TicketDetailsViewModel?> LoadDetailsAsync(int ticketId)
    {
        using var operation = _details.Start();
        try
        {
            var ticket = await _ticketService.GetIssueDetailsAsync(_settings.Connection.Current, ticketId, operation.Token);
            if (!operation.IsCurrent) return null;
            if (ticket is not null) return new TicketDetailsViewModel(ticket, _clock.LocalTimeZone);

            SetStatus(static () => UiText.Instance[TextKeys.TicketsStatusNotFound]);
        }
        catch (Exception) when (!operation.IsCurrent)
        {
            // Another ticket or another connection replaced this request.
        }
        catch (Exception ex)
        {
            SetStatus(() => UiText.Instance.Get(TextKeys.TicketDetailsLoadFailed, ticketId, ex.Message));
        }

        return null;
    }

    private bool HasSelection => _projects.Any(project => project.IsSelected) || ExtraTickets.Any(ticket => ticket.IsSelected);

    private List<int> SelectedProjectIds() => [.. _projects.Where(project => project.IsSelected).Select(project => project.Id)];

    private void SetLoadedStatus() => SetStatus(() =>
    {
        var loaded = UiText.Instance.Get(TextKeys.BoardStatusLoaded, Columns.Sum(column => column.Count));
        var unreadable = _projects.Where(project => project.IsSelected && !_ticketsByProject.ContainsKey(project.Id)).ToList();
        return unreadable.Count == 0
            ? loaded
            : $"{loaded} {UiText.Instance.Get(TextKeys.BoardStatusUnreadable, string.Join(", ", unreadable.Select(project => project.Name)))}";
    });

    private void ShowProjects(IEnumerable<TeamBoardProjectViewModel> projects)
    {
        foreach (var project in _projects) project.PropertyChanged -= OnProjectChanged;
        _projects = [.. projects];
        foreach (var project in _projects) project.PropertyChanged += OnProjectChanged;

        var board = _settings.Load().TeamBoard;
        RestoreFilter(board.FilterField, board.FilterValue);
        ApplyFilter();
    }

    private void ShowExtraTickets(IReadOnlyList<IssueDto> tickets)
    {
        foreach (var known in ExtraTickets.ToList()) RemoveExtraTicket(known);
        foreach (var id in _settings.Load().TeamBoard.TicketIds)
        {
            AddExtraTicket(id, tickets.FirstOrDefault(ticket => ticket.Id == id));
        }
    }

    private void AddExtraTicket(int id, IssueDto? ticket)
    {
        var item = new TeamBoardTicketViewModel(id, ticket);
        item.PropertyChanged += OnExtraTicketChanged;
        ExtraTickets.Add(item);
    }

    private void RemoveExtraTicket(TeamBoardTicketViewModel item)
    {
        item.PropertyChanged -= OnExtraTicketChanged;
        ExtraTickets.Remove(item);
    }

    private void OnProjectChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TeamBoardProjectViewModel.IsSelected) || sender is not TeamBoardProjectViewModel project) return;

        Remember(board => board with { ProjectIds = Changed(board.ProjectIds, project.Id, project.IsSelected) });
        (_isIncomplete ? LoadAsync() : LoadMissingTicketsAsync()).Forget();
    }

    private void OnExtraTicketChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TeamBoardTicketViewModel.IsSelected) || sender is not TeamBoardTicketViewModel ticket) return;

        Remember(board => board with { TicketIds = Changed(board.TicketIds, ticket.Id, ticket.IsSelected) });
        RebuildColumns();
    }

    private void Remember(Func<TeamBoardSelection, TeamBoardSelection> change) =>
        _settings.Update(settings => settings with { TeamBoard = change(settings.TeamBoard) });

    private static IReadOnlyList<int> Changed(IReadOnlyList<int> ids, int id, bool isSelected) =>
        isSelected ? [.. ids.Where(known => known != id), id] : [.. ids.Where(known => known != id)];

    private void RebuildColumns()
    {
        Columns.Clear();
        if (HasSelection)
        {
            var tickets = _projects.Where(project => project.IsSelected)
                .SelectMany(project => _ticketsByProject.GetValueOrDefault(project.Id) ?? [])
                .Concat(ExtraTickets.Where(item => item.IsSelected).Select(item => item.Ticket).OfType<IssueDto>())
                .DistinctBy(ticket => ticket.Id)
                .OrderBy(ticket => ticket.Project?.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(ticket => ticket.Id)
                .ToLookup(ticket => ticket.Status?.Id ?? 0);

            var known = _statuses.OrderBy(status => status.IsClosed).ThenBy(status => status.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (var status in known) AddColumn(status.Name, tickets[status.Id]);

            var knownIds = known.Select(status => status.Id).ToHashSet();
            foreach (var group in tickets.Where(group => !knownIds.Contains(group.Key)))
            {
                var name = group.First().Status?.Name;
                AddColumn(string.IsNullOrWhiteSpace(name) ? UiText.Instance[TextKeys.BoardUnknownStatus] : name, group);
            }
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void AddColumn(string title, IEnumerable<IssueDto> tickets) =>
        Columns.Add(new(title, [.. tickets.Select(ticket => new TeamBoardCard(ticket))]));

    partial void OnSelectedFilterFieldChanged(TicketFilterOption<string>? value) => ChangeFilter(value?.Value, filterValue: null);

    partial void OnSelectedFilterValueChanged(TicketFilterOption<string>? value) => ChangeFilter(SelectedFilterField?.Value, value?.Value);

    [RelayCommand]
    private void ClearFilter() => ChangeFilter(field: null, filterValue: null);

    private void ChangeFilter(string? field, string? filterValue)
    {
        if (_isRestoringFilter) return;

        RestoreFilter(field, filterValue);
        Remember(board => board with { FilterField = SelectedFilterField?.Value, FilterValue = SelectedFilterValue?.Value });
        ApplyFilter();
    }

    /// <summary>Offers what the projects have to filter by and selects the given filter where it still exists.</summary>
    private void RestoreFilter(string? field, string? filterValue)
    {
        // Refilling a list makes the view reset its selection; that is no choice of the user.
        _isRestoringFilter = true;
        try
        {
            var attributes = _projects.SelectMany(project => project.Attributes).ToList();
            var fields = attributes.DistinctBy(attribute => attribute.Key)
                .OrderBy(attribute => attribute.Position)
                .ThenBy(attribute => attribute.Label(), StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            if (!fields.Select(attribute => attribute.Key).SequenceEqual(FilterFields.Select(option => option.Value)))
            {
                FilterFields.Clear();
                foreach (var attribute in fields) FilterFields.Add(new(attribute.Label, attribute.Key));
            }

            SelectedFilterField = FilterFields.FirstOrDefault(option => option.Value == field);

            FilterValues.Clear();
            foreach (var attribute in attributes.Where(attribute => attribute.Key == SelectedFilterField?.Value)
                         .DistinctBy(attribute => attribute.Value, StringComparer.OrdinalIgnoreCase)
                         .OrderBy(attribute => attribute.ValueLabel(), StringComparer.CurrentCultureIgnoreCase))
            {
                FilterValues.Add(new(attribute.ValueLabel, attribute.Value));
            }

            SelectedFilterValue = FilterValues.FirstOrDefault(option => string.Equals(option.Value, filterValue, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _isRestoringFilter = false;
        }
    }

    private void ApplyFilter()
    {
        var field = SelectedFilterField?.Value;
        var filterValue = SelectedFilterValue?.Value;
        Projects.Clear();
        foreach (var project in _projects.Where(project => filterValue is null || project.Attributes.Any(attribute =>
                     attribute.Key == field && string.Equals(attribute.Value, filterValue, StringComparison.OrdinalIgnoreCase))))
        {
            Projects.Add(project);
        }

        OnPropertyChanged(nameof(ProjectCountText));
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        _load.Cancel();
        _add.Cancel();
        _details.Cancel();
        _isIncomplete = true;
        _statuses = [];
        _ticketsByProject = [];
        TicketIdToAdd = string.Empty;
        IsConfigurationOpen = false;
        ShowProjects([]);
        ShowExtraTickets([]);
        RebuildColumns();
        SetStatus(static () => string.Empty);
    }

    public void Dispose()
    {
        _settings.Connection.Changed -= OnConnectionChanged;
        _load.Dispose();
        _add.Dispose();
        _details.Dispose();
    }
}
