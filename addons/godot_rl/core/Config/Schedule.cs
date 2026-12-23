using System;
using System.Text.Json;

namespace GodotRL.Config;

/// <summary>Where training is, for schedules: steps, the run's budget (null = none) and updates.</summary>
public readonly record struct TrainingClock(long Steps, long? TotalSteps, int Updates)
{
    /// <summary>
    /// The steps of the slowest behavior that shares the environment, since they end together; null for one that trains alone.
    /// </summary>
    public long? SlowestSteps { get; init; }

    /// <summary>Steps over the budget, in [0, 1]; 0 without a budget. Behaviors that end together share the slowest one's.</summary>
    public double Progress => TotalSteps is > 0 ? Math.Min(1.0, (double)Math.Min(Steps, SlowestSteps ?? Steps) / TotalSteps.Value) : 0.0;
}

/// <summary>A value over training (learning rate, entropy coefficient, clip).</summary>
public abstract record Schedule
{
    public abstract double At(in TrainingClock clock);

    /// <summary>The lowest and highest value over the run, checked against the <c>[Hyper]</c> limits before training.</summary>
    public virtual (double Low, double High) Bounds
    {
        get
        {
            double start = At(new TrainingClock(0, 1, 0)), end = At(new TrainingClock(1, 1, 0));
            return (Math.Min(start, end), Math.Max(start, end));
        }
    }

    public static Schedule Constant(double value) => new ConstantSchedule(value);
    /// <summary>From <paramref name="start"/> at progress 0 to <paramref name="end"/> at progress 1.</summary>
    public static Schedule Linear(double start, double end) => new LinearSchedule(start, end);

    public static implicit operator Schedule(double value) => Constant(value);

    /// <summary>The schedule in words for a summary: its value, or where it starts and ends (<c>0.0003 → 0</c>).</summary>
    public virtual string Describe(Func<double, string> number)
    {
        double start = At(new TrainingClock(0, 1, 0)), end = At(new TrainingClock(1, 1, 0));
        return start == end ? number(start) : $"{number(start)} → {number(end)}";
    }

    /// <summary>A constant is a plain number; another schedule is its record (<c>{"type": "linear", "start": …, "end": …}</c>).</summary>
    public abstract void WriteJson(Utf8JsonWriter w);

    /// <summary>The built-in schedules from their JSON form; null when the JSON is not one.</summary>
    public static Schedule? ReadJson(JsonElement json)
    {
        if (json.ValueKind == JsonValueKind.Number) return Constant(json.GetDouble());
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("type", out var type)) return null;
        return type.ValueKind == JsonValueKind.String && type.GetString() == LinearSchedule.TypeName
               && json.TryGetProperty("start", out var start) && start.ValueKind == JsonValueKind.Number
               && json.TryGetProperty("end", out var end) && end.ValueKind == JsonValueKind.Number
            ? Linear(start.GetDouble(), end.GetDouble())
            : null;
    }
}

public sealed record ConstantSchedule(double Value) : Schedule
{
    public override double At(in TrainingClock clock) => Value;
    public override void WriteJson(Utf8JsonWriter w) => w.WriteNumberValue(Value);
}

public sealed record LinearSchedule(double Start, double End) : Schedule
{
    internal const string TypeName = "linear";

    public override double At(in TrainingClock clock) => Start + (End - Start) * Math.Clamp(clock.Progress, 0.0, 1.0);

    public override void WriteJson(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteString("type", TypeName);
        w.WriteNumber("start", Start);
        w.WriteNumber("end", End);
        w.WriteEndObject();
    }
}
