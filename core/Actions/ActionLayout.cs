using System;
using GodotRL.Diagnostics;

namespace GodotRL.Actions;

/// <summary>
/// One branch's place in the flat rows: head and its kernel, range, and offsets and sizes of its values,
/// mask bytes, policy parameters and preview values.
/// </summary>
public readonly record struct BranchSlot(
    int Index, ActionHeadKind Head, IHeadKernel Kernel, ContinuousRange Range,
    int Value, int ValueSize, int Mask, int MaskSize, int Params, int ParamSize, int Preview, int PreviewSize);

/// <summary>Precomputed slots and total sizes, built once per resolved spec. Everything iterates it; nobody adds sizes.</summary>
public sealed class ActionLayout
{
    readonly BranchSlot[] _slots = [];

    internal ActionLayout(ActionSpec spec)
    {
        Spec = spec;
        _slots = new BranchSlot[spec.Branches.Count];
        int value = 0, mask = 0, parameters = 0, preview = 0;
        for (int i = 0; i < _slots.Length; i++)
        {
            var branch = spec.Branches[i];
            var head = branch.Head ?? throw DiagnosticException.Of(ActionSpec.Unresolved, ActionSpec.PathOf(branch, i),
                "This branch has no action head yet; resolve the spec's heads before building its layout.");
            var slot = new BranchSlot(i, head, null!, branch.Range,
                value, head.ValueSize(branch), mask, head.MaskSize(branch),
                parameters, head.ParameterSize(branch), preview, head.PreviewSize(branch));
            _slots[i] = slot with { Kernel = head.Kernel(slot) };
            value += slot.ValueSize;
            mask += slot.MaskSize;
            parameters += slot.ParamSize;
            preview += slot.PreviewSize;
        }
        ValueSize = value;
        MaskSize = mask;
        ParameterSize = parameters;
        PreviewSize = preview;
    }

    public ActionSpec Spec { get; }
    public ReadOnlySpan<BranchSlot> Slots => _slots;
    /// <summary>Floats of one action.</summary>
    public int ValueSize { get; }
    /// <summary>Bytes of one mask (1 = allowed).</summary>
    public int MaskSize { get; }
    /// <summary>Floats of one policy parameter row, all heads.</summary>
    public int ParameterSize { get; }
    public int PreviewSize { get; }

    /// <summary>Stored (network-unit) values to agent units, per head.</summary>
    public void ToAgent(ReadOnlySpan<float> stored, Span<float> agent, int rows)
    {
        if (stored.Length < rows * ValueSize || agent.Length < rows * ValueSize)
            throw new ArgumentException($"{rows} rows need {rows * ValueSize} stored and agent values.");
        for (int row = 0; row < rows; row++)
        {
            int start = row * ValueSize;
            foreach (ref readonly var slot in Slots)
                slot.Head.ToAgent(slot, stored.Slice(start + slot.Value, slot.ValueSize), agent.Slice(start + slot.Value, slot.ValueSize));
        }
    }
}
