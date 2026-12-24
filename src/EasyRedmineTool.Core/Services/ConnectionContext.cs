namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Configuration;

/// <summary>
/// The connection in use. Whatever was started for a connection holds its <see cref="Token"/> and ends with it,
/// also when the user returns to the same connection later.
/// </summary>
public sealed class ConnectionContext(RedmineConnection initial)
{
    private volatile State _state = new(initial, new CancellationTokenSource());

    /// <summary>Raised on the thread that changed the settings, after the old token was cancelled.</summary>
    public event EventHandler? Changed;

    public RedmineConnection Current => _state.Connection;

    /// <summary>Cancelled as soon as another server or key is in use.</summary>
    public CancellationToken Token => _state.Lifetime.Token;

    /// <summary>For the owner of the settings only.</summary>
    public void Set(RedmineConnection connection)
    {
        var previous = _state;
        if (previous.Connection.Id == connection.Id)
        {
            _state = previous with { Connection = connection };
            return;
        }

        _state = new State(connection, new CancellationTokenSource());
        // Not disposed: rows and requests of the old connection still ask its token.
        previous.Lifetime.Cancel();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed record State(RedmineConnection Connection, CancellationTokenSource Lifetime);
}
