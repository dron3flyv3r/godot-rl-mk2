using System;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>The product of the branches' distributions over one parameter row per agent. No switch on kinds.</summary>
public sealed class ActionDistribution : IDistribution
{
    readonly ActionLayout _layout;
    readonly IDistribution[] _branches;
    readonly bool _reparameterized;

    public ActionDistribution(ActionLayout layout, Tensor parameters, in HeadInputs inputs)
    {
        if (parameters.Rank != 2 || parameters.SizeOf(1) != layout.ParameterSize)
            throw new ArgumentException($"The parameters must be [rows, {layout.ParameterSize}].", nameof(parameters));
        if (inputs.Mask is { } mask && (mask.Rank != 2 || mask.SizeOf(0) != parameters.SizeOf(0) || mask.SizeOf(1) != layout.MaskSize))
            throw new ArgumentException($"The masks must be [rows, {layout.MaskSize}].", nameof(inputs));
        _layout = layout;
        _branches = new IDistribution[layout.Slots.Length];
        _reparameterized = true;
        foreach (ref readonly var slot in layout.Slots)
        {
            _branches[slot.Index] = slot.Head.Build(parameters.SliceLast(slot.Params, slot.ParamSize), slot, inputs);
            _reparameterized &= slot.Head.Caps.HasFlag(HeadCaps.Reparameterized);
        }
    }

    /// <summary>[rows, layout values], branch by branch in order.</summary>
    public Tensor Sample(Rng rng)
    {
        var parts = new Tensor[_branches.Length];
        for (int i = 0; i < parts.Length; i++) parts[i] = _branches[i].Sample(rng);
        return Joined(parts);
    }

    public (Tensor Value, Tensor LogProb) RSample(Rng rng)
    {
        if (!_reparameterized)
            throw new NotSupportedException("RSample needs every branch's head to be reparameterized.");
        var values = new Tensor[_branches.Length];
        Tensor? logProb = null;
        for (int i = 0; i < values.Length; i++)
        {
            var (value, branchLogProb) = _branches[i].RSample(rng);
            values[i] = value;
            logProb = logProb is null ? branchLogProb : logProb + branchLogProb;
        }
        return (Joined(values), logProb!);
    }

    public Tensor Mode()
    {
        var parts = new Tensor[_branches.Length];
        for (int i = 0; i < parts.Length; i++) parts[i] = _branches[i].Mode();
        return Joined(parts);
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
