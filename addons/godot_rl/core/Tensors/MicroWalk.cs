namespace GodotRL.Tensors;

/// <summary>
/// The terms one <see cref="MicroKernel"/> call sums: <see cref="Runs"/> runs of <see cref="Terms"/> evenly spaced values
/// (a convolution window: one run per kernel row). Strides count values, not bytes.
/// </summary>
internal readonly struct MicroWalk
{
    /// <summary>From an output row's <c>a</c> values to the next row's.</summary>
    public required int RowStride { get; init; }
    /// <summary>From one term's <c>a</c> to the next in the run.</summary>
    public required int Step { get; init; }
    /// <summary>From one term's panel row to the next in the run.</summary>
    public required int PanelStep { get; init; }
    public required int Terms { get; init; }
    public int Runs { get; init; }
    /// <summary>What to add to <c>a</c> after a run, on top of its steps.</summary>
    public int RunSkip { get; init; }
    /// <summary>What to add to the panel after a run, on top of its steps.</summary>
    public int PanelRunSkip { get; init; }

    public MicroWalk() => Runs = 1;
}
