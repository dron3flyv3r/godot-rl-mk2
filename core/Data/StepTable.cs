using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Data;

/// <summary>Columns and their resolved widths: what a table holds.</summary>
public sealed class StepSpec
{
    public static readonly DiagnosticCode UnknownColumn = new("steps.unknown_column");
    public static readonly DiagnosticCode WidthUnresolved = new("steps.width_unresolved");

    public StepSpec(IReadOnlyList<(StepColumn Column, int Width)> columns) => throw new NotImplementedException();

    public IReadOnlyList<StepColumn> Columns => throw new NotImplementedException();
    public int WidthOf(StepColumn column) => throw new NotImplementedException();
    public bool Has(StepColumn column) => throw new NotImplementedException();
    public StepSpec With(StepColumn column, int width) => throw new NotImplementedException();
}

/// <summary>
/// Rows of steps in typed columns, row-major per column (one contiguous array each). Allocation-free reads and
/// writes after construction. Serializable from day one (<see cref="Write"/>/<see cref="Read"/>).
/// </summary>
public sealed class StepTable
{
    public const int FormatVersion = 1;

    public StepTable(StepSpec spec, int capacity) => throw new NotImplementedException();

    public StepSpec Spec => throw new NotImplementedException();
    public int Capacity => throw new NotImplementedException();
    public int Count { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    /// <summary>All rows of a column, [Count * width].</summary>
    public Span<T> Column<T>(StepColumn<T> column) where T : unmanaged => throw new NotImplementedException();
    /// <summary>One row's slice of a column.</summary>
    public Span<T> Row<T>(StepColumn<T> column, int row) where T : unmanaged => throw new NotImplementedException();
    public ref T At<T>(StepColumn<T> column, int row) where T : unmanaged => throw new NotImplementedException();

    public void Clear() => throw new NotImplementedException();
    /// <summary>Copies rows <paramref name="indices"/> of the shared columns into this table (a minibatch).</summary>
    public void Gather(StepTable source, ReadOnlySpan<int> indices) => throw new NotImplementedException();
    /// <summary>A column as a tensor [Count, width] on the current device (a copy).</summary>
    public Tensors.Tensor Tensor(StepColumn<float> column) => throw new NotImplementedException();

    public void Write(State.StateWriter w) => throw new NotImplementedException();
    public static StepTable Read(State.StateReader r) => throw new NotImplementedException();
}
