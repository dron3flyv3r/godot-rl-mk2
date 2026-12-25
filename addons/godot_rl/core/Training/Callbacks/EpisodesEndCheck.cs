using System;
using System.Globalization;
using GodotRL.Diagnostics;
using GodotRL.Training.Session;

namespace GodotRL.Training.Callbacks;

/// <summary>
/// Tells a run why it has no reward to show: after <see cref="StepsBeforeWarning"/> steps in which no episode ended it
/// reports <see cref="NoEpisodeEnded"/>, once.
/// </summary>
public sealed class EpisodesEndCheck(RunProgress progress, DiagnosticList diagnostics) : TrainingCallback
{
    public static readonly DiagnosticCode NoEpisodeEnded = new("training.no_episode_ended", Severity.Warning,
        "A behavior has trained for a long time and none of its episodes has ended, so there is no reward to show.",
        "Call end_episode() when an attempt succeeds or fails, or set Max Decisions on the agent.");

    /// <summary>A tenth of the default run.</summary>
    public const long StepsBeforeWarning = 100_000;

    bool _done;

    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        if (_done || ctx.IsPreflight) return;
        _done = progress.Episodes > 0;
        if (_done || update.TotalSteps < StepsBeforeWarning) return;
        _done = true;
        diagnostics.Warn(NoEpisodeEnded, "", string.Create(CultureInfo.InvariantCulture,
            $"No episode of {ctx.Behavior} has ended in {update.TotalSteps:N0} steps, so there is no reward to show."));
    }
}
