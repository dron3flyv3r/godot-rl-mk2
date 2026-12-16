using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Data;

/// <summary>
/// Columns and their resolved widths: what a table holds. Open while the algorithm and transforms declare
/// columns, then frozen by the trainer; adding to a frozen spec throws.
/// </summary>
public sealed class StepSpec
{
    public static readonly DiagnosticCode UnknownColumn = new("steps.unknown_column");
    public static readonly DiagnosticCode WidthUnresolved = new("steps.width_unresolved");
    public static readonly DiagnosticCode Frozen = new("steps.frozen");

    readonly List<StepColumn> _columns = new();
    readonly Dictionary<StepColumn, int> _widths = new();

    public StepSpec() { }

    public IReadOnlyList<StepColumn> Columns => _columns;
    /// <summary>Adds a column (again: no-op when the width agrees). A spec-width column needs <paramref name="width"/>.</summary>
    public void Add(StepColumn column, int? width = null)
    {
        if (IsFrozen) throw DiagnosticException.Of(Frozen, column.Name, "The spec is frozen.");
        int resolved = column.Width ?? width ?? throw DiagnosticException.Of(WidthUnresolved, column.Name, "Needs a width.");
        if (_widths.TryAdd(column, resolved)) _columns.Add(column);
    }
    /// <summary>A column stored flat with a per-row offset (variable-size observations).</summary>
    public void AddRagged(StepColumn column) => throw new NotImplementedException();
    public int WidthOf(StepColumn column) =>
        _widths.TryGetValue(column, out int width) ? width : throw DiagnosticException.Of(UnknownColumn, column.Name, "Not in the spec.");
    public bool Has(StepColumn column) => _widths.ContainsKey(column);
    public bool IsFrozen { get; private set; }
    public void Freeze() => IsFrozen = true;
    /// <summary>Column names and widths, checked once when a fragment or checkpoint is read.</summary>
    public string Layout => throw new NotImplementedException();
}

/// <summary>
/// Rows of steps in typed columns, row-major per column (one contiguous array each). Allocation-free reads and
/// writes after construction. Serializable from day one (<see cref="Write"/>/<see cref="Read"/>).
/// </summary>
public sealed class StepTable
{
    public const int FormatVersion = 1;

    readonly Dictionary<StepColumn, byte[]> _data = new();

    public StepTable(StepSpec spec, int capacity)
    {
        Spec = spec;
        Capacity = capacity;
        foreach (var column in spec.Columns)
            _data[column] = new byte[capacity * spec.WidthOf(column) * SizeOf(column.Element)];
    }

    static int SizeOf(Type element) => Marshal.SizeOf(element.IsEnum ? Enum.GetUnderlyingType(element) : element);

    public StepSpec Spec { get; }
    public int Capacity { get; }
    public int Count { get; set; }

    /// <summary>All rows of a column, [Count * width].</summary>
    public Span<T> Column<T>(StepColumn<T> column) where T : unmanaged =>
        MemoryMarshal.Cast<byte, T>(_data[column].AsSpan())[..(Count * Spec.WidthOf(column))];
    /// <summary>One row's slice of a column.</summary>
    public Span<T> Row<T>(StepColumn<T> column, int row) where T : unmanaged
    {
        int width = Spec.WidthOf(column);
        return MemoryMarshal.Cast<byte, T>(_data[column].AsSpan()).Slice(row * width, width);
    }
    public ref T At<T>(StepColumn<T> column, int row) where T : unmanaged => ref Row(column, row)[0];

    public void Clear() => throw new NotImplementedException();
    /// <summary>Copies rows <paramref name="indices"/> of the shared columns into this table (a minibatch).</summary>
    public void Gather(StepTable source, ReadOnlySpan<int> indices) => throw new NotImplementedException();
    /// <summary>Appends every row of <paramref name="source"/> (same layout), growing by doubling.</summary>
    public void Append(StepTable source) => throw new NotImplementedException();
    /// <summary>Rows <paramref name="from"/> of <paramref name="source"/> to rows <paramref name="to"/> of this table (scatter, ring write).</summary>
    public void CopyRows(StepTable source, ReadOnlySpan<int> from, ReadOnlySpan<int> to) => throw new NotImplementedException();
    /// <summary>A column as a tensor [Count, width] on the current device (a copy).</summary>
    public Tensors.Tensor Tensor(StepColumn<float> column) => throw new NotImplementedException();

    public void Write(State.StateWriter w) => throw new NotImplementedException();
    public static StepTable Read(State.StateReader r) => throw new NotImplementedException();
}
