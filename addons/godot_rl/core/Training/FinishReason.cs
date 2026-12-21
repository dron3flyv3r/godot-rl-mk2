using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.Training;

/// <summary>Why a run ended, and who ended it.</summary>
public sealed record FinishReason(FinishKind Kind, string Detail = "", string? By = null, string? ByType = null)
{
    public static readonly DiagnosticCode CallbackFailed = new("training.callback_failed", Severity.Error,
        "A part of training (an Academy module or a callback) threw an error, and the run stopped.",
        "Read the error after the name in the message and fix that part; for your own modules, the script error is in the Output panel.");

    /// <summary>The one FinishKind to RunStatus mapping.</summary>
    public RunStatus Status => Kind switch
    {
        FinishKind.Completed or FinishKind.StopCondition => RunStatus.Finished,
        FinishKind.StoppedByUser => RunStatus.Stopped,
        _ => RunStatus.Failed,
    };

    /// <summary>
    /// True when the run failed around a sound trainer (every worker of a learner was given up, say): its model and a
    /// checkpoint are written as for a run that ended well, so the training done so far is kept. Every run that does not
    /// fail writes them anyway.
    /// </summary>
    public bool TrainerIntact { get; init; }

    /// <summary>
    /// The problems that stopped a session before it trained (a network that does not trace, a shape error), each with its
    /// own code and where it is; empty for every other end.
    /// </summary>
    public IReadOnlyList<Diagnostic> Problems { get; init; } = [];

    /// <summary>Whether the session writes its model and a checkpoint when it ends this way.</summary>
    public bool KeepsTraining => Status != RunStatus.Failed || TrainerIntact;

    /// <summary>"stopped by StopAtGoal: reached reward 0.95 (target 0.9)".</summary>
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
