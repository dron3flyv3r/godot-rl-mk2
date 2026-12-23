namespace GodotRL.Distributed.Peers;

/// <summary>A worker's <c>Spec</c> the learner cannot answer yet (its behavior's session is not built or not running yet); the signature is copied.</summary>
internal sealed record PendingSpec(WorkerPeer Peer, ushort Request, string Behavior, byte[] Signature, long AskedAt);
