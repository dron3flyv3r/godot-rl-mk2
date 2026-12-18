using System;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The measuring window of one trial worker: after a warm-up, the steps it takes over the measuring time give its speed.
/// Fed with the step count and the time at each tick; allocation-free.
/// </summary>
public sealed class TrialRun(TimeSpan warmup, TimeSpan measure)
{
    double _beganAt = double.NaN;
    double _measuringFrom = double.NaN;
    long _stepsAtMeasuringFrom;

    public bool IsDone { get; private set; }
    /// <summary>Steps per second over the measuring time; valid once <see cref="IsDone"/>.</summary>
    public float StepsPerSecond { get; private set; }
    public bool IsMeasuring => !double.IsNaN(_measuringFrom) && !IsDone;

    /// <summary>The steps taken in the current window per second so far (the heartbeat's speed); 0 before measuring.</summary>
    public float Current(long totalSteps, double now) =>
        IsDone ? StepsPerSecond : IsMeasuring && now > _measuringFrom ? (float)((totalSteps - _stepsAtMeasuringFrom) / (now - _measuringFrom)) : 0f;

    /// <summary>Call once per tick with the steps taken in all (<paramref name="totalSteps"/>) and the clock in seconds.</summary>
    public void Tick(long totalSteps, double now)
    {
        if (IsDone) return;
        if (double.IsNaN(_beganAt)) _beganAt = now;
        if (double.IsNaN(_measuringFrom))
        {
            if (now - _beganAt < warmup.TotalSeconds) return;
            _measuringFrom = now;
            _stepsAtMeasuringFrom = totalSteps;
            return;
        }
        double elapsed = now - _measuringFrom;
        if (elapsed < measure.TotalSeconds) return;
        StepsPerSecond = (float)((totalSteps - _stepsAtMeasuringFrom) / elapsed);
        IsDone = true;
    }
}
