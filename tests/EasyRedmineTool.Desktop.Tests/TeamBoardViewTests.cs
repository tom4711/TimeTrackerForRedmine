namespace EasyRedmineTool.Desktop.Tests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Desktop.Views;
using EasyRedmineTool.Testing;

public sealed class TeamBoardViewTests
{
    private readonly MemorySettings _settings = new(new AppSettings { BaseUrl = DemoMode.BaseUrl, ApiKey = DemoMode.ApiKey });

    private async Task<(TeamBoardViewModel Board, Window Window)> OpenAsync(TeamBoardSelection selection, TicketServiceStub? service = null)
    {
        _settings.Update(settings => settings with { TeamBoard = selection });
        var board = new TeamBoardViewModel(
            service ?? (Core.Services.Interfaces.ITicketService)new TicketService(new DemoRedmineApiClient(new DateTime(2026, 12, 24))), _settings, new ManualClock());
        var window = new Window { Width = 1200, Height = 800, Content = new TeamBoardView { DataContext = board } };
        window.Show();
        await board.LoadAsync();
        await SettleAsync(window);
        return (board, window);
    }

    [AvaloniaFact]
    public async Task The_remembered_filter_survives_being_shown_and_the_user_can_change_it()
    {
        var (board, window) = await OpenAsync(new() { FilterField = "cf_1", FilterValue = "Produkt" });
        using var _ = board;
        board.IsConfigurationOpen = true;
        await SettleAsync(window);

        Assert.Equal(("cf_1", "Produkt"), (_settings.Value.TeamBoard.FilterField, _settings.Value.TeamBoard.FilterValue));
        Assert.Equal(2, board.Projects.Count);
        var boxes = window.GetVisualDescendants().OfType<ComboBox>().ToList();
        Assert.Equal(["cf_1", "Produkt"], boxes.Select(box => (box.SelectedItem as TicketFilterOption<string>)?.Value));

        boxes[0].SelectedItem = board.FilterFields.Single(field => field.Value == "public");
        await SettleAsync(window);
        Assert.Null(boxes[1].SelectedItem);
        Assert.Equal(3, board.Projects.Count);

        boxes[1].SelectedItem = board.FilterValues[0];
        await SettleAsync(window);
        Assert.Equal("public", _settings.Value.TeamBoard.FilterField);
        Assert.NotNull(_settings.Value.TeamBoard.FilterValue);
        await board.LoadAsync();
        await SettleAsync(window);
        Assert.NotNull(boxes[1].SelectedItem);
        window.Close();
    }

    [AvaloniaFact]
    public async Task A_long_column_scrolls_by_itself_and_builds_only_visible_cards()
    {
        var (board, window) = await OpenAsync(new() { ProjectIds = [1] }, new ManyTickets());
        using var _ = board;

        var column = window.GetVisualDescendants().OfType<ListBox>().Single();
        Assert.Equal(2000, column.ItemCount);
        Assert.InRange(column.GetRealizedContainers().Count(), 1, 40);
        Assert.InRange(column.Bounds.Height, 200, window.Height);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Details_open_with_a_double_click_or_enter(bool withKeyboard)
    {
        var (board, window) = await OpenAsync(new() { ProjectIds = [1] });
        using var _ = board;
        var card = window.GetVisualDescendants().OfType<ListBoxItem>().First();
        if (withKeyboard)
        {
            card.Focus(NavigationMethod.Tab);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        }
        else
        {
            var point = card.TranslatePoint(new(20, 10), window)!.Value;
            for (var click = 0; click < 2; click++)
            {
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
            }
        }

        await SettleAsync(window);

        var details = Assert.IsType<TicketDetailsWindow>(Assert.Single(window.OwnedWindows));
        var ticket = Assert.IsType<TicketDetailsViewModel>(details.DataContext);
        Assert.Equal(((TeamBoardCard)card.DataContext!).IdLabel, ticket.IdLabel);

        details.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        await SettleAsync(window);
        Assert.Empty(window.OwnedWindows);
        window.Close();
    }

    private static async Task SettleAsync(Window window)
    {
        for (var pass = 0; pass < 8; pass++)
        {
            window.UpdateLayout();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }

    private sealed class ManyTickets : TicketServiceStub
    {
        private static readonly StatusDto New = new() { Id = 1, Name = "Neu" };

        public override Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProjectDto>>([new() { Id = 1, Name = "Website" }]);

        public override Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StatusDto>>([New]);

        public override Task<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>> GetTicketsByProjectAsync(
            RedmineConnection connection, IReadOnlyList<int> projectIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>>(new Dictionary<int, IReadOnlyList<IssueDto>>
            {
                [1] = [.. Enumerable.Range(1, 2000).Select(id => new IssueDto { Id = id, Subject = $"Ticket {id}", Status = New })]
            });
    }
}
