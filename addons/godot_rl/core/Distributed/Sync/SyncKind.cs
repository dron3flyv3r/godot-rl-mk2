namespace GodotRL.Distributed.Sync;

/// <summary>How steps reach the learner: synchronous rounds of rollouts, or streamed as they are taken.</summary>
public enum SyncKind : byte { Rollouts, Streamed }
