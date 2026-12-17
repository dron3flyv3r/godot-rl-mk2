using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Data;

/// <summary>One epoch of row batches (a Fisher-Yates shuffle, carried over between epochs); the last may be short.</summary>
public sealed class ShuffleSampler(int batchSize, bool shuffle = true) : ISampler<ExperienceStore>, IStateful
{
    int[] _order = [];
    int _ordered;

    public int BatchSize { get; } = batchSize >= 1 ? batchSize : throw new ArgumentOutOfRangeException(nameof(batchSize));
    public bool Shuffle { get; } = shuffle;

    /// <summary>Every row in store order, as one batch (A2C's whole rollout).</summary>
    public static ShuffleSampler Whole() => new(int.MaxValue, shuffle: false);

    /// <summary>The permutation continues from the last epoch while the store holds as many rows; it restarts in order otherwise.</summary>
    public IEnumerable<BatchPlan> Batches(ExperienceStore store, Rng rng)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(rng);
        int count = checked((int)store.Count);
        if (count != _ordered) StartOrder(count);
        if (Shuffle) rng.Shuffle(_order.AsSpan(0, count));
        return Epoch(count);
    }

    IEnumerable<BatchPlan> Epoch(int count)
    {
        for (int start = 0; start < count; start += BatchSize)
            yield return new BatchPlan(_order.AsMemory(start, Math.Min(BatchSize, count - start)));
    }

    void StartOrder(int count)
    {
        if (_order.Length < count) _order = new int[count];
        for (int i = 0; i < count; i++) _order[i] = i;
        _ordered = count;
    }

    /// <summary>The permutation the next epoch continues from.</summary>
    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Ints("order", _order.AsSpan(0, _ordered));
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var order = r.Ints("order");
        if (_order.Length < order.Length) _order = new int[order.Length];
        order.CopyTo(_order);
        _ordered = order.Length;
    }
}

/// <summary>
/// Whole sequences for policies with memory: rows grouped by (<c>Std.Columns.Source</c>, <c>Std.Columns.Agent</c>) in
/// store order, cut at episode starts (<c>MemoryReset</c>) and every <see cref="Length"/> rows, shuffled,
/// <see cref="PerBatch"/> sequences per <see cref="BatchPlan"/> (with a <see cref="SequencePlan"/>). Works for a
/// policy without memory too; <c>perBatch = int.MaxValue</c> yields every sequence in one batch (A2C).
/// </summary>
public sealed class SequenceSampler(int length, int perBatch) : ISampler<ExperienceStore>
{
    public static readonly DiagnosticCode FewSequencesPerBatch = new("data.few_sequences_per_batch", Severity.Warning,
        "A minibatch holds too few sequences for steady learning with memory.",
        "Use shorter sequences or larger batches in the algorithm settings.");

    readonly Dictionary<long, int> _groupOf = new();
    int[] _group = [];
    int[] _groupStart = [];
    int[] _grouped = [];
    int[] _sequenceStart = [];
    int[] _sequenceLength = [];
    int[] _order = [];
    int[] _rows = [];
    int[] _realLengths = [];

    public int Length { get; } = length >= 1 ? length : throw new ArgumentOutOfRangeException(nameof(length));
    public int PerBatch { get; } = perBatch >= 1 ? perBatch : throw new ArgumentOutOfRangeException(nameof(perBatch));

    public IEnumerable<BatchPlan> Batches(ExperienceStore store, Rng rng)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(rng);
        int sequences = Cut(store.Steps, checked((int)store.Count));
        for (int i = 0; i < sequences; i++) _order[i] = i;
        rng.Shuffle(_order.AsSpan(0, sequences));
        return Epoch(sequences);
    }

    /// <summary>Warns when a batch would hold fewer than two sequences.</summary>
    public void Check(int stepsPerUpdate, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        int perBatch = Math.Min(PerBatch, Math.Max(1, stepsPerUpdate / Length));
        if (perBatch < 2)
            diagnostics.Warn(FewSequencesPerBatch, "sequence_length",
                $"A minibatch holds {perBatch} sequence of {Length} steps; the gradient comes from too few stretches of play to be steady. " +
                "Use shorter sequences or larger batches.");
    }

    IEnumerable<BatchPlan> Epoch(int sequences)
    {
        for (int first = 0; first < sequences; first += PerBatch)
        {
            int count = (int)Math.Min(PerBatch, (long)sequences - first);
            Grow(ref _rows, count * Length);
            Grow(ref _realLengths, count);
            for (int s = 0; s < count; s++)
            {
                int sequence = _order[first + s];
                int start = _sequenceStart[sequence], real = _sequenceLength[sequence];
                _realLengths[s] = real;
                for (int t = 0; t < Length; t++) _rows[s * Length + t] = _grouped[start + Math.Min(t, real - 1)];
            }
            yield return new BatchPlan(_rows.AsMemory(0, count * Length),
                                       new SequencePlan(Length, count, _realLengths.AsMemory(0, count)));
        }
    }

    /// <summary>Groups the rows by (source, agent) keeping store order, then cuts each group into sequences.</summary>
    int Cut(StepTable steps, int count)
    {
        var agents = steps.Column(Std.Columns.Agent);
        ReadOnlySpan<int> sources = steps.Spec.Has(Std.Columns.Source) ? steps.Column(Std.Columns.Source) : default;
        var resets = steps.Spec.Has(Std.Columns.MemoryReset) ? steps.Column(Std.Columns.MemoryReset)
                   : steps.Spec.Has(Std.Columns.Start) ? steps.Column(Std.Columns.Start) : default;
        Grow(ref _group, count);
        Grow(ref _grouped, count);
        _groupOf.Clear();
        for (int row = 0; row < count; row++)
        {
            long key = ((long)(sources.IsEmpty ? 0 : sources[row]) << 32) | (uint)agents[row];
            if (!_groupOf.TryGetValue(key, out int group)) _groupOf.Add(key, group = _groupOf.Count);
            _group[row] = group;
        }
        int groups = _groupOf.Count;
        Grow(ref _groupStart, groups + 1);
        Array.Clear(_groupStart, 0, groups + 1);
        for (int row = 0; row < count; row++) _groupStart[_group[row] + 1]++;
        for (int g = 0; g < groups; g++) _groupStart[g + 1] += _groupStart[g];
        for (int row = 0; row < count; row++) _grouped[_groupStart[_group[row]]++] = row;
        for (int g = groups; g > 0; g--) _groupStart[g] = _groupStart[g - 1];
        _groupStart[0] = 0;

        int sequences = 0;
        Grow(ref _sequenceStart, count);
        Grow(ref _sequenceLength, count);
        Grow(ref _order, count);
        for (int g = 0; g < groups; g++)
            for (int i = _groupStart[g], end = _groupStart[g + 1]; i < end; i++)
            {
                bool startsHere = i == _groupStart[g] || _sequenceLength[sequences - 1] == Length
                                  || (!resets.IsEmpty && resets[_grouped[i]] != 0);
                if (startsHere)
                {
                    _sequenceStart[sequences] = i;
                    _sequenceLength[sequences++] = 0;
                }
                _sequenceLength[sequences - 1]++;
            }
        return sequences;
    }

    static void Grow(ref int[] buffer, int size)
    {
        if (buffer.Length < size) buffer = new int[Math.Max(size, buffer.Length * 2)];
    }
}
