using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Training.Session;

/// <summary>
/// metrics.bin (<c>GDRLMET2</c>): a header per <see cref="Metric"/>, per-episode records, per-update frames.
/// <code>
/// u8 0  u16 id  u8 group  u8 format  u8 reduce  u16 nlen  name  u16 llen  label   define
/// u8 1  u16 id  i64 step  f64 wall  f32 value                                  value
/// </code>
/// A new file defines every <see cref="Std.Metrics"/> key in declaration order; other metrics are defined when first
/// written. Episode reward and length are written per episode, so the frame's copies of them are skipped; an
/// evaluation's mean reward and length are written when its result arrives (<see cref="OnEvaluated"/>).
/// Reopening a run appends after the last complete record (a partial one from a crash is cut).
/// </summary>
public sealed class MetricsWriter(RunFolder folder) : TrainingCallback, IDisposable
{
    public static readonly DiagnosticCode BadFile = new("metrics.bad_file", Severity.Error,
        "A run's metrics file cannot be read.",
        "The run folder is damaged or from another version: train again, or remove the run.");

    public static ReadOnlySpan<byte> Magic => "GDRLMET2"u8;
    public RunFolder Folder { get; } = folder;

    const byte DefineRecord = 0;
    const byte ValueRecord = 1;
    const int ValueSize = 1 + 2 + 8 + 8 + 4;

    static readonly Metric[] StandardOrder = [.. KeyIndex.Declared<Metric>()];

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

    /// <summary>An evaluation's result, at the step count it arrived at; an evaluation that played no episodes writes nothing.</summary>
    public void OnEvaluated(in EvaluationResult result, TrainingContext ctx)
    {
        if (ctx.IsPreflight || result.Episodes == 0) return;
        long step = ctx.Clock.Steps;
        Write(Std.Metrics.EvalReward, step, result.MeanReward);
        Write(Std.Metrics.EvalLength, step, result.MeanLength);
        _stream?.Flush();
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
}
