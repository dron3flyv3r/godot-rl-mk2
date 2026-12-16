using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.Training.Session;

/// <summary>
/// A run's folder layout: <c>model.rlmodel</c>, <c>best.rlmodel</c>, <c>best_stage_&lt;n&gt;.rlmodel</c>,
/// <c>stage_&lt;n&gt;_complete.rlmodel</c>, <c>metrics.bin</c>, <c>checkpoints/</c>, <c>run.json</c>. Atomic writes.
/// </summary>
public sealed class RunFolder
{
    public const string Model = "model.rlmodel";
    public const string Best = "best.rlmodel";
    public const string Metrics = "metrics.bin";
    public const string Checkpoints = "checkpoints";
    public const string RunJson = "run.json";
    /// <summary>Run-level state saved once per checkpoint, not per session (shared curriculum drivers, module state).</summary>
    public const string RunState = "checkpoints/run_state.rlckpt";

    RunFolder(string path, bool resumed)
    {
        Path = path;
        IsResumed = resumed;
    }

    public string Path { get; }
    /// <summary>Opened with <see cref="Resume"/>: the session loads the newest checkpoint before training starts.</summary>
    public bool IsResumed { get; }

    public static RunFolder Create(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Directory.CreateDirectory(System.IO.Path.Combine(path, Checkpoints));
        return new RunFolder(path, resumed: false);
    }

    public static RunFolder Resume(string path)
    {
        if (!Directory.Exists(System.IO.Path.Combine(path, Checkpoints)))
            throw new DirectoryNotFoundException($"'{path}' is not a run folder (it has no {Checkpoints}/).");
        return new RunFolder(path, resumed: true);
    }

    public static string BestOfStage(int stage) => $"best_stage_{stage}.rlmodel";
    public static string StageComplete(int stage) => $"stage_{stage}_complete.rlmodel";

    /// <summary>The absolute path of a file in the run (<paramref name="name"/> is one of the names above).</summary>
    public string Of(string name) => System.IO.Path.Combine(Path, name);

    public void WriteModel(string name, ModelFile model)
    {
        ArgumentNullException.ThrowIfNull(model);
        WriteAtomic(name, model.Write);
    }

    /// <summary>
    /// <c>{"status", "updated"}</c>, and once finished <c>"finish_reason"</c>, <c>"finished_by"</c>,
    /// <c>"finished_by_type"</c>, <c>"finished_detail"</c>. Statuses and reasons are snake_case enum ids.
    /// </summary>
    public void WriteRunJson(RunStatus status, FinishReason? finish = null) => WriteAtomic(RunJson, stream =>
    {
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("status", IdOf(status));
        json.WriteString("updated", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        if (finish is not null)
        {
            json.WriteString("finish_reason", IdOf(finish.Kind));
            json.WriteString("finished_by", finish.By);
            json.WriteString("finished_by_type", finish.ByType);
            json.WriteString("finished_detail", finish.Detail);
        }
        json.WriteEndObject();
    });

    /// <summary>The snake_case id of an enum value (<c>StopCondition</c> → <c>stop_condition</c>): the one status mapping.</summary>
    public static string IdOf<T>(T value) where T : struct, Enum
    {
        string name = value.ToString();
        var id = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0) id.Append('_');
            id.Append(char.ToLowerInvariant(name[i]));
        }
        return id.ToString();
    }

    void WriteAtomic(string name, Action<Stream> write)
    {
        string path = Of(name);
        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write)) write(stream);
        File.Move(temporary, path, overwrite: true);
    }
}

/// <summary>One value of <c>metrics.bin</c>.</summary>
public readonly record struct MetricPoint(Metric Metric, long Step, double WallSeconds, float Value);

/// <summary>
/// metrics.bin (<c>GDRLMET2</c>): a header per <see cref="Metric"/>, per-episode records, per-update frames.
/// <code>
/// u8 0  u16 id  u8 group  u8 format  u8 reduce  u16 nlen  name  u16 llen  label   define
/// u8 1  u16 id  i64 step  f64 wall  f32 value                                  value
/// </code>
/// A new file defines every <see cref="Std.Metrics"/> key in declaration order; other metrics are defined when first
/// written. Episode reward and length are written per episode, so the frame's copies of them are skipped.
/// Reopening a run appends after the last complete record (a partial one from a crash is cut).
/// </summary>
public sealed class MetricsWriter(RunFolder folder) : TrainingCallback, IDisposable
{
    public static ReadOnlySpan<byte> Magic => "GDRLMET2"u8;
    public RunFolder Folder { get; } = folder;

    const byte DefineRecord = 0;
    const byte ValueRecord = 1;
    const int ValueSize = 1 + 2 + 8 + 8 + 4;

    static readonly Metric[] StandardOrder = DeclaredMetrics();

    readonly Dictionary<Metric, ushort> _ids = new();
    readonly byte[] _value = new byte[ValueSize];
    readonly Stopwatch _wall = new();
    FileStream? _stream;
    double _wallOffset;

    public override void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx)
    {
        if (ctx.IsPreflight) return;
        long step = ctx.Clock.Steps;
        Write(Std.Metrics.EpisodeReward, step, episode.Reward);
        Write(Std.Metrics.EpisodeLength, step, episode.Length);
    }

    public override void OnMetrics(MetricFrame frame, TrainingContext ctx)
    {
        if (ctx.IsPreflight) return;
        for (int i = 0; i < frame.Count; i++)
        {
            var (metric, value) = frame[i];
            if (metric.Equals(Std.Metrics.EpisodeReward) || metric.Equals(Std.Metrics.EpisodeLength)) continue;
            Write(metric, frame.Step, value);
        }
        _stream?.Flush();
    }

    public override void OnFinished(FinishReason why, TrainingContext ctx) => Dispose();

    public void Dispose()
    {
        _stream?.Dispose();
        _stream = null;
    }

    void Write(Metric metric, long step, float value)
    {
        var stream = Open();
        if (!_ids.TryGetValue(metric, out ushort id)) id = Define(stream, metric);
        var r = _value.AsSpan();
        r[0] = ValueRecord;
        BinaryPrimitives.WriteUInt16LittleEndian(r[1..], id);
        BinaryPrimitives.WriteInt64LittleEndian(r[3..], step);
        BinaryPrimitives.WriteDoubleLittleEndian(r[11..], _wallOffset + _wall.Elapsed.TotalSeconds);
        BinaryPrimitives.WriteSingleLittleEndian(r[19..], value);
        stream.Write(r);
    }

    FileStream Open()
    {
        if (_stream is not null) return _stream;
        var stream = new FileStream(Folder.Of(RunFolder.Metrics), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        if (stream.Length == 0)
        {
            stream.Write(Magic);
            foreach (var metric in StandardOrder) Define(stream, metric);
        }
        else
        {
            var known = Scan(stream, null);
            foreach (var (metric, id) in known.Ids) _ids[metric] = id;
            _wallOffset = known.LastWall;
            stream.SetLength(known.End);
            stream.Seek(0, SeekOrigin.End);
        }
        _wall.Start();
        return _stream = stream;
    }

    ushort Define(Stream stream, Metric metric)
    {
        if (_ids.Count == ushort.MaxValue) throw new InvalidOperationException("metrics.bin holds at most 65535 metrics.");
        ushort id = (ushort)_ids.Count;
        _ids[metric] = id;
        byte[] name = Encoding.UTF8.GetBytes(metric.Name);
        byte[] label = Encoding.UTF8.GetBytes(metric.Label);
        var record = new byte[1 + 2 + 3 + 2 + name.Length + 2 + label.Length];
        var r = record.AsSpan();
        r[0] = DefineRecord;
        BinaryPrimitives.WriteUInt16LittleEndian(r[1..], id);
        (r[3], r[4], r[5]) = ((byte)metric.Group, (byte)metric.Format, (byte)metric.Reduce);
        BinaryPrimitives.WriteUInt16LittleEndian(r[6..], (ushort)name.Length);
        name.CopyTo(r[8..]);
        BinaryPrimitives.WriteUInt16LittleEndian(r[(8 + name.Length)..], (ushort)label.Length);
        label.CopyTo(r[(10 + name.Length)..]);
        stream.Write(record);
        return id;
    }

    /// <summary>Every complete value of a metrics file, metrics resolved by name (<c>KeyIndex.ResolveMetric</c>).</summary>
    public static IReadOnlyList<MetricPoint> Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var points = new List<MetricPoint>();
        Scan(stream, points);
        return points;
    }

    readonly record struct Scanned(List<(Metric Metric, ushort Id)> Ids, long End, double LastWall);

    /// <summary>Reads defines (and values into <paramref name="points"/>); stops at the first incomplete record.</summary>
    static Scanned Scan(Stream stream, List<MetricPoint>? points)
    {
        stream.Position = 0;
        var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var byId = new Dictionary<ushort, Metric>();
        var ids = new List<(Metric, ushort)>();
        double lastWall = 0;
        Span<byte> magic = stackalloc byte[8];
        if (stream.Read(magic) < magic.Length) return new Scanned(ids, 0, 0);
        if (!magic.SequenceEqual(Magic)) throw new InvalidDataException("Not a GodotRL metrics file (GDRLMET2).");
        long complete = stream.Position;
        try
        {
            while (stream.Position < stream.Length)
            {
                byte kind = reader.ReadByte();
                ushort id = reader.ReadUInt16();
                if (kind == DefineRecord)
                {
                    var (group, format, reduce) = ((MetricGroup)reader.ReadByte(), (MetricFormat)reader.ReadByte(), (Reduce)reader.ReadByte());
                    string name = ReadText(reader);
                    string label = ReadText(reader);
                    var metric = KeyIndex.ResolveMetric(name, group, reduce, format, label);
                    byId[id] = metric;
                    ids.Add((metric, id));
                }
                else if (kind == ValueRecord)
                {
                    long step = reader.ReadInt64();
                    double wall = reader.ReadDouble();
                    float value = reader.ReadSingle();
                    lastWall = wall;
                    if (points is not null && byId.TryGetValue(id, out var metric)) points.Add(new MetricPoint(metric, step, wall, value));
                }
                else throw new InvalidDataException($"metrics.bin: unknown record kind {kind}.");
                complete = stream.Position;
            }
        }
        catch (EndOfStreamException)
        {
            // A record cut short by a crash: everything before it is kept.
        }
        return new Scanned(ids, complete, lastWall);
    }

    static string ReadText(BinaryReader reader)
    {
        int length = reader.ReadUInt16();
        var bytes = reader.ReadBytes(length);
        if (bytes.Length < length) throw new EndOfStreamException();
        return Encoding.UTF8.GetString(bytes);
    }

    static Metric[] DeclaredMetrics()
    {
        var fields = typeof(Std.Metrics).GetFields(BindingFlags.Public | BindingFlags.Static);
        var metrics = new List<Metric>(fields.Length);
        foreach (var field in fields)
            if (field.GetValue(null) is Metric metric) metrics.Add(metric);
        return metrics.ToArray();
    }
}

/// <summary>
/// Writes the session's state tree through <see cref="CheckpointFile"/> as <c>checkpoints/update_&lt;n&gt;.rlckpt</c>;
/// prunes to <see cref="Keep"/> files (fewer than 1: keeps all); resumes from the newest one.
/// </summary>
public sealed class CheckpointWriter(RunFolder folder, StateTree state, int keep)
{
    public static readonly Diagnostics.DiagnosticCode NothingToResume = new("checkpoint.none");
    const string Prefix = "update_";
    const string Extension = ".rlckpt";

    public RunFolder Folder { get; } = folder;
    public StateTree State { get; } = state;
    public int Keep { get; } = keep;

    public static string NameOf(int update) => Prefix + update.ToString(CultureInfo.InvariantCulture) + Extension;

    public string Write(int update, PolicySignature signature)
    {
        string path = System.IO.Path.Combine(Folder.Path, RunFolder.Checkpoints, NameOf(update));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        CheckpointFile.Write(path, State, signature);
        Prune();
        return path;
    }

    public bool TryResume(PolicySignature signature, Diagnostics.DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var saved = Saved();
        if (saved.Count == 0)
        {
            diagnostics.Error(NothingToResume, Folder.Path, "The run has no checkpoint to resume from.");
            return false;
        }
        var found = CheckpointFile.Read(saved[^1].Path, State, signature);
        diagnostics.AddRange(found);
        return !found.HasErrors;
    }

    /// <summary>The checkpoint files, oldest first.</summary>
    public IReadOnlyList<(int Update, string Path)> Saved()
    {
        var saved = new List<(int, string)>();
        string folder = System.IO.Path.Combine(Folder.Path, RunFolder.Checkpoints);
        if (!Directory.Exists(folder)) return saved;
        foreach (var path in Directory.GetFiles(folder, Prefix + "*" + Extension))
        {
            string number = System.IO.Path.GetFileNameWithoutExtension(path)[Prefix.Length..];
            if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int update)) saved.Add((update, path));
        }
        saved.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return saved;
    }

    void Prune()
    {
        if (Keep < 1) return;
        var saved = Saved();
        for (int i = 0; i < saved.Count - Keep; i++) File.Delete(saved[i].Path);
    }
}

/// <summary>Keeps the best model (and per-stage best, by reward within the stage) by an <see cref="IProgressRanking"/>.</summary>
public sealed class BestModelKeeper(RunFolder? folder, IProgressRanking ranking) : IStateful
{
    readonly SortedDictionary<int, float> _bestRewardByStage = new();

    public RunFolder? Folder { get; } = folder;
    public IProgressRanking Ranking { get; } = ranking;
    public ProgressReading? Best { get; private set; }

    /// <summary>True when the reading is the new best (the model was written).</summary>
    public bool Offer(in ProgressReading reading, Func<ModelFile> export)
    {
        ArgumentNullException.ThrowIfNull(export);
        bool best = Best is not { } current || Ranking.IsBetter(reading, current);
        int stage = reading.Stage.Index;
        bool stageBest = !reading.Stage.IsNone && (!_bestRewardByStage.TryGetValue(stage, out float reward) || reading.Reward > reward);
        if (!best && !stageBest) return false;
        var model = Folder is null ? null : export();
        if (best)
        {
            Best = reading;
            if (model is not null) Folder!.WriteModel(RunFolder.Best, model);
        }
        if (stageBest)
        {
            _bestRewardByStage[stage] = reading.Reward;
            if (model is not null) Folder!.WriteModel(RunFolder.BestOfStage(stage), model);
        }
        return best;
    }

    public void Save(StateWriter w)
    {
        if (Best is { } best)
        {
            w.Floats("best_reward", [best.Reward]);
            w.Ints("best_stage", [best.Stage.Index, best.FromEvaluation ? 1 : 0]);
        }
        var stages = new int[_bestRewardByStage.Count];
        var rewards = new float[_bestRewardByStage.Count];
        int i = 0;
        foreach (var (stage, reward) in _bestRewardByStage) (stages[i], rewards[i++]) = (stage, reward);
        w.Ints("stages", stages);
        w.Floats("stage_rewards", rewards);
    }

    public void Load(StateReader r)
    {
        Best = null;
        _bestRewardByStage.Clear();
        if (r.Has("best_reward"))
        {
            var stage = r.Ints("best_stage");
            Best = new ProgressReading(r.Floats("best_reward")[0], new Curriculum.StageRef(stage[0]), stage[1] != 0);
        }
        var stages = r.Ints("stages");
        var rewards = r.Floats("stage_rewards");
        for (int i = 0; i < stages.Length && i < rewards.Length; i++) _bestRewardByStage[stages[i]] = rewards[i];
    }
}

/// <summary>Reward, else stage then reward when there are stages.</summary>
public sealed class DefaultRanking(bool byStage) : IProgressRanking
{
    public bool ByStage { get; } = byStage;
    public bool IsBetter(in ProgressReading candidate, in ProgressReading best) =>
        ByStage && candidate.Stage.Index != best.Stage.Index
            ? candidate.Stage.Index > best.Stage.Index
            : candidate.Reward > best.Reward;
}

/// <summary>Collection clock (paused during updates) and steps per second.</summary>
public sealed class SpeedMeter
{
    readonly Stopwatch _collecting = new();
    long _stepsAtSample;

    public void Resume() => _collecting.Start();
    public void Pause() => _collecting.Stop();

    /// <summary>Steps per second of collection time since the last sample; the clock restarts from here.</summary>
    public float Sample(long steps)
    {
        double seconds = Math.Max(_collecting.Elapsed.TotalSeconds, 1e-6);
        float perSecond = (float)((steps - _stepsAtSample) / seconds);
        _stepsAtSample = steps;
        bool running = _collecting.IsRunning;
        _collecting.Reset();
        if (running) _collecting.Start();
        return perSecond;
    }
}
