namespace EasyRedmineTool.Core.Services;

/// <summary>
/// Lets only the newest of several operations count: starting one cancels the one before. With a connection,
/// a change of it cancels the operation as well. Meant for one thread, like the view models that use it.
/// </summary>
/// <remarks>
/// The rule for callers: a cancelled operation ends silently
/// (<c>catch (OperationCanceledException) when (!operation.IsCurrent)</c>); a timeout is an error to show.
/// </remarks>
public sealed class LatestOperation(ConnectionContext? connection = null, Action<bool>? busyChanged = null) : IDisposable
{
    private Operation? _current;

    public bool IsRunning => _current is not null;

    /// <summary>Dispose the result when the work is done; this ends the busy state unless a newer one runs.</summary>
    public Operation Start(CancellationToken cancellationToken = default)
    {
        var previous = _current;
        var operation = new Operation(this, CancellationTokenSource.CreateLinkedTokenSource(
            connection?.Token ?? CancellationToken.None, cancellationToken));
        _current = operation;
        previous?.Cancel();
        busyChanged?.Invoke(true);
        return operation;
    }

    public void Cancel()
    {
        if (_current is not { } operation) return;
        _current = null;
        busyChanged?.Invoke(false);
        operation.Cancel();
    }

    public void Dispose() => Cancel();

    private void Complete(Operation operation)
    {
        if (_current != operation) return;
        _current = null;
        busyChanged?.Invoke(false);
    }

    public sealed class Operation : IDisposable
    {
        private readonly LatestOperation _owner;
        private readonly CancellationTokenSource _cancellation;

        internal Operation(LatestOperation owner, CancellationTokenSource cancellation)
        {
            _owner = owner;
            _cancellation = cancellation;
            Token = cancellation.Token;
        }

        public CancellationToken Token { get; }

        /// <summary>False once a newer operation, a cancel or another connection made the result useless.</summary>
        public bool IsCurrent => !Token.IsCancellationRequested;

        internal void Cancel() => _cancellation.Cancel();

        public void Dispose()
        {
            _owner.Complete(this);
            _cancellation.Dispose();
        }
    }
}
