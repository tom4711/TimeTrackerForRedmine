namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Testing;

using System.Net;

/// <summary>What the team board asks the server for and what the app remembers of it.</summary>
public sealed class TeamBoardDataTests
{
    private readonly List<string> _requests = [];

    private EasyRedmineApiClient Client(Func<string, string> answer, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new Handler(request =>
        {
            _requests.Add(Uri.UnescapeDataString(request.RequestUri!.PathAndQuery));
            return new HttpResponseMessage(status) { Content = new StringContent(answer(_requests[^1])) };
        })));

    [Fact]
    public async Task Projects_are_read_page_by_page_with_every_field_the_server_delivers()
    {
        var client = Client(request => request.Contains("offset=0", StringComparison.Ordinal)
            ? """
              {"projects":[{"id":1,"name":"Website","identifier":"web","status":5,"is_public":true,"parent":{"id":9,"name":"Marketing"},
                "custom_fields":[{"id":4,"name":"Kunde","value":"ACME "},{"id":5,"name":"Regionen","multiple":true,"value":["Nord","Süd",""]},
                  {"id":6,"name":"Budget","value":12.5},{"id":7,"name":"Leer","value":null},{"id":8,"name":"Aktiv","value":true}]}],
               "total_count":2,"offset":0,"limit":1}
              """
            : """{"projects":[{"id":2,"name":"App","custom_fields":null}],"total_count":2,"offset":1,"limit":1}""");

        var projects = await client.GetProjectsAsync(TestConnection.Redmine, TestContext.Current.CancellationToken);

        Assert.Equal(["/projects.json?set_filter=1&status=1|5&limit=100&offset=0", "/projects.json?set_filter=1&status=1|5&limit=100&offset=1"], _requests);
        Assert.Equal([1, 2], projects.Select(project => project.Id));
        Assert.Equal(("web", 5, true, "Marketing"), (projects[0].Identifier, projects[0].Status, projects[0].IsPublic, projects[0].Parent?.Name));
        Assert.Equal(["ACME", "Nord|Süd", "12.5", "", "true"], projects[0].CustomFields.Select(field => string.Join('|', field.Values)));
        Assert.Empty(projects[1].CustomFields);
    }

    [Fact]
    public async Task Tickets_of_a_project_are_asked_for_in_every_status_and_without_subprojects()
    {
        var client = Client(_ => """{"issues":[{"id":7}],"total_count":1,"offset":0,"limit":100}""");

        var tickets = await client.GetProjectIssuesAsync(TestConnection.Redmine, 3, TestContext.Current.CancellationToken);

        Assert.Equal(7, Assert.Single(tickets).Id);
        Assert.Equal("/issues.json?limit=100&offset=0&status_id=*&project_id=3&subproject_id=!*", Assert.Single(_requests));
    }

    [Fact]
    public async Task Ticket_details_contain_what_the_list_leaves_out()
    {
        var client = Client(_ => """
            {"issue":{"id":7,"subject":"Banner","description":"Text","author":{"id":1,"name":"Kim"},"category":{"id":2,"name":"Design"},
              "fixed_version":{"id":3,"name":"1.0"},"start_date":"2026-12-01","due_date":"2026-12-31",
              "created_on":"2026-12-01T08:30:00Z","updated_on":"2026-12-02T09:45:00Z"}}
            """);

        var details = await client.GetIssueDetailsAsync(TestConnection.Redmine, 7, TestContext.Current.CancellationToken);

        Assert.Equal("/issues/7.json", Assert.Single(_requests));
        Assert.Equal(("Banner", "Text", "Kim", "Design", "1.0"),
            (details!.Subject, details.Description, details.Author?.Name, details.Category?.Name, details.FixedVersion?.Name));
        Assert.Equal(("2026-12-01", "2026-12-31"), (details.StartDate, details.DueDate));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 8, 30, 0, TimeSpan.Zero), details.CreatedOn);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 9, 45, 0, TimeSpan.Zero), details.UpdatedOn);
    }

    [Fact]
    public async Task Details_of_an_unknown_ticket_are_null() =>
        Assert.Null(await Client(_ => string.Empty, HttpStatusCode.NotFound)
            .GetIssueDetailsAsync(TestConnection.Redmine, 7, TestContext.Current.CancellationToken));

    [Fact]
    public async Task A_project_whose_tickets_are_not_readable_does_not_hide_the_others()
    {
        var service = new TicketService(new ProjectApi());

        var tickets = await service.GetTicketsByProjectAsync(TestConnection.Redmine, [1, 2, 3], TestContext.Current.CancellationToken);

        Assert.Equal([1, 3], tickets.Keys.Order());
        Assert.Equal([10], tickets[1].Select(ticket => ticket.Id));
    }

    [Fact]
    public async Task A_server_in_trouble_is_reported() =>
        await Assert.ThrowsAsync<RedmineApiException>(() => new TicketService(new ProjectApi())
            .GetTicketsByProjectAsync(TestConnection.Redmine, [1, 500], TestContext.Current.CancellationToken));

    [Fact]
    public async Task The_demo_has_projects_tickets_and_details()
    {
        var client = new DemoAwareRedmineApiClient(new ApiClientStub(), new DemoRedmineApiClient(new DateTime(2026, 12, 24)));
        var demo = new RedmineConnection(DemoMode.BaseUrl, DemoMode.ApiKey);
        var token = TestContext.Current.CancellationToken;

        var projects = await client.GetProjectsAsync(demo, token);
        var tickets = await client.GetProjectIssuesAsync(demo, projects[0].Id, token);

        Assert.Equal(3, projects.Count);
        Assert.Contains(tickets, ticket => ticket.Status!.IsClosed);
        Assert.All(tickets, ticket => Assert.Equal(projects[0].Name, ticket.Project!.Name));
        var details = await client.GetIssueDetailsAsync(demo, tickets[0].Id, token);
        Assert.Equal(tickets[0].Subject, details!.Subject);
        Assert.NotEmpty(details.Description);
        Assert.Null(await client.GetIssueDetailsAsync(demo, 1, token));
    }

    [Fact]
    public void The_board_belongs_to_the_connection_and_returns_after_the_demo()
    {
        var own = new AppSettings
        {
            BaseUrl = "https://a.example", ApiKey = "a",
            TeamBoard = new() { ProjectIds = [1], TicketIds = [7], FilterField = "status", FilterValue = "5" }
        };

        var demo = ConnectionSwitch.Apply(own, own with { BaseUrl = DemoMode.BaseUrl, ApiKey = DemoMode.ApiKey });
        var back = ConnectionSwitch.Apply(demo, demo with { BaseUrl = "https://a.example", ApiKey = "a" });

        Assert.Empty(demo.TeamBoard.ProjectIds);
        Assert.Null(demo.TeamBoard.FilterField);
        Assert.Equal(own.TeamBoard, back.TeamBoard);
    }

    private sealed class ProjectApi : ApiClientStub
    {
        public override Task<IReadOnlyList<IssueDto>> GetProjectIssuesAsync(
            RedmineConnection connection, int projectId, CancellationToken cancellationToken = default) => projectId switch
        {
            2 => Task.FromException<IReadOnlyList<IssueDto>>(new RedmineApiException("issues.json") { StatusCode = 403 }),
            500 => Task.FromException<IReadOnlyList<IssueDto>>(new RedmineApiException("issues.json") { StatusCode = 500 }),
            // A server that ignores the subproject filter also answers with tickets of other projects.
            _ => Task.FromResult<IReadOnlyList<IssueDto>>(
            [
                new() { Id = projectId * 10, Project = new NamedEntityDto { Id = projectId } },
                new() { Id = projectId * 10 + 1, Project = new NamedEntityDto { Id = 99 } }
            ])
        };
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
