namespace GodotRL.Distributed.Messages;

/// <summary>
/// Why one side refused the other. Values are frozen with <see cref="Refused"/>; add new ones at the end. <see cref="Sync"/>:
/// a worker chose another sync strategy for a behavior than its learner did.
/// </summary>
public enum RefuseReason : byte { Protocol = 0, Build = 1, Token = 2, Signature = 3, Full = 4, Stopping = 5, Other = 6, Sync = 7 }
