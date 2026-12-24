namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services;

public class LatestOperationTests
{
    [Fact]
    public void A_newer_operation_replaces_the_running_one()
    {
        using var latest = new LatestOperation();
        using var older = latest.Start();
        using var newer = latest.Start();

        Assert.True(older.Token.IsCancellationRequested);
        Assert.False(older.IsCurrent);
        Assert.True(newer.IsCurrent);
    }

    [Fact]
    public void Busy_ends_with_the_newest_operation_and_not_with_a_replaced_one()
    {
        var busy = false;
        using var latest = new LatestOperation(busyChanged: value => busy = value);
        var older = latest.Start();
        var newer = latest.Start();

        older.Dispose();
        Assert.True(busy);

        newer.Dispose();
        Assert.False(busy);
    }

    [Fact]
    public void Cancel_ends_busy_at_once_and_leaves_no_current_operation()
    {
        var busy = false;
        using var latest = new LatestOperation(busyChanged: value => busy = value);
        using var operation = latest.Start();

        latest.Cancel();

        Assert.False(busy);
        Assert.False(operation.IsCurrent);
    }

    [Fact]
    public void Another_connection_cancels_the_running_operation()
    {
        var connection = new ConnectionContext(new RedmineConnection("https://first.example", "key"));
        using var latest = new LatestOperation(connection);
        using var operation = latest.Start();

        connection.Set(new RedmineConnection("https://second.example", "key"));

        Assert.True(operation.Token.IsCancellationRequested);
        Assert.False(operation.IsCurrent);
        using var next = latest.Start();
        Assert.True(next.IsCurrent);
    }

    [Fact]
    public void The_callers_own_token_cancels_the_operation_too()
    {
        using var caller = new CancellationTokenSource();
        using var latest = new LatestOperation();
        using var operation = latest.Start(caller.Token);

        caller.Cancel();

        Assert.False(operation.IsCurrent);
    }

    [Fact]
    public void Disposing_cancels_the_running_operation()
    {
        var latest = new LatestOperation();
        using var operation = latest.Start();

        latest.Dispose();

        Assert.False(operation.IsCurrent);
    }
}
