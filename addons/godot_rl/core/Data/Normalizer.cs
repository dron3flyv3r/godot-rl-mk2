using System;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.Models.Starting;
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

    readonly double[] _mean, _variance, _count;
    readonly double[] _batchMean, _batchVariance;
    readonly double[] _deltaMean, _deltaVariance;
    double _deltaCount;

    public RunningMeanStd(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        _mean = new double[size];
        _variance = new double[size];
        _count = new double[size];
        _batchMean = new double[size];
        _batchVariance = new double[size];
        _deltaMean = new double[size];
        _deltaVariance = new double[size];
        Array.Fill(_variance, 1.0);
        Array.Fill(_count, InitialCount);
    }

    public int Size => _mean.Length;
    /// <summary>How many rows each value's statistics stand for; they differ when some were carried over (<see cref="Carry"/>).</summary>
    public ReadOnlySpan<double> Counts => _count;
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
        Merge(_batchMean, _batchVariance, count);
        for (int i = 0; i < Size; i++) Merge(ref _deltaMean[i], ref _deltaVariance[i], _deltaCount, _batchMean[i], _batchVariance[i], count);
        _deltaCount += count;
    }

    /// <summary>Gives one value statistics from elsewhere, as if they came from <paramref name="count"/> rows.</summary>
    public void Carry(int index, double mean, double variance, double count)
    {
        (_mean[index], _variance[index], _count[index]) = (mean, variance, count);
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Doubles("counts", _count);
        w.Doubles("mean", _mean);
        w.Doubles("variance", _variance);
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (!Read(r, _mean, _variance)) return;
        if (!r.Has("counts")) Array.Fill(_count, r.Double("count"));
        else if (r.Doubles("counts") is { } counts && counts.Length == Size) counts.CopyTo(_count);
        else r.Diagnostics.Error(StateReader.SizeMismatch, "counts", $"The saved counts are not one per value ({Size}).");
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
        if (Read(r, _batchMean, _batchVariance)) Merge(_batchMean, _batchVariance, r.Double("count"));
    }

    /// <summary>Merges another population, every value of <paramref name="otherCount"/> rows, into these statistics.</summary>
    void Merge(double[] otherMean, double[] otherVariance, double otherCount)
    {
        if (otherCount <= 0) return;
        for (int i = 0; i < _mean.Length; i++)
        {
            Merge(ref _mean[i], ref _variance[i], _count[i], otherMean[i], otherVariance[i], otherCount);
            _count[i] += otherCount;
        }
    }

    static void Merge(ref double mean, ref double variance, double count, double otherMean, double otherVariance, double otherCount)
    {
        double total = count + otherCount;
        double delta = otherMean - mean;
        double m2 = variance * count + otherVariance * otherCount + delta * delta * count * otherCount / total;
        mean += delta * otherCount / total;
        variance = m2 / total;
    }

    bool Read(StateReader r, double[] mean, double[] variance)
    {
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
/// update on decision observations only, never on final observations. Images are on a fixed scale already and stay as they
/// are: the statistics, a run's exported nodes and what a model hands on leave them out.
/// </summary>
public sealed class ObservationNormalizer : ObservationTransform, IStateful, ISyncedStatistic
{
    public static readonly DiagnosticCode ScopeUnsupported = new("data.normalize_scope", Severity.Error,
        "The observation normalizer was set to a scope that is not supported yet.",
        "Set the normalizer's scope to PerValue.");

    /// <summary>The rows a model's statistics count for: enough that they drift slower than the policy learns.</summary>
    public const double CarriedCount = 1_000_000;
    /// <summary>Below this a value stood still: only what is left of the first variance of 1.</summary>
    const double ConstantVariance = 1e-5;

    RunningMeanStd? _statistics;
    ScaledValues? _scaled;
    float[] _observed = [];
    float[] _mean = [];
    float[] _invStd = [];
    bool _stale = true;

    public ObservationNormalizer(float clip = 10f) => Clip = clip;

    public float Clip { get; }
    public double Epsilon { get; init; } = 1e-8;
    public NormalizeScope Scope { get; init; } = NormalizeScope.PerValue;
    /// <summary>One entry per scaled value: every value of the observation but the images'.</summary>
    public RunningMeanStd Statistics => _statistics ?? throw NotSetUp();
    ScaledValues Scaled => _scaled ?? throw NotSetUp();

    static InvalidOperationException NotSetUp() => new("The normalizer is not set up yet.");

    public override void Setup(TransformSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (Scope != NormalizeScope.PerValue)
            throw DiagnosticException.Of(ScopeUnsupported, "scope", "Per-channel normalization is not supported yet; use PerValue.");
        _scaled = new ScaledValues(setup.Observation);
        int size = _scaled.Count;
        _statistics = new RunningMeanStd(size);
        _mean = new float[size];
        _invStd = new float[size];
        _stale = true;
    }

    public override bool KeepsImages => true;

    public override void Observe(StepTable decisions, StepColumn<float> column)
    {
        ArgumentNullException.ThrowIfNull(decisions);
        var values = decisions.Column(column);
        if (ReferenceEquals(column, Std.Columns.Observation))
        {
            Statistics.Update(ScaledOnly(values, decisions.Count), decisions.Count);
            _stale = true;
        }
        Apply(values);
    }

    public override GraphFragment ExportObservation(ObservationSpec spec, ObservationKey input)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsImage) return GraphFragment.Unchanged(input);
        Refresh();
        int offset = Scaled.PlaceOf(spec.OffsetOf(input))!.Value, size = spec.ShapeOf(input).Size;
        string id = NodeId(input);
        var mean = Node(id + Nodes.MeanSuffix, new ConstantSettings(size));
        var invStd = Node(id + InvStdSuffix, new ConstantSettings(size));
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

    /// <summary>How a graph's nodes of a normalizer are named, so that a reader of a model finds them.</summary>
    [GdMirror("res://addons/godot_rl/runtime/inference/rl_model_header.gd", Member = "RLNormalizerNodes")]
    public static class Nodes
    {
        public const string Prefix = "norm", MeanSuffix = "_mean", Op = "constant";
    }

    const string InvStdSuffix = "_inv_std";

    static string NodeId(ObservationKey input) => input == ObservationKey.Vector ? Nodes.Prefix : $"{Nodes.Prefix}_{NetworkGraph.IdFor(input.Name)}";

    /// <summary>Whether a model with this graph brings its observations to one scale before its first layer.</summary>
    internal static bool IsPartOf(NetworkGraph graph) => graph.Nodes.Any(node =>
        node.Settings is ConstantSettings && node.Id.StartsWith(Nodes.Prefix, StringComparison.Ordinal) && node.Id.EndsWith(Nodes.MeanSuffix, StringComparison.Ordinal));

    /// <summary>
    /// The statistics of the observations the model knows, as of <see cref="CarriedCount"/> rows (a model file does not say how
    /// many there were); a new observation starts with none and finds its own scale within an update.
    /// </summary>
    public override bool StartFrom(StartScaling model)
    {
        ArgumentNullException.ThrowIfNull(model);
        foreach (var input in model.SavedInputs)
        {
            if (input.IsImage) continue;
            string id = NodeId(input);
            if (model.Take(id)?.Settings is not MapSettings { Low: var low, High: var high } || low != -Clip || high != Clip) return false;
            var mean = model.TakeValues(id + Nodes.MeanSuffix);
            var invStd = model.TakeValues(id + InvStdSuffix);
            if (mean.IsEmpty || invStd.IsEmpty || model.Take(id + "_sub") is null || model.Take(id + "_mul") is null) return false;
            for (int i = 0; i < mean.Length; i++)
            {
                if (model.TodayOf(input, i) is not { } value) continue;
                if (Scaled.PlaceOf(value) is not { } place) return false;
                double variance = Math.Max(0.0, 1.0 / ((double)invStd[i] * invStd[i]) - Epsilon);
                Statistics.Carry(place, mean[i], variance, CountOf(variance));
            }
        }
        _stale = true;
        return true;
    }

    /// <summary>Turns one row of scaled observations into the raw ones <paramref name="model"/> scales to them; as they are without scaling.</summary>
    internal static void ToRaw(ModelFile model, Span<float> scaled)
    {
        var spec = model.Header.Observations;
        foreach (var input in spec.Inputs)
        {
            var mean = model.ConstantOf(NodeId(input) + Nodes.MeanSuffix);
            var invStd = model.ConstantOf(NodeId(input) + InvStdSuffix);
            int offset = spec.OffsetOf(input);
            for (int i = 0; i < mean.Length; i++) scaled[offset + i] = mean[i] + scaled[offset + i] / invStd[i];
        }
    }

    /// <summary>A value that never changed in the model's run says nothing of its scale: it finds one as a new observation does.</summary>
    static double CountOf(double variance) => variance < ConstantVariance ? RunningMeanStd.InitialCount : CarriedCount;

    static GraphNode Node(string id, LayerSettings settings, params string[] inputs) => new(id, LayerType.Of(settings), settings, inputs);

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
        int width = Scaled.Width;
        for (int row = 0; row < values.Length; row += width)
        {
            int place = 0;
            foreach (var range in Scaled.Ranges)
            {
                var part = values.Slice(row + range.Start, range.Count);
                for (int i = 0; i < part.Length; i++, place++)
                    part[i] = Math.Clamp((part[i] - _mean[place]) * _invStd[place], -Clip, Clip);
            }
        }
    }

    /// <summary>The scaled values of every row; the rows themselves when that is all of them.</summary>
    ReadOnlySpan<float> ScaledOnly(ReadOnlySpan<float> values, int rows)
    {
        var scaled = Scaled;
        if (scaled.Count == scaled.Width) return values;
        if (_observed.Length < rows * scaled.Count) _observed = new float[Math.Max(rows * scaled.Count, 2 * _observed.Length)];
        for (int row = 0; row < rows; row++)
            scaled.Gather(values.Slice(row * scaled.Width, scaled.Width), _observed.AsSpan(row * scaled.Count));
        return _observed.AsSpan(0, rows * scaled.Count);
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
