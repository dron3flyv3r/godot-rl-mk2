using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Training.Callbacks;

/// <summary>Finishes with <see cref="FinishKind.StopCondition"/> once progress reaches the target (final stage only, by default).</summary>
public sealed class StopAtReward(float target, bool anyStage = false) : TrainingCallback
{
    public float Target { get; } = target;
    public bool AnyStage { get; } = anyStage;

    public override void OnProgress(in ProgressReading progress, TrainingContext ctx)
    {
        if (progress.Reward < Target || (!AnyStage && !ctx.IsInFinalStage(progress.Stage))) return;
        ctx.Finish(FinishKind.StopCondition,
            string.Create(CultureInfo.InvariantCulture, $"reached reward {progress.Reward:0.###} (target {Target:0.###})"));
    }
}

/// <summary>Finishes once the run's wall time passes the limit.</summary>
public sealed class StopAfterTime(double minutes) : TrainingCallback
{
    public double Minutes { get; } = minutes;

    public override void OnPoll(TrainingContext ctx)
    {
        if (ctx.Elapsed.TotalMinutes >= Minutes)
            ctx.Finish(FinishKind.StopCondition, string.Create(CultureInfo.InvariantCulture, $"ran for {Minutes:0.##} minutes"));
    }
}

/// <summary>Requests a checkpoint every n updates.</summary>
public sealed class CheckpointEvery(int updates) : TrainingCallback
{
    public int Updates { get; } = updates > 0 ? updates : throw new ArgumentOutOfRangeException(nameof(updates));

    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        if (update.Update % Updates == 0) ctx.RequestCheckpoint();
    }
}

/// <summary>Sets a knob from a schedule at the session's clock (an int knob takes the rounded value).</summary>
public sealed class AnnealKnob<T>(Knob<T> knob, Schedule schedule) : TrainingCallback where T : unmanaged, IComparable<T>
{
    public Knob<T> Knob { get; } = knob;
    public Schedule Schedule { get; } = schedule;
    public override void OnTrainingStarted(TrainingContext ctx) => Apply(ctx);
    public override void BeforeUpdate(TrainingContext ctx) => Apply(ctx);

    void Apply(TrainingContext ctx) => ctx.Knob(Knob).Set(ValueAt(ctx.Clock));

    T ValueAt(in TrainingClock clock)
    {
        double value = Schedule.At(clock);
        if (typeof(T) == typeof(float))
        {
            float single = (float)value;
            return Unsafe.As<float, T>(ref single);
        }
        int whole = (int)Math.Round(value);
        return Unsafe.As<int, T>(ref whole);
    }
}

/// <summary>
/// The one-line update log on <see cref="Diagnostics.RLLog"/>:
/// <c>"reacher" update 12: 24,576 of 500,000 steps (4.9%), reward 0.82 over 40 episodes, 3,412 steps/s, update 0.41 s, stage 2 of 4</c>.
/// The reward is the mean of the current stage's recent episodes (<c>ctx.Episodes</c>).
/// </summary>
public sealed class ConsoleProgress(int everyUpdates = 1) : TrainingCallback
{
    public int EveryUpdates { get; } = everyUpdates > 0 ? everyUpdates : throw new ArgumentOutOfRangeException(nameof(everyUpdates));

    public override void OnMetrics(MetricFrame frame, TrainingContext ctx)
    {
        if (ctx.IsPreflight || ctx.Clock.Updates % EveryUpdates != 0) return;
        RLLog.Info(Line(frame, ctx));
    }

    internal static string Line(MetricFrame frame, TrainingContext ctx)
    {
        var culture = CultureInfo.InvariantCulture;
        var clock = ctx.Clock;
        var line = new StringBuilder();
        if (ctx.Behavior.Length > 0) line.Append('"').Append(ctx.Behavior).Append("\" ");
        line.Append(culture, $"update {clock.Updates}: {clock.Steps:N0}");
        line.Append(clock.TotalSteps is { } total ? string.Create(culture, $" of {total:N0} steps ({clock.Progress:0.0%})") : " steps");
        var episodes = ctx.Episodes;
        line.Append(episodes.Count > 0
            ? string.Create(culture, $", reward {episodes.MeanReward:0.###} over {episodes.Count} episodes")
            : ", no episodes yet");
        if (frame.TryGet(Std.Metrics.StepsPerSecond, out float speed)) line.Append(culture, $", {speed:N0} steps/s");
        if (frame.TryGet(Std.Metrics.UpdateSeconds, out float seconds)) line.Append(culture, $", update {seconds:0.00} s");
        if (ctx.StageCount > 0) line.Append(culture, $", stage {ctx.Stage.Index + 1} of {ctx.StageCount}");
        return line.ToString();
    }
}

/// <summary>
/// Writes each update's metric frame as long-format CSV rows <c>step,metric,value</c>, so metrics that start
/// later (evaluation, curriculum, <c>param/…</c>) are never dropped or misaligned. A resumed run appends to the
/// file (a line cut short by a crash is removed first); values use the invariant culture and round-trip exactly.
/// </summary>
public sealed class CsvMetrics(string path) : TrainingCallback, IDisposable
{
    public const string Header = "step,metric,value";

    StreamWriter? _out;

    public string Path { get; } = path;

    public override void OnMetrics(MetricFrame frame, TrainingContext ctx)
    {
        if (ctx.IsPreflight) return;
        var output = _out ??= Open();
        string step = frame.Step.ToString(CultureInfo.InvariantCulture);
        for (int i = 0; i < frame.Count; i++)
        {
            var (metric, value) = frame[i];
            output.Write(step);
            output.Write(',');
            output.Write(metric.Name);
            output.Write(',');
            output.Write(value.ToString("R", CultureInfo.InvariantCulture));
            output.Write('\n');
        }
        output.Flush();
    }

    public override void OnFinished(FinishReason why, TrainingContext ctx) => Dispose();

    public void Dispose()
    {
        _out?.Dispose();
        _out = null;
    }

    StreamWriter Open()
    {
        if (System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path)) is { } folder) Directory.CreateDirectory(folder);
        var stream = new FileStream(Path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        CutPartialLine(stream);
        var output = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (stream.Length == 0) output.Write(Header + "\n");
        return output;
    }

    static void CutPartialLine(FileStream stream)
    {
        long end = stream.Length;
        while (end > 0)
        {
            stream.Position = end - 1;
            if (stream.ReadByte() == '\n') break;
            end--;
        }
        stream.SetLength(end);
        stream.Position = end;
    }
}
