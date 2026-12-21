namespace TabTabGo.WebStream.AMQP.Transport;

/// <summary>Exponential backoff for reconnecting: 1 second, then doubling, up to a ceiling; reset by a success.</summary>
internal sealed class ReconnectBackoff(TimeSpan maxDelay)
{
    private int _failures;

    /// <summary>The wait before the next attempt, and counts a failure.</summary>
    public TimeSpan NextDelay()
    {
        var delay = TimeSpan.FromSeconds(Math.Pow(2, Math.Min(_failures, 16)));
        _failures++;
        return delay > maxDelay ? maxDelay : delay;
    }

    /// <summary>A connection succeeded: the next failure starts again at one second.</summary>
    public void Reset() => _failures = 0;
}
