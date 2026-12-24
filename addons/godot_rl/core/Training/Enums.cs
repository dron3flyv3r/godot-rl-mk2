using GodotRL.Discovery;

namespace GodotRL.Training;

/// <summary>How a step ended. Mirrored as the <c>StepOutcome</c> enum of <c>rl_contract.gd</c> (same values).</summary>
[GdMirror("res://addons/godot_rl/runtime/rl_contract.gd")]
public enum StepOutcome : byte { Continued = 0, Terminated = 1, Truncated = 2 }

/// <summary>How an episode ended, as the game reports it. Mirrored as <c>RL.EpisodeResult</c>.</summary>
[GdMirror("res://addons/godot_rl/runtime/rl.gd")]
public enum EpisodeResult : byte { None = 0, Success = 1, Failure = 2, Draw = 3 }

/// <summary>Why a run ended. Written to run.json as its snake_case id; mirrored in the session status the editor reads.</summary>
[GdMirror("res://addons/godot_rl/runtime/training/session_status.gd")]
public enum FinishKind : byte { Completed = 0, StopCondition = 1, StoppedByUser = 2, Failed = 3, Diverged = 4, PreflightFailed = 5 }

/// <summary>A run's status, written to run.json as its snake_case id; mirrored by the editor's run folder reader.</summary>
[GdMirror("res://addons/godot_rl/editor/common/run_folder.gd", Member = "RLRunStatus")]
public enum RunStatus : byte { Running = 0, Finished = 1, Stopped = 2, Failed = 3 }

/// <summary>Where a session is in its life; mirrored in the session status the editor reads.</summary>
[GdMirror("res://addons/godot_rl/runtime/training/session_status.gd", Member = "RLSessionState")]
public enum SessionState : byte { Created, Preflight, Running, Finished, Failed }

/// <summary>What a callback list does with a callback's exception.</summary>
public enum ErrorPolicy : byte { Throw, Collect }
