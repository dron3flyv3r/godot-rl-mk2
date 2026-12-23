using System;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// A <c>Weights</c> a worker received but has not loaded yet (its round has not begun), its bytes copied into buffers
/// that are kept and reused (through a <c>ReusePool</c>), so receiving weights allocates nothing once warm. An empty
/// snapshot: a grant.
/// </summary>
internal sealed class PendingWeights
{
    readonly WireBuffer _snapshot = new();
    readonly WireBuffer _statistics = new();

    public int Version { get; private set; }
    public ReadOnlyMemory<byte> Snapshot => _snapshot.WrittenMemory;
    public ReadOnlyMemory<byte> Statistics => _statistics.WrittenMemory;
    public bool IsGrant => _snapshot.Length == 0;
    /// <summary>Set when these are the behavior's last weights: why it ended.</summary>
    public BehaviorEnded? Ending { get; private set; }
    /// <summary>The synced values that arrived before them (<see cref="Sync.SyncedValues.ReceivedCount"/>): they take effect together.</summary>
    public long SyncedBefore { get; private set; }

    /// <summary>Copies <paramref name="weights"/>, which is valid during its dispatch only.</summary>
    public void Fill(in Weights weights, BehaviorEnded? ending, long syncedBefore)
    {
        SyncedBefore = syncedBefore;
        Ending = ending;
        Version = weights.Version;
        _snapshot.Clear();
        _snapshot.WriteRaw(weights.Snapshot.Span);
        _statistics.Clear();
        _statistics.WriteRaw(weights.Statistics.Span);
    }
}
