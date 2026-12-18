using System;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// When to send the next heartbeat and when a silent peer is lost, by a <see cref="TimeProvider"/> (a fake one in tests).
/// <see cref="Heard"/> on every message received; <see cref="IsSilent"/> once nothing came for the timeout.
/// </summary>
internal sealed class Heartbeats
{
    readonly TimeProvider _clock;
    readonly TimeSpan _interval;
    readonly TimeSpan _timeout;
    long _lastHeard;
    long _lastSent;

    public Heartbeats(TimeProvider clock, TimeSpan interval, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, interval);
        _clock = clock;
        _interval = interval;
        _timeout = timeout;
        _lastHeard = _lastSent = clock.GetTimestamp();
    }

    public void Heard() => _lastHeard = _clock.GetTimestamp();

    public bool IsSilent => _clock.GetElapsedTime(_lastHeard) > _timeout;
    public TimeSpan Silence => _clock.GetElapsedTime(_lastHeard);
    public TimeSpan Timeout => _timeout;

    /// <summary>True (and the clock restarts) when a heartbeat is due.</summary>
    public bool Due()
    {
        if (_clock.GetElapsedTime(_lastSent) < _interval) return false;
        _lastSent = _clock.GetTimestamp();
        return true;
    }
}
