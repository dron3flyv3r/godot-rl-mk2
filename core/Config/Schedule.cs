using System;

namespace GodotRL.Config;

/// <summary>Where training is, for schedules: progress in [0, 1] and absolute counts.</summary>
public readonly record struct TrainingClock(double Progress, long Steps, int Updates);

/// <summary>A value over training (learning rate, entropy coefficient, clip).</summary>
public abstract record Schedule
{
    public abstract double At(in TrainingClock clock);

    public static Schedule Constant(double value) => new ConstantSchedule(value);
    /// <summary>From <paramref name="start"/> at progress 0 to <paramref name="end"/> at progress 1.</summary>
    public static Schedule Linear(double start, double end) => new LinearSchedule(start, end);

    public static implicit operator Schedule(double value) => Constant(value);
}

public sealed record ConstantSchedule(double Value) : Schedule
{
    public override double At(in TrainingClock clock) => Value;
}

public sealed record LinearSchedule(double Start, double End) : Schedule
{
    public override double At(in TrainingClock clock) => Start + (End - Start) * Math.Clamp(clock.Progress, 0.0, 1.0);
}
