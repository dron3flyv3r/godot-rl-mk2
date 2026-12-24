using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.Training;

/// <summary>Why a run ended, and who ended it.</summary>
/// <param name="Kind">How it ended: completed, stop condition, user, failed, diverged or preflight failed.</param>
/// <param name="Detail">The reason in words.</param>
/// <param name="By">The label of the callback that ended it; null when none did.</param>
/// <param name="ByType">The type of what ended it; null when unknown.</param>
public sealed record FinishReason(FinishKind Kind, string Detail = "", string? By = null, string? ByType = null)
{
    /// <summary>The problem code of a callback that threw. A run started from code ends as failed; a game goes on training.</summary>
    public static readonly DiagnosticCode CallbackFailed = new("training.callback_failed", Severity.Error,
        "A part of training (an Academy module or a callback) threw an error. In a game the run goes on without what that part was doing; a run started from C# code ends as failed.",
        "Read the error after the name in the message and fix that part; for your own modules, the script error is in the Output panel.");

    /// <summary>Finished, stopped or failed, as <c>run.json</c> says it.</summary>
    public RunStatus Status => Kind switch
    {
        FinishKind.Completed or FinishKind.StopCondition => RunStatus.Finished,
        FinishKind.StoppedByUser => RunStatus.Stopped,
        _ => RunStatus.Failed,
    };

    /// <summary>
    /// True when the run failed but the training done so far is sound, so it is saved.
    /// <para>Every worker of a learner was given up, say: its model and a checkpoint are written as for a run that ended well.</para>
    /// </summary>
    public bool TrainerIntact { get; init; }

    /// <summary>
    /// The problems that stopped a run before it trained; empty otherwise.
    /// <para>The problems that stopped a session before it trained (a network that does not trace, a shape error), each with its
    /// own code and where it is; empty for every other end.</para>
    /// </summary>
    public IReadOnlyList<Diagnostic> Problems { get; init; } = [];

    /// <summary>Whether the model and a checkpoint are written for this end.</summary>
    public bool KeepsTraining => Status != RunStatus.Failed || TrainerIntact;

    /// <summary>The reason as one line: "stopped by StopAtGoal: reached reward 0.95 (target 0.9)".</summary>
    public string Describe()
    {
        string what = Kind switch
        {
            FinishKind.Completed => "completed",
            FinishKind.StopCondition => "stopped",
            FinishKind.StoppedByUser => "stopped by the user",
            FinishKind.Failed => "failed",
            FinishKind.Diverged => "diverged",
            _ => "preflight failed",
        };
        if (By is not null && Kind != FinishKind.StoppedByUser) what += " by " + By;
        return Detail.Length > 0 ? what + ": " + Detail : what;
    }
}
