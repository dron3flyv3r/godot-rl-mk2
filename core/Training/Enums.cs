namespace GodotRL.Training;

/// <summary>How a step ended. Mirrored as <c>RLContract.StepOutcome</c> (same values).</summary>
public enum StepOutcome : byte { Continued = 0, Terminated = 1, Truncated = 2 }

/// <summary>How an episode ended, as the game reports it. Mirrored as <c>RLAgent.EpisodeResult</c>.</summary>
public enum EpisodeResult : byte { None = 0, Success = 1, Failure = 2 }

/// <summary>Why a run ended. Mirrored in GDScript (same values).</summary>
public enum FinishKind : byte { Completed = 0, StopCondition = 1, StoppedByUser = 2, Failed = 3, Diverged = 4, PreflightFailed = 5 }

/// <summary>A run's status in run.json. Mirrored in GDScript (same values; the editor adds <c>interrupted</c>).</summary>
public enum RunStatus : byte { Running = 0, Finished = 1, Stopped = 2, Failed = 3 }

public enum SessionState : byte { Created, Preflight, Running, Finished, Failed }

/// <summary>What a callback list does with a callback's exception.</summary>
public enum ErrorPolicy : byte { Throw, Collect }
