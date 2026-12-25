using System;
using System.IO;
using GodotRL.Diagnostics;
using GodotRL.State;
using GodotRL.Training.Session;

namespace GodotRL.Training.Callbacks;

/// <summary>
/// Saves a checkpoint that is never deleted each time the run has trained another <c>interval</c>.
/// <para>One per session; the sessions of a run share <see cref="LongTermCheckpoints"/>. The time before a resume counts.
/// Stored experience is left out, whatever the algorithm's setting says of the other checkpoints.</para>
/// </summary>
public sealed class LongTermInterval : TrainingCallback
{
    readonly LongTermCheckpoints _checkpoints;
    readonly string _behavior;
    readonly Func<TrainingContext, TimeSpan> _trained;
    long _passed;
    bool _reported;

    public LongTermInterval(TimeSpan interval, LongTermCheckpoints checkpoints, string behavior)
        : this(interval, checkpoints, behavior, ctx => ctx.Elapsed) { }

    /// <summary>Reads how long the run has trained from <paramref name="trained"/>.</summary>
    internal LongTermInterval(TimeSpan interval, LongTermCheckpoints checkpoints, string behavior, Func<TrainingContext, TimeSpan> trained)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        Interval = interval;
        _checkpoints = checkpoints;
        _behavior = behavior;
        _trained = trained;
    }

    /// <summary>Training time between two of them.</summary>
    public TimeSpan Interval { get; }

    public override void OnTrainingStarted(TrainingContext ctx)
    {
        _passed = Passed(ctx);
        if (ctx.Folder is { } folder) _checkpoints.Join(_behavior, folder);
    }

    /// <summary>
    /// Every behavior is polled about once a second, also one whose agents are gone and that no longer updates, so the
    /// parts of a checkpoint are saved within moments of each other.
    /// </summary>
    public override void OnPoll(TrainingContext ctx)
    {
        long passed = Passed(ctx);
        if (passed > _passed)
        {
            _passed = passed;
            Try(() => _checkpoints.Begin(Interval * passed));
        }
        if (_checkpoints.Needs(_behavior))
            Try(() => _checkpoints.Add(_behavior, ctx.Clock.Updates, to => ctx.WriteStateTo(to, StateContents.WithoutExperience)));
    }

    public override void OnFinished(FinishReason why, TrainingContext ctx) => Try(() => _checkpoints.Leave(_behavior));

    long Passed(TrainingContext ctx) => _trained(ctx).Ticks / Interval.Ticks;

    /// <summary>A write that fails gives up that checkpoint and is a warning, once; the next is tried as usual.</summary>
    void Try(Action write)
    {
        try
        {
            write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!_reported) RLLog.Report(new Diagnostic(Severity.Warning, TrainingSession.CheckpointNotWritten, _behavior,
                $"A long-term checkpoint could not be written: {e.Message}"));
            _reported = true;
            try { _checkpoints.Abandon(); }
            catch (Exception left) when (left is IOException or UnauthorizedAccessException) { }
        }
    }
}
