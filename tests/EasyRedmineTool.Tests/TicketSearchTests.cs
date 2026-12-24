namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.ViewModels;

public class TicketSearchTests
{
    private static readonly IssueDto Ticket = new()
    {
        Id = 4711,
        Subject = "Login über SSO",
        Project = new() { Id = 1, Name = "Kundenportal" }
    };

    [Theory]
    [InlineData(null, true)]
    [InlineData("  ", true)]
    [InlineData("471", true)]
    [InlineData(" login ", true)]
    [InlineData("PORTAL", true)]
    [InlineData("Rechnung", false)]
    public void Finds_tickets_by_number_subject_and_project(string? text, bool expected) =>
        Assert.Equal(expected, TicketSearch.Matches(Ticket, text));

    [Theory]
    [InlineData(0, 0, false, false, TextKeys.TicketsScopeNone)]
    [InlineData(0, 0, false, true, TextKeys.BookingScopeNoFavorites)]
    [InlineData(1, 1, false, false, TextKeys.TicketsScopeOne)]
    [InlineData(1, 0, true, false, TextKeys.TicketsScopeFiltered)]
    [InlineData(5, 5, true, false, TextKeys.TicketsScopeMany)]
    [InlineData(5, 2, true, true, TextKeys.BookingScopeFavoritesFiltered)]
    [InlineData(5, 2, false, true, TextKeys.BookingScopeFavoritesMany)]
    public void Describes_how_much_of_the_list_is_shown(int total, int shown, bool narrowed, bool favorites, string key) =>
        Assert.True(TicketListScope.Describe(total, shown, narrowed, favorites).IsKey(key));
}
