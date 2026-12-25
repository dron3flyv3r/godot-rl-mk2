using System;

namespace GodotRL.Training.Callbacks;

/// <summary>
/// Writes a checkpoint every <c>interval</c> of real time, after the update that runs when it is due.
/// <para>The first interval begins when this process starts to train, in a resumed run too.</para>
/// </summary>
public sealed class CheckpointInterval : TrainingCallback
{
    readonly TimeProvider _time;
    long _last;

    public CheckpointInterval(TimeSpan interval) : this(interval, TimeProvider.System) { }

    /// <summary>Reads the time from <paramref name="time"/>.</summary>
    public CheckpointInterval(TimeSpan interval, TimeProvider time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(time);
        Interval = interval;
        _time = time;
    }

    /// <summary>Time between checkpoints.</summary>
    public TimeSpan Interval { get; }

    public override void OnTrainingStarted(TrainingContext ctx) => _last = _time.GetTimestamp();

    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        if (_time.GetElapsedTime(_last) < Interval) return;
        _last = _time.GetTimestamp();
        ctx.RequestCheckpoint();
    }
}
