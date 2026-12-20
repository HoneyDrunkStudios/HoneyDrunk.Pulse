// Copyright (c) HoneyDrunk Studios. All rights reserved.

namespace HoneyDrunk.Pulse.Collector.Reporting;

/// <summary>
/// Running totals for one signal or one sink. Every member is read and written under the entry's own lock.
/// </summary>
internal sealed class ActivityEntry
{
    private readonly Lock _gate = new();
    private long _succeeded;
    private long _items;
    private long _failed;
    private DateTimeOffset? _lastSucceededAt;
    private DateTimeOffset? _lastFailedAt;
    private string? _lastFailure;

    /// <summary>Adds one success.</summary>
    /// <param name="at">When it happened.</param>
    /// <param name="items">How many items it carried.</param>
    public void Succeed(DateTimeOffset at, long items = 0)
    {
        lock (_gate)
        {
            _succeeded++;
            _items += items;
            _lastSucceededAt = at;
        }
    }

    /// <summary>Adds one failure.</summary>
    /// <param name="at">When it happened.</param>
    /// <param name="failure">The failure code, from the closed set in <see cref="CollectorStatusTracker"/>.</param>
    public void Fail(DateTimeOffset at, string failure)
    {
        lock (_gate)
        {
            _failed++;
            _lastFailedAt = at;
            _lastFailure = failure;
        }
    }

    /// <summary>Reads the totals as a signal.</summary>
    /// <param name="name">The signal name.</param>
    /// <returns>The signal status.</returns>
    public SignalStatus ToSignal(string name)
    {
        lock (_gate)
        {
            return new SignalStatus(name, _succeeded, _items, _lastSucceededAt);
        }
    }

    /// <summary>Reads the totals as a sink.</summary>
    /// <param name="sink">The sink's identity and configuration, without totals.</param>
    /// <returns>The sink status with its totals.</returns>
    public SinkStatus ToSink(SinkStatus sink)
    {
        lock (_gate)
        {
            return sink with
            {
                Accepted = _succeeded,
                Failed = _failed,
                LastAcceptedAt = _lastSucceededAt,
                LastFailedAt = _lastFailedAt,
                LastFailure = _lastFailure,
            };
        }
    }
}
