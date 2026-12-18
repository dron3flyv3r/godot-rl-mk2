namespace GodotRL.Distributed.Messages;

/// <summary>Why the learner stops its workers.</summary>
public enum StopReason : byte { Finished = 0, StoppedByUser = 1, Failed = 2, Calibrated = 3 }
