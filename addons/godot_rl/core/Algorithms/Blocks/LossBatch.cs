using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.Policies;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// The lazy typed view of one minibatch. Reused; cleared per minibatch. Heads come from one cached forward
/// pass over the stored observations (and stored actions for critics that read them); a loss that needs the
/// network at other inputs (SAC's actor at freshly sampled actions) calls
/// <c>Policy.Forward(new PolicyInput(observations, sampled), ForwardContext.Updating())</c> itself.
/// <para>Over a plan with a <see cref="Data.SequencePlan"/> (a policy with memory), that forward runs step by step along
/// each sequence from the stored <c>Std.Columns.State</c> of its first row, resetting where <c>MemoryReset</c> is 1.
/// Padded slots are dropped after the unroll, so every tensor the batch returns (columns, heads, values,
/// <see cref="Weights"/>) and <see cref="SourceRows"/> hold real rows only, and a term's mean needs no mask.</para>
/// <para>A one-value column comes as [rows]; a wider one as [rows, width]. Heads keep the policy's shape.</para>
/// </summary>
public sealed class LossBatch
{
    public static readonly DiagnosticCode UnknownValue = new("algorithm.unknown_loss_value", Severity.Error,
        "A loss term reads a loss value no part provides.",
        "Provide the value in the algorithm's setup, or remove the term (in code that extends GodotRL).");

    readonly AlgorithmHost _host;
    readonly Tensor?[] _matrices;
    readonly Tensor?[] _columns;
    readonly List<LossValue> _valueKeys = new();
    readonly List<Func<LossBatch, Tensor>?> _valueComputes = new();
    readonly List<Tensor?> _values = new();
    StepTable? _steps;
    int[] _sourceRows = [];
    int[] _slotRows = [];
    float[] _weightValues = [];
    bool _hasWeights;
    SequencePlan? _sequences;
    PolicyOutput? _output;
    Tensor?[]? _sequenceHeads;
    readonly Tensor?[] _unrolledHeads;
    readonly Tensor[][] _stepOutputs;
    readonly bool[] _computed;
    int[] _sequenceRows = [];
    IDistribution? _distribution;
    Tensor? _weights;

    internal LossBatch(AlgorithmHost host)
    {
        _host = host;
        _matrices = new Tensor?[host.Steps.Columns.Count];
        _columns = new Tensor?[host.Steps.Columns.Count];
        int heads = host.Policy.Heads.Count;
        _unrolledHeads = new Tensor?[heads];
        _stepOutputs = new Tensor[heads][];
        Array.Fill(_stepOutputs, []);
        _computed = new bool[heads];
        foreach (var builtin in (ReadOnlySpan<LossValue>)[LossValues.LogProb, LossValues.Entropy, LossValues.LogRatio,
                                                          LossValues.Ratio, LossValues.StandardizedAdvantage, LossValues.Continues])
            AddValue(builtin, null);
        foreach (var (value, compute) in host.Provided) AddValue(value, compute);
    }

    public int Rows { get; private set; }

    /// <summary>The store rows this batch was gathered from, in batch order (prioritized replay feeds TD errors back by them).</summary>
    public ReadOnlySpan<int> SourceRows => _sourceRows.AsSpan(0, Rows);

    /// <summary>Importance weights [rows] from the sampler's plan; null when the plan has none.</summary>
    public Tensor? Weights => _hasWeights ? _weights ??= Vector(_weightValues) : null;

    /// <summary>The stored value of a whole-number column of this batch's row <paramref name="row"/>.</summary>
    public int At(StepColumn<int> column, int row) => Steps.At(column, SourceRows[row]);

    public Tensor Get(StepColumn<float> column)
    {
        ArgumentNullException.ThrowIfNull(column);
        int c = Steps.Spec.RequireIndex(column);
        if (_columns[c] is { } cached) return cached;
        var matrix = Matrix(column);
        return _columns[c] = Steps.Spec.WidthAt(c) == 1 ? matrix.Reshape(Rows) : matrix;
    }

    /// <summary>The first head read runs one forward pass (Updating); every head comes from it.</summary>
    public Tensor Get(Head head)
    {
        ArgumentNullException.ThrowIfNull(head);
        if (_sequences is null) return (_output ??= Forward())[head];
        _sequenceHeads ??= UnrollSequences();
        for (int h = 0; h < _host.Policy.Heads.Count; h++)
            if (_host.Policy.Heads[h].Equals(head) && _sequenceHeads[h] is { } value) return value;
        throw new ArgumentException($"This forward pass computed no '{head.Name}' head.", nameof(head));
    }

    public Tensor Get(LossValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int slot = SlotOf(value);
        return _values[slot] ??= Compute(value, _valueComputes[slot]);
    }

    /// <summary>The policy head's distribution under the stored masks and temperatures.</summary>
    public IDistribution Distribution =>
        _distribution ??= new ActionDistribution(_host.Layout, Get(Std.Heads.Policy),
                                                 new HeadInputs(StepMasks.Of(Steps, SourceRows, _host.Layout, _host.Device),
                                                                StepTemperatures.Of(Steps, SourceRows, _host.Device)));

    public T Value<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => _host.Knobs.Get(knob).Value;

    /// <summary>Computes <paramref name="value"/> now and keeps it, without gradient, for the rest of the batch.</summary>
    public Tensor Pin(LossValue value)
    {
        var pinned = Get(value).Detach();
        _values[SlotOf(value)] = pinned;
        return pinned;
    }

    StepTable Steps => _steps ?? throw new InvalidOperationException("This loss batch holds no rows yet.");

    /// <summary>Points the batch at <paramref name="plan"/>'s rows of <paramref name="steps"/> and forgets the last batch.</summary>
    internal void Reset(StepTable steps, in BatchPlan plan)
    {
        _steps = steps;
        Array.Clear(_matrices);
        Array.Clear(_columns);
        for (int i = 0; i < _values.Count; i++) _values[i] = null;
        _output = null;
        _sequenceHeads = null;
        _distribution = null;
        _weights = null;
        _sequences = plan.Sequences;
        _hasWeights = plan.HasWeights;
        var rows = plan.Rows;
        Grow(ref _sourceRows, rows.Length);
        Grow(ref _slotRows, rows.Length);
        if (_hasWeights && _weightValues.Length < rows.Length) _weightValues = new float[rows.Length];
        rows.CopyTo(_slotRows);
        if (_sequences is not { } sequences)
        {
            rows.CopyTo(_sourceRows);
            if (_hasWeights) plan.Weights.CopyTo(_weightValues);
            Rows = rows.Length;
            return;
        }
        var realLengths = sequences.RealLengths.Span;
        int real = 0;
        for (int s = 0; s < sequences.Count; s++)
            for (int t = 0; t < realLengths[s]; t++)
            {
                int slot = s * sequences.Length + t;
                _sourceRows[real] = rows[slot];
                if (_hasWeights) _weightValues[real] = plan.Weights[slot];
                real++;
            }
        Rows = real;
    }

    PolicyOutput Forward() =>
        _host.Policy.Forward(new PolicyInput(Matrix(Std.Columns.Observation)), ForwardContext.Updating());

    /// <summary>
    /// The policy run slot by slot along every sequence, each head's outputs joined sequence-major, padding dropped.
    /// Its buffers are fields reused from minibatch to minibatch; the kept index array (<c>TakeRows</c>) comes from
    /// the arena.
    /// </summary>
    Tensor?[] UnrollSequences()
    {
        var sequences = _sequences!;
        int count = sequences.Count, length = sequences.Length;
        var heads = _host.Policy.Heads;
        for (int h = 0; h < heads.Count; h++)
            if (_stepOutputs[h].Length != length) _stepOutputs[h] = new Tensor[length];
        Array.Clear(_computed);
        Array.Clear(_unrolledHeads);
        Grow(ref _sequenceRows, count);
        var slotRows = _sequenceRows.AsSpan(0, count);
        for (int s = 0; s < count; s++) slotRows[s] = _slotRows[s * length];
        var state = Gathered(Std.Columns.State, slotRows);
        for (int t = 0; t < length; t++)
        {
            for (int s = 0; s < count; s++) slotRows[s] = _slotRows[s * length + t];
            var output = _host.Policy.Forward(new PolicyInput(Gathered(Std.Columns.Observation, slotRows), State: state,
                                                              EpisodeStart: Flags(Std.Columns.MemoryReset, slotRows)),
                                              ForwardContext.Updating());
            for (int h = 0; h < heads.Count; h++)
                if (_computed[h] = output.Has(heads[h])) _stepOutputs[h][t] = output[heads[h]];
            state = output.State ?? state;
        }
        var realSlots = TensorArena.Current is { } arena ? arena.RentIndices(Rows) : new int[Rows];
        var realLengths = sequences.RealLengths.Span;
        for (int s = 0, k = 0; s < count; s++)
            for (int t = 0; t < realLengths[s]; t++) realSlots[k++] = s * length + t;
        for (int h = 0; h < heads.Count; h++)
        {
            if (!_computed[h]) continue;
            int width = _stepOutputs[h][0].SizeOf(-1);
            _unrolledHeads[h] = Tensor.Concat(_stepOutputs[h]).Reshape(count * length, width).TakeRows(realSlots);
        }
        return _unrolledHeads;
    }

    Tensor Compute(LossValue value, Func<LossBatch, Tensor>? provided)
    {
        if (provided is not null) return provided(this);
        if (ReferenceEquals(value, LossValues.LogProb)) return Distribution.LogProb(Matrix(Std.Columns.Action));
        if (ReferenceEquals(value, LossValues.Entropy)) return Distribution.Entropy();
        if (ReferenceEquals(value, LossValues.LogRatio)) return Get(LossValues.LogProb) - Get(Std.Columns.LogProb);
        if (ReferenceEquals(value, LossValues.Ratio)) return Get(LossValues.LogRatio).Exp();
        if (ReferenceEquals(value, LossValues.StandardizedAdvantage)) return StandardizedAdvantages();
        if (ReferenceEquals(value, LossValues.Continues)) return Continues();
        return value.Compute?.Invoke(this)
               ?? throw DiagnosticException.Of(UnknownValue, value.Name, $"No part provides the loss value '{value.Name}'.");
    }

    int SlotOf(LossValue value)
    {
        for (int i = 0; i < _valueKeys.Count; i++)
            if (ReferenceEquals(_valueKeys[i], value)) return i;
        for (int i = 0; i < _valueKeys.Count; i++)
            if (_valueKeys[i].Equals(value)) return i;
        AddValue(value, null);
        return _valueKeys.Count - 1;
    }

    void AddValue(LossValue value, Func<LossBatch, Tensor>? compute)
    {
        _valueKeys.Add(value);
        _valueComputes.Add(compute);
        _values.Add(null);
    }

    /// <summary>Per minibatch <c>(a - mean) / (std + 1e-8)</c> with the population std; a one-row batch keeps its advantage.</summary>
    Tensor StandardizedAdvantages()
    {
        var advantages = Tensor.Zeros(_host.Device, Rows);
        using var write = advantages.OpenWrite();
        var values = write.Values;
        for (int i = 0; i < Rows; i++) values[i] = Steps.At(Std.Columns.Advantage, _sourceRows[i]);
        if (Rows > 1) Standardize(values);
        return advantages;
    }

    /// <summary>The arithmetic of a float average (double sum, rounded to float) and a double sum of squared deviations.</summary>
    internal static void Standardize(Span<float> values)
    {
        int m = values.Length;
        double mean = FloatAverage.Mean(values), squares = 0;
        foreach (float a in values) squares += (a - mean) * (a - mean);
        float std = (float)Math.Sqrt(squares / m) + 1e-8f;
        for (int i = 0; i < m; i++) values[i] = (float)((values[i] - mean) / std);
    }

    Tensor Continues()
    {
        var continues = Tensor.Zeros(_host.Device, Rows);
        using var write = continues.OpenWrite();
        for (int i = 0; i < Rows; i++)
            write.Values[i] = Steps.At(Std.Columns.Outcome, _sourceRows[i]) == StepOutcome.Terminated ? 0f : 1f;
        return continues;
    }

    /// <summary>[rows, width] of a float column, cached for the batch.</summary>
    Tensor Matrix(StepColumn<float> column)
    {
        int c = Steps.Spec.RequireIndex(column);
        return _matrices[c] ??= Gathered(column, _sourceRows.AsSpan(0, Rows));
    }

    Tensor Gathered(StepColumn<float> column, ReadOnlySpan<int> rows)
    {
        int width = Steps.Spec.WidthOf(column);
        var tensor = Tensor.Zeros(_host.Device, rows.Length, width);
        using var write = tensor.OpenWrite();
        for (int i = 0; i < rows.Length; i++) Steps.Row(column, rows[i]).CopyTo(write.Values.Slice(i * width, width));
        return tensor;
    }

    Tensor Flags(StepColumn<byte> column, ReadOnlySpan<int> rows)
    {
        var flags = Tensor.Zeros(_host.Device, rows.Length);
        if (!Steps.Spec.Has(column)) return flags;
        using var write = flags.OpenWrite();
        for (int i = 0; i < rows.Length; i++) write.Values[i] = Steps.At(column, rows[i]);
        return flags;
    }

    Tensor Vector(ReadOnlySpan<float> values)
    {
        var tensor = Tensor.Zeros(_host.Device, Rows);
        using var write = tensor.OpenWrite();
        values[..Rows].CopyTo(write.Values);
        return tensor;
    }

    static void Grow(ref int[] buffer, int size)
    {
        if (buffer.Length < size) buffer = new int[Math.Max(size, buffer.Length * 2)];
    }
}
