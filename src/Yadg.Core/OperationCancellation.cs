namespace Yadg.Core;

/// <summary>Raised at a safe checkpoint after a cooperative cancellation request has been acknowledged.</summary>
public sealed class OperationCancelledException : Exception
{
    public OperationCancelledException(string boundary)
        : base($"Operation cancelled at safe boundary '{boundary}'.")
    {
        Boundary = boundary;
    }

    /// <summary>The named safe boundary at which the request was acknowledged.</summary>
    public string Boundary
    {
        get;
    }
}

/// <summary>
/// Minimal cooperative cancellation for one CLI invocation. A request (for example, Ctrl+C) is acknowledged only at
/// named safe checkpoints before a new document/deck/publication unit, before renderer fallback and before a normal
/// artifact or result-set commit. Synchronous renderer, COM/UNO and filesystem calls are not interrupted.
/// </summary>
public static class OperationCancellation
{
    private static int _requested;
    private static readonly AsyncLocal<Func<string, bool>?> ProbeValue = new();

    /// <summary>True after a cancellation request has been made in this process.</summary>
    public static bool IsRequested => Volatile.Read(ref _requested) != 0;

    /// <summary>Records a cancellation request. Only the CLI's interruption handler calls this.</summary>
    public static void Request() => Interlocked.Exchange(ref _requested, 1);

    /// <summary>
    /// Clears a production request at the start of each CLI invocation so that a request acknowledged in one in-process
    /// invocation does not cancel the next. The deterministic test probe is not affected.
    /// </summary>
    public static void Reset() => Interlocked.Exchange(ref _requested, 0);

    /// <summary>
    /// Deterministic test seam: when set on the current logical execution context, the probe is asked at each checkpoint
    /// and a <see langword="true"/> answer acknowledges cancellation at that boundary. Production code never sets it.
    /// </summary>
    public static Func<string, bool>? TestProbe
    {
        get => ProbeValue.Value;
        set => ProbeValue.Value = value;
    }

    /// <summary>Throws <see cref="OperationCancelledException"/> if cancellation is requested at this named safe boundary.</summary>
    public static void Checkpoint(string boundary)
    {
        if (boundary.Length == 0)
        {
            throw new ArgumentException("Checkpoint boundary must be named.", nameof(boundary));
        }

        if (IsRequested || (ProbeValue.Value?.Invoke(boundary) ?? false))
        {
            throw new OperationCancelledException(boundary);
        }
    }
}
