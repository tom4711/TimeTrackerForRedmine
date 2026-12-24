namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;

public class ConnectionSwitchTests
{
    private static readonly AppSettings Real = new()
    {
        BaseUrl = "https://a.example", ApiKey = "key", FavoriteTicketIds = [7], CachedTickets = [new() { Id = 7 }], WeeklyTargetHours = 30
    };

    [Fact]
    public void Another_spelling_of_the_same_address_keeps_the_data()
    {
        var updated = Real with { BaseUrl = "https://A.example/" };

        Assert.Same(updated, ConnectionSwitch.Apply(Real, updated));
    }

    [Fact]
    public void Another_server_starts_without_the_data_of_the_old_one()
    {
        var switched = ConnectionSwitch.Apply(Real, Real with { BaseUrl = "https://b.example" });

        Assert.Empty(switched.FavoriteTicketIds);
        Assert.Empty(switched.CachedTickets);
        Assert.Null(switched.ParkedConnection);
        Assert.Equal(30, switched.WeeklyTargetHours);
    }

    [Fact]
    public void The_demo_parks_the_real_connection_and_gives_it_back()
    {
        var demo = ConnectionSwitch.Apply(Real, Real with { BaseUrl = DemoMode.BaseUrl, ApiKey = DemoMode.ApiKey });
        Assert.Empty(demo.FavoriteTicketIds);
        Assert.Same(Real.Connection, demo.ParkedConnection);

        // Typing the short form of the demo address must not lose the parked connection.
        var sameDemo = ConnectionSwitch.Apply(demo, demo with { BaseUrl = "demo" });
        Assert.Same(Real.Connection, sameDemo.ParkedConnection);

        var back = ConnectionSwitch.Apply(sameDemo, sameDemo with { BaseUrl = Real.BaseUrl, ApiKey = Real.ApiKey });
        Assert.Equal([7], back.FavoriteTicketIds);
        Assert.Null(back.ParkedConnection);
    }

    [Fact]
    public void Leaving_the_demo_for_another_server_drops_the_parked_connection()
    {
        var demo = ConnectionSwitch.Apply(Real, Real with { BaseUrl = DemoMode.BaseUrl, ApiKey = DemoMode.ApiKey });

        Assert.Null(ConnectionSwitch.Apply(demo, demo with { BaseUrl = "https://b.example", ApiKey = "other" }).ParkedConnection);
    }

    [Fact]
    public void Starting_with_the_demo_parks_nothing() =>
        Assert.Null(ConnectionSwitch.Apply(new(), new() { BaseUrl = DemoMode.BaseUrl, ApiKey = DemoMode.ApiKey }).ParkedConnection);
}
