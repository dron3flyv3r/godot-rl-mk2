using System;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>
/// Game metrics recorded between updates (<c>RL.record</c>), each tagged with the table version of the
/// recording agent's draw. Serializable, so workers ship them to the learner. Reuses its arrays: recording
/// allocates nothing once they are large enough.
/// </summary>
public sealed class GameMetrics
{
    Metric[] _metrics = new Metric[32];
    float[] _values = new float[32];
    TableVersion[] _versions = new TableVersion[32];

    public int Count { get; private set; }

    public (Metric Metric, float Value, TableVersion Version) this[int index] =>
        (uint)index < (uint)Count ? (_metrics[index], _values[index], _versions[index]) : throw new ArgumentOutOfRangeException(nameof(index));

    public void Record(Metric metric, float value, TableVersion version)
    {
        ArgumentNullException.ThrowIfNull(metric);
        if (Count == _metrics.Length) Grow();
        _metrics[Count] = metric;
        _values[Count] = value;
        _versions[Count] = version;
        Count++;
    }

    /// <summary>Each record into <paramref name="frame"/>, which combines a metric's values by its <see cref="Reduce"/>.</summary>
    public void ReduceInto(MetricFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        for (int i = 0; i < Count; i++) frame.Record(_metrics[i], _values[i]);
    }

    public void Clear()
    {
        Array.Clear(_metrics, 0, Count);
        Count = 0;
    }

    /// <summary>
    /// Records as (metric name, reduce, format, label, value, table version); names resolve through
    /// <c>KeyIndex.ResolveMetric</c> on read, with their metadata (an undeclared game metric keeps its reduce and format).
    /// </summary>
    public void Write(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        var names = new string[Count];
        var labels = new string[Count];
        var reduces = new int[Count];
        var formats = new int[Count];
        var versions = new int[Count];
        for (int i = 0; i < Count; i++)
        {
            var metric = _metrics[i];
            (names[i], labels[i], reduces[i], formats[i]) = (metric.Name, metric.Label, (int)metric.Reduce, (int)metric.Format);
            versions[i] = _versions[i].ToWire();
        }
        w.Text("names", string.Join('\n', names));
        w.Text("labels", string.Join('\n', labels));
        w.Ints("reduces", reduces);
        w.Ints("formats", formats);
        w.Floats("values", _values.AsSpan(0, Count));
        w.Ints("versions", versions);
    }

    /// <summary>Adds the records in <paramref name="r"/> to this set.</summary>
    public void Read(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        string names = r.Text("names");
        var values = r.Floats("values");
        var versions = r.Ints("versions");
        if (values.Length != versions.Length)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, "values", $"{values.Length} values and {versions.Length} versions are saved.");
            return;
        }
        if (values.Length == 0) return;
        var split = names.Split('\n');
        var labels = r.Text("labels").Split('\n');
        var reduces = r.Ints("reduces");
        var formats = r.Ints("formats");
        if (labels.Length != split.Length || reduces.Length != values.Length || formats.Length != values.Length)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, "reduces", $"{values.Length} values and {reduces.Length} reduces are saved.");
            return;
        }
        for (int i = 0; i < values.Length && i < split.Length; i++)
        {
            var metric = KeyIndex.ResolveMetric(split[i], MetricGroup.Game, (Reduce)reduces[i], (MetricFormat)formats[i], labels[i]);
            Record(metric, values[i], TableVersion.FromWire(versions[i]));
        }
    }

    void Grow()
    {
        int size = _metrics.Length * 2;
        Array.Resize(ref _metrics, size);
        Array.Resize(ref _values, size);
        Array.Resize(ref _versions, size);
    }
}
