using System;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Keys;
using GodotRL.NN.Graphs;
using GodotRL.NN.Layers;
using GodotRL.Observations;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.Data;

/// <summary>
/// Running per-value mean and population variance in double (Chan et al.'s parallel merge), mergeable across
/// processes. Starts at mean 0, variance 1 with a pseudo-count of <see cref="InitialCount"/>, so the first update
/// is well defined.
/// </summary>
public sealed class RunningMeanStd : IStateful, ISyncedStatistic
{
    public const double InitialCount = 1e-4;

    readonly double[] _mean, _variance;
    readonly double[] _batchMean, _batchVariance;
    readonly double[] _deltaMean, _deltaVariance;
    double _deltaCount;

    public RunningMeanStd(int size)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        _mean = new double[size];
        _variance = new double[size];
        _batchMean = new double[size];
        _batchVariance = new double[size];
        _deltaMean = new double[size];
        _deltaVariance = new double[size];
        Array.Fill(_variance, 1.0);
        Count = InitialCount;
    }

    public int Size => _mean.Length;
    public double Count { get; private set; }
    public ReadOnlySpan<double> Mean => _mean;
    public ReadOnlySpan<double> Variance => _variance;

    /// <summary>Adds <paramref name="count"/> rows of <see cref="Size"/> values.</summary>
    public void Update(ReadOnlySpan<float> rows, int count)
    {
        if (count <= 0) return;
        if (rows.Length < count * Size) throw new ArgumentException($"{count} rows need {count * Size} values; got {rows.Length}.", nameof(rows));
        Array.Clear(_batchMean);
        Array.Clear(_batchVariance);
        for (int r = 0; r < count; r++)
            for (int i = 0; i < Size; i++) _batchMean[i] += rows[r * Size + i];
        for (int i = 0; i < Size; i++) _batchMean[i] /= count;
        for (int r = 0; r < count; r++)
            for (int i = 0; i < Size; i++)
            {
                double d = rows[r * Size + i] - _batchMean[i];
                _batchVariance[i] += d * d;
            }
        for (int i = 0; i < Size; i++) _batchVariance[i] /= count;
        Count = Merge(_mean, _variance, Count, _batchMean, _batchVariance, count);
        _deltaCount = Merge(_deltaMean, _deltaVariance, _deltaCount, _batchMean, _batchVariance, count);
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Double("count", Count);
        w.Doubles("mean", _mean);
        w.Doubles("variance", _variance);
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (!Read(r, _mean, _variance, out double count)) return;
        Count = count;
        ForgetDelta();
    }

    /// <summary>The statistics of the rows added since the last call (or load), then forgets them.</summary>
    public void WriteDelta(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Double("count", _deltaCount);
        w.Doubles("mean", _deltaMean);
        w.Doubles("variance", _deltaVariance);
        ForgetDelta();
    }

    public void MergeDelta(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (!Read(r, _batchMean, _batchVariance, out double count)) return;
        Count = Merge(_mean, _variance, Count, _batchMean, _batchVariance, count);
    }

    /// <summary>Merges another population into (<paramref name="mean"/>, <paramref name="variance"/>, <paramref name="count"/>); returns the new count.</summary>
    static double Merge(double[] mean, double[] variance, double count, double[] otherMean, double[] otherVariance, double otherCount)
    {
        if (otherCount <= 0) return count;
        double total = count + otherCount;
        for (int i = 0; i < mean.Length; i++)
        {
            double delta = otherMean[i] - mean[i];
            double m2 = variance[i] * count + otherVariance[i] * otherCount + delta * delta * count * otherCount / total;
            mean[i] += delta * otherCount / total;
            variance[i] = m2 / total;
        }
        return total;
    }

    bool Read(StateReader r, double[] mean, double[] variance, out double count)
    {
        count = r.Double("count");
        var savedMean = r.Doubles("mean");
        var savedVariance = r.Doubles("variance");
        if (savedMean.Length != Size || savedVariance.Length != Size)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, "mean", $"{savedMean.Length} values are saved; the statistics hold {Size}.");
            return false;
        }
        savedMean.CopyTo(mean);
        savedVariance.CopyTo(variance);
        return true;
    }

    void ForgetDelta()
    {
        _deltaCount = 0;
        Array.Clear(_deltaMean);
        Array.Clear(_deltaVariance);
    }
}

/// <summary>Which values share statistics. <see cref="PerChannel"/> is a seam for tensor inputs; it is refused for now.</summary>
public enum NormalizeScope : byte { PerValue, PerChannel }

/// <summary>
/// <c>clamp((x - mean) · invStd, -clip, clip)</c> in float, the exported nodes' exact arithmetic. Statistics
/// update on decision observations only, never on final observations.
/// </summary>
public sealed class ObservationNormalizer : ObservationTransform, IStateful, ISyncedStatistic
{
    public static readonly DiagnosticCode ScopeUnsupported = new("data.normalize_scope");

    RunningMeanStd? _statistics;
    float[] _mean = [];
    float[] _invStd = [];
    bool _stale = true;

    public ObservationNormalizer(float clip = 10f) => Clip = clip;

    public float Clip { get; }
    public double Epsilon { get; init; } = 1e-8;
    public NormalizeScope Scope { get; init; } = NormalizeScope.PerValue;
    public RunningMeanStd Statistics => _statistics ?? throw new InvalidOperationException("The normalizer is not set up yet.");

    public override void Setup(TransformSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (Scope != NormalizeScope.PerValue)
            throw DiagnosticException.Of(ScopeUnsupported, "scope", "Per-channel normalization is not supported yet; use PerValue.");
        int size = setup.Observation.TotalSize;
        _statistics = new RunningMeanStd(size);
        _mean = new float[size];
        _invStd = new float[size];
        _stale = true;
    }

    public override void Observe(StepTable decisions, StepColumn<float> column)
    {
        ArgumentNullException.ThrowIfNull(decisions);
        var values = decisions.Column(column);
        if (ReferenceEquals(column, Std.Columns.Observation))
        {
            Statistics.Update(values, decisions.Count);
            _stale = true;
        }
        Apply(values);
    }

    public override GraphFragment ExportObservation(ObservationSpec spec, ObservationKey input)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(input);
        Refresh();
        int offset = spec.OffsetOf(input), size = spec.ShapeOf(input).Size;
        string id = input == ObservationKey.Vector ? "norm" : "norm_" + input.Name;
        var mean = Node(id + "_mean", new ConstantSettings(size));
        var invStd = Node(id + "_inv_std", new ConstantSettings(size));
        GraphNode[] nodes =
        [
            mean,
            Node(id + "_sub", new BinarySettings(Ops.Sub), input.Name, mean.Id),
            invStd,
            Node(id + "_mul", new BinarySettings(Ops.Mul), id + "_sub", invStd.Id),
            Node(id, new MapSettings(Ops.Clamp, -Clip, Clip), id + "_mul"),
        ];
        return new GraphFragment(nodes, id,
        [
            new(mean, ConstantLayer.FixedValue, _mean.AsSpan(offset, size).ToArray()),
            new(invStd, ConstantLayer.FixedValue, _invStd.AsSpan(offset, size).ToArray()),
        ]);
    }

    static GraphNode Node(string id, LayerSettings settings, params string[] inputs) => new(id, LayerOf(settings), settings, inputs);

    /// <summary>The layer type that takes <paramref name="settings"/>.</summary>
    static LayerType LayerOf(LayerSettings settings) =>
        Catalog<LayerType>.All.FirstOrDefault(type => type.SettingsType == settings.GetType())
        ?? throw new InvalidOperationException($"No layer type takes {settings.GetType().Name}.");

    /// <summary>A normalized copy of raw observations [rows, size].</summary>
    public Tensor Normalize(Tensor observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        var normalized = observations.Detach().Copy();
        using var write = normalized.OpenWrite();
        Apply(write.Values);
        return normalized;
    }

    public void Save(StateWriter w) => Statistics.Save(w);

    public void Load(StateReader r)
    {
        Statistics.Load(r);
        _stale = true;
    }

    public void WriteDelta(StateWriter w) => Statistics.WriteDelta(w);

    public void MergeDelta(StateReader r)
    {
        Statistics.MergeDelta(r);
        _stale = true;
    }

    void Apply(Span<float> values)
    {
        Refresh();
        int size = _mean.Length;
        for (int k = 0; k < values.Length; k++)
        {
            int i = k % size;
            values[k] = Math.Clamp((values[k] - _mean[i]) * _invStd[i], -Clip, Clip);
        }
    }

    void Refresh()
    {
        if (!_stale) return;
        var statistics = Statistics;
        for (int i = 0; i < _mean.Length; i++)
        {
            _mean[i] = (float)statistics.Mean[i];
            _invStd[i] = (float)(1.0 / Math.Sqrt(statistics.Variance[i] + Epsilon));
        }
        _stale = false;
    }
}
