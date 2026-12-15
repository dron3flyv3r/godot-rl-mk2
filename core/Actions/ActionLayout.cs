using System;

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

    internal ActionLayout(ActionSpec spec) => throw new NotImplementedException();

    public ActionSpec Spec => throw new NotImplementedException();
    public ReadOnlySpan<BranchSlot> Slots => _slots;
    /// <summary>Floats of one action.</summary>
    public int ValueSize => throw new NotImplementedException();
    /// <summary>Bytes of one mask (1 = allowed).</summary>
    public int MaskSize => throw new NotImplementedException();
    /// <summary>Floats of one policy parameter row, all heads.</summary>
    public int ParameterSize => throw new NotImplementedException();
    public int PreviewSize => throw new NotImplementedException();

    /// <summary>Stored (network-unit) values to agent units, per head.</summary>
    public void ToAgent(ReadOnlySpan<float> stored, Span<float> agent, int rows) => throw new NotImplementedException();
}
