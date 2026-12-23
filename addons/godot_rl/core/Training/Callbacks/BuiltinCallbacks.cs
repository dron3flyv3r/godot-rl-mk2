using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Training.Callbacks;

/// <summary>Writes a checkpoint every <c>updates</c> updates.</summary>
public sealed class CheckpointEvery(int updates) : TrainingCallback
{
    /// <summary>Updates between checkpoints.</summary>
    public int Updates { get; } = updates > 0 ? updates : throw new ArgumentOutOfRangeException(nameof(updates));

    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        if (update.Update % Updates == 0) ctx.RequestCheckpoint();
    }
}

/// <summary>
/// Changes a training setting over the run, along a schedule.
/// <para>An int knob takes the rounded value.</para>
/// </summary>
public sealed class AnnealKnob<T>(Knob<T> knob, Schedule schedule) : TrainingCallback where T : unmanaged, IComparable<T>
{
    /// <summary>The setting that changes.</summary>
    public Knob<T> Knob { get; } = knob;
    /// <summary>The value over the run.</summary>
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
/// Prints one line per update: steps, reward, speed and lesson.
/// <para>On <see cref="Diagnostics.RLLog"/>: <c>"reacher" update 12: 24,576 of 500,000 steps (4.9%), reward 0.82 over 40 episodes, eval 0.91, 3,412 steps/s, update 0.41 s, stage 2 of 4</c>.
/// The reward is the mean of the current stage's recent episodes; <c>eval</c> is the last evaluation's mean reward.</para>
/// </summary>
public sealed class ConsoleProgress(int everyUpdates = 1) : TrainingCallback
{
    /// <summary>Updates between lines.</summary>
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
        line.Append(clock.TotalSteps is { } total ? string.Create(culture, $" of {total:N0} steps ({Math.Min(1.0, (double)clock.Steps / total):0.0%})") : " steps");
        var episodes = ctx.Episodes;
        line.Append(episodes.Count > 0
            ? string.Create(culture, $", reward {episodes.MeanReward:0.###} over {episodes.Count} episodes")
            : ", no episodes yet");
        if (ctx.LastProgress is { FromEvaluation: true } evaluated) line.Append(culture, $", eval {evaluated.Reward:0.###}");
        if (frame.TryGet(Std.Metrics.StepsPerSecond, out float speed)) line.Append(culture, $", {speed:N0} steps/s");
        if (frame.TryGet(Std.Metrics.UpdateSeconds, out float seconds)) line.Append(culture, $", update {seconds:0.00} s");
        if (ctx.StageCount > 0) line.Append(culture, $", stage {ctx.Stage.Index + 1} of {ctx.StageCount}");
        return line.ToString();
    }
}

/// <summary>
/// Writes every metric to a CSV file with the columns <c>step,metric,value</c>.
/// <para>Long format, so metrics that start later are never dropped or misaligned. A resumed run appends to the
/// file (a line cut short by a crash is removed first); values use the invariant culture and round-trip exactly.</para>
/// </summary>
public sealed class CsvMetrics(string path) : TrainingCallback, IDisposable
{
    /// <summary>The first line of the file.</summary>
    public const string Header = "step,metric,value";

    StreamWriter? _out;

    /// <summary>The file written.</summary>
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

    /// <summary>Closes the file; the run's end does it too.</summary>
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
