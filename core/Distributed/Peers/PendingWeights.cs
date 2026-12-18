namespace GodotRL.Distributed.Peers;

/// <summary>A <c>Weights</c> a worker received but has not loaded yet (its round has not begun); the bytes are copied. Empty bytes: a grant.</summary>
internal sealed record PendingWeights(int Version, byte[] Snapshot, byte[] Statistics)
{
    public bool IsGrant => Snapshot.Length == 0;
}
