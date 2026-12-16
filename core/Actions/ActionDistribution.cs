using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>
/// The product of the branches' distributions over one parameter row per agent. No switch on kinds. The acting tick
/// keeps one and <see cref="Reset"/>s it every decision.
/// </summary>
public sealed class ActionDistribution : IDistribution
{
    readonly ActionLayout _layout;
    readonly IDistribution[] _branches;
    readonly Tensor[] _parts;
    readonly bool _reparameterized;

    public ActionDistribution(ActionLayout layout, Tensor parameters, in HeadInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _layout = layout;
        _branches = new IDistribution[layout.Slots.Length];
        _parts = new Tensor[layout.Slots.Length];
        _reparameterized = true;
        foreach (ref readonly var slot in layout.Slots)
            _reparameterized &= (slot.Head.Caps & HeadCaps.Reparameterized) != 0;
        Fill(parameters, inputs, reuse: false);
    }

    /// <summary>The same layout over new parameters and inputs; each head refills its branch (<see cref="ActionHeadKind.Rebuild"/>).</summary>
    public void Reset(Tensor parameters, in HeadInputs inputs) => Fill(parameters, inputs, reuse: true);

    void Fill(Tensor parameters, in HeadInputs inputs, bool reuse)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Rank != 2 || parameters.SizeOf(1) != _layout.ParameterSize)
            throw new ArgumentException($"The parameters must be [rows, {_layout.ParameterSize}].", nameof(parameters));
        if (inputs.Mask is { } mask && (mask.Rank != 2 || mask.SizeOf(0) != parameters.SizeOf(0) || mask.SizeOf(1) != _layout.MaskSize))
            throw new ArgumentException($"The masks must be [rows, {_layout.MaskSize}].", nameof(inputs));
        foreach (ref readonly var slot in _layout.Slots)
        {
            var branch = parameters.SliceLast(slot.Params, slot.ParamSize);
            _branches[slot.Index] = reuse
                ? slot.Head.Rebuild(_branches[slot.Index], branch, slot, inputs)
                : slot.Head.Build(branch, slot, inputs);
        }
    }

    /// <summary>[rows, layout values], branch by branch in order.</summary>
    public Tensor Sample(Rng rng)
    {
        for (int i = 0; i < _parts.Length; i++) _parts[i] = _branches[i].Sample(rng);
        return Joined(_parts);
    }

    public (Tensor Value, Tensor LogProb) RSample(Rng rng)
    {
        if (!_reparameterized)
            throw new NotSupportedException("RSample needs every branch's head to be reparameterized.");
        Tensor? logProb = null;
        for (int i = 0; i < _parts.Length; i++)
        {
            var (value, branchLogProb) = _branches[i].RSample(rng);
            _parts[i] = value;
            logProb = logProb is null ? branchLogProb : logProb + branchLogProb;
        }
        return (Joined(_parts), logProb!);
    }

    public Tensor Mode()
    {
        for (int i = 0; i < _parts.Length; i++) _parts[i] = _branches[i].Mode();
        return Joined(_parts);
    }

    /// <summary>Σ over branches of each branch's log-prob of its value columns.</summary>
    public Tensor LogProb(Tensor values)
    {
        if (values.Rank != 2 || values.SizeOf(1) != _layout.ValueSize)
            throw new ArgumentException($"The values must be [rows, {_layout.ValueSize}].", nameof(values));
        Tensor? sum = null;
        foreach (ref readonly var slot in _layout.Slots)
        {
            var logProb = _branches[slot.Index].LogProb(values.SliceLast(slot.Value, slot.ValueSize));
            sum = sum is null ? logProb : sum + logProb;
        }
        return sum!;
    }

    public Tensor Entropy()
    {
        Tensor? sum = null;
        foreach (var branch in _branches)
        {
            var entropy = branch.Entropy();
            sum = sum is null ? entropy : sum + entropy;
        }
        return sum!;
    }

    /// <summary>Every branch's preview at its slot's preview offset.</summary>
    public void WritePreview(int row, Span<float> into)
    {
        foreach (ref readonly var slot in _layout.Slots)
            _branches[slot.Index].WritePreview(row, into.Slice(slot.Preview, slot.PreviewSize));
    }

    static Tensor Joined(Tensor[] parts) => parts.Length == 1 ? parts[0] : Tensor.Concat(parts);
}
