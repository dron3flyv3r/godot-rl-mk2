using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Data;

/// <summary>
/// Columns and their resolved widths: what a table holds. Open while the algorithm and transforms declare
/// columns, then frozen by the trainer; adding to a frozen spec throws.
/// </summary>
public sealed class StepSpec
{
    public static readonly DiagnosticCode UnknownColumn = new("steps.unknown_column", Severity.Error,
        "A step column was read that the step layout does not have.",
        "Declare the column before reading it (in code that extends GodotRL).");
    public static readonly DiagnosticCode WidthUnresolved = new("steps.width_unresolved", Severity.Error,
        "A step column's width is missing or does not match its declared width.",
        "Pass the column's width (at least 1) where it is declared (in code that extends GodotRL).");
    public static readonly DiagnosticCode Frozen = new("steps.frozen", Severity.Error,
        "A step column was declared after the trainer froze the step layout.",
        "Declare columns in the algorithm's constructor (in code that extends GodotRL).");
    public static readonly DiagnosticCode DuplicateColumn = new("steps.duplicate_column", Severity.Error,
        "A step column is declared twice, or with two widths.",
        "Declare each step column once, as a static field (in code that extends GodotRL).");
    /// <summary>Ragged columns (variable-size observations) are a seam; no table stores one yet.</summary>
    public static readonly DiagnosticCode RaggedUnsupported = new("steps.ragged_unsupported", Severity.Error,
        "A step column of variable size was asked for; that is not supported yet.",
        "Use fixed-size columns (in code that extends GodotRL).");

    readonly List<StepColumn> _columns = new();
    readonly List<int> _widths = new();
    readonly List<int> _elementSizes = new();
    string? _layout;

    public StepSpec() { }

    public IReadOnlyList<StepColumn> Columns => _columns;

    /// <summary>Adds a column (again: no-op when the width agrees). A spec-width column needs <paramref name="width"/>.</summary>
    public void Add(StepColumn column, int? width = null)
    {
        ArgumentNullException.ThrowIfNull(column);
        int resolved = ResolveWidth(column, width);
        int index = IndexOf(column);
        if (index >= 0)
        {
            if (_widths[index] != resolved)
                throw DiagnosticException.Of(DuplicateColumn, column.Name,
                    $"The column '{column.Name}' is already {_widths[index]} wide; it was added again {resolved} wide.");
            return;
        }
        if (IsFrozen)
            throw DiagnosticException.Of(Frozen, column.Name, $"The step spec is frozen; '{column.Name}' must be declared before the trainer freezes it.");
        foreach (var existing in _columns)
            if (existing.Name == column.Name)
                throw DiagnosticException.Of(DuplicateColumn, column.Name,
                    $"Two columns are named '{column.Name}' ({existing.Element.Name} and {column.Element.Name}); declare each column once, as a static field.");
        _columns.Add(column);
        _widths.Add(resolved);
        _elementSizes.Add(ColumnElement.SizeOf(column.Element));
    }

    /// <summary>A column stored flat with a per-row offset (variable-size observations). Refused until a table can store one.</summary>
    public void AddRagged(StepColumn column) =>
        throw DiagnosticException.Of(RaggedUnsupported, column.Name, "Ragged columns (variable-size observations) are not supported yet.");

    public int WidthOf(StepColumn column) => _widths[RequireIndex(column)];
    public bool Has(StepColumn column) => IndexOf(column) >= 0;
    public bool IsFrozen { get; private set; }
    public void Freeze() => IsFrozen = true;

    /// <summary>Column names and widths, checked once when a fragment or checkpoint is read.</summary>
    public string Layout => _layout ??= BuildLayout();

    internal int Count => _columns.Count;
    internal int WidthAt(int index) => _widths[index];
    internal int RowBytesAt(int index) => _widths[index] * _elementSizes[index];

    /// <summary>A reference scan first (columns are static keys), then by key equality.</summary>
    internal int IndexOf(StepColumn column)
    {
        for (int i = 0; i < _columns.Count; i++)
            if (ReferenceEquals(_columns[i], column)) return i;
        for (int i = 0; i < _columns.Count; i++)
            if (_columns[i].Equals(column)) return i;
        return -1;
    }

    internal int RequireIndex(StepColumn column)
    {
        int index = IndexOf(column);
        return index >= 0 ? index
            : throw DiagnosticException.Of(UnknownColumn, column.Name, $"The step spec has no column '{column.Name}'.");
    }

    static int ResolveWidth(StepColumn column, int? width)
    {
        if (column.Width is { } fixedWidth)
        {
            if (width is { } given && given != fixedWidth)
                throw DiagnosticException.Of(WidthUnresolved, column.Name, $"The column '{column.Name}' is {fixedWidth} wide, not {given}.");
            return fixedWidth;
        }
        return width is >= 1 ? width.Value
            : throw DiagnosticException.Of(WidthUnresolved, column.Name, $"The column '{column.Name}' takes its width from the spec; pass a width of at least 1.");
    }

    string BuildLayout()
    {
        var layout = new StringBuilder();
        for (int i = 0; i < _columns.Count; i++)
        {
            if (i > 0) layout.Append(';');
            layout.Append(_columns[i].Name).Append(':').Append(ColumnElement.TagOf(_columns[i].Element)).Append(':')
                  .Append(_widths[i].ToString(CultureInfo.InvariantCulture));
        }
        return layout.ToString();
    }

    /// <summary>A frozen spec rebuilt from a layout string; its columns equal the keys that wrote it.</summary>
    internal static StepSpec FromLayout(string layout)
    {
        var spec = new StepSpec();
        if (layout.Length > 0)
            foreach (var entry in layout.Split(';'))
            {
                var parts = entry.Split(':');
                if (parts.Length != 3 || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int width) || width < 1
                    || ColumnElement.ColumnOf(parts[1], parts[0], width) is not { } column)
                    throw DiagnosticException.Of(StepTable.LayoutMismatch, entry, $"'{entry}' is not a column of a step table layout.");
                spec.Add(column, width);
            }
        spec.Freeze();
        return spec;
    }
}

/// <summary>
/// Rows of steps in typed columns, row-major per column (one contiguous array each). Allocation-free reads and
/// writes after construction. Serializable from day one (<see cref="Write"/>/<see cref="Read"/>).
/// </summary>
public sealed class StepTable
{
    public const int FormatVersion = 1;
    public static readonly DiagnosticCode LayoutMismatch = new("steps.layout_mismatch", Severity.Error,
        "Saved steps do not fit the run's step layout (another format or size).",
        "Resume with the setup the checkpoint was made with, or start a new run.");
    public static readonly DiagnosticCode BadValue = new("steps.bad_value", Severity.Error,
        "A step holds an outcome that is not continued, terminated or truncated.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    byte[][] _columns;
    int _count;

    /// <summary>Freezes <paramref name="spec"/>: a table's columns never change.</summary>
    public StepTable(StepSpec spec, int capacity)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        spec.Freeze();
        Spec = spec;
        Capacity = capacity;
        _columns = new byte[spec.Count][];
        for (int c = 0; c < _columns.Length; c++) _columns[c] = new byte[capacity * spec.RowBytesAt(c)];
    }

    public StepSpec Spec { get; }
    public int Capacity { get; private set; }

    /// <summary>Rows in use. Growing exposes zeroed rows (capacity at least doubles); shrinking keeps the storage.</summary>
    public int Count
    {
        get => _count;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value > Capacity) Grow(value);
            for (int c = 0; c < _columns.Length && value > _count; c++)
                _columns[c].AsSpan(_count * Spec.RowBytesAt(c), (value - _count) * Spec.RowBytesAt(c)).Clear();
            _count = value;
        }
    }

    /// <summary>All rows of a column, [Count * width].</summary>
    public Span<T> Column<T>(StepColumn<T> column) where T : unmanaged
    {
        int c = Spec.RequireIndex(column);
        return MemoryMarshal.Cast<byte, T>(_columns[c].AsSpan(0, _count * Spec.RowBytesAt(c)));
    }

    /// <summary>One row's slice of a column.</summary>
    public Span<T> Row<T>(StepColumn<T> column, int row) where T : unmanaged
    {
        CheckRow(row);
        int c = Spec.RequireIndex(column);
        int bytes = Spec.RowBytesAt(c);
        return MemoryMarshal.Cast<byte, T>(_columns[c].AsSpan(row * bytes, bytes));
    }

    public ref T At<T>(StepColumn<T> column, int row) where T : unmanaged => ref Row(column, row)[0];

    /// <summary>The bytes of the column at <paramref name="index"/> (in <see cref="StepSpec.Columns"/> order) for rows 0..Count-1; the wire copies them as they are.</summary>
    internal Span<byte> ColumnBytes(int index) => _columns[index].AsSpan(0, _count * Spec.RowBytesAt(index));

    public void Clear() => _count = 0;

    /// <summary>
    /// Copies rows <paramref name="indices"/> of the shared columns into this table (a minibatch); Count becomes their
    /// number and columns the source lacks are zero.
    /// </summary>
    public void Gather(StepTable source, ReadOnlySpan<int> indices)
    {
        ArgumentNullException.ThrowIfNull(source);
        foreach (int row in indices) source.CheckRow(row);
        Count = 0;
        Count = indices.Length;
        for (int c = 0; c < _columns.Length; c++)
        {
            int s = SharedColumn(source, c);
            if (s < 0) continue;
            int bytes = Spec.RowBytesAt(c);
            for (int i = 0; i < indices.Length; i++)
                Buffer.BlockCopy(source._columns[s], indices[i] * bytes, _columns[c], i * bytes, bytes);
        }
    }

    /// <summary>Appends every row of <paramref name="source"/> (same layout), growing by doubling.</summary>
    public void Append(StepTable source)
    {
        ArgumentNullException.ThrowIfNull(source);
        RequireSameLayout(source.Spec);
        int start = _count;
        Count = start + source._count;
        for (int c = 0; c < _columns.Length; c++)
        {
            int bytes = Spec.RowBytesAt(c);
            Buffer.BlockCopy(source._columns[c], 0, _columns[c], start * bytes, source._count * bytes);
        }
    }

    /// <summary>
    /// Rows <paramref name="from"/> of <paramref name="source"/> to rows <paramref name="to"/> of this table (scatter, ring
    /// write), for the columns both tables have. Rows are copied in order, so compacting a table into itself is safe.
    /// </summary>
    public void CopyRows(StepTable source, ReadOnlySpan<int> from, ReadOnlySpan<int> to)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (from.Length != to.Length) throw new ArgumentException($"{from.Length} source rows for {to.Length} target rows.");
        foreach (int row in to) CheckRow(row);
        foreach (int row in from) source.CheckRow(row);
        for (int c = 0; c < _columns.Length; c++)
        {
            int s = SharedColumn(source, c);
            if (s < 0) continue;
            int bytes = Spec.RowBytesAt(c);
            for (int i = 0; i < from.Length; i++)
                Buffer.BlockCopy(source._columns[s], from[i] * bytes, _columns[c], to[i] * bytes, bytes);
        }
    }

    /// <summary>A column as a tensor [Count, width] on the current device (a copy).</summary>
    public Tensors.Tensor Tensor(StepColumn<float> column)
    {
        var tensor = Tensors.Tensor.Zeros(_count, Spec.WidthOf(column));
        if (_count == 0) return tensor;
        using var write = tensor.OpenWrite();
        Column(column).CopyTo(write.Values);
        return tensor;
    }

    /// <summary>Format version, layout, row count, then each column's bytes.</summary>
    public void Write(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("format", FormatVersion);
        w.Text("layout", Spec.Layout);
        w.Long("count", _count);
        for (int c = 0; c < _columns.Length; c++)
            w.Bytes(ColumnKey(c), _columns[c].AsSpan(0, _count * Spec.RowBytesAt(c)));
    }

    /// <summary>A table with the written layout; <c>steps.layout_mismatch</c> or <c>steps.bad_value</c> when the data is not a step table.</summary>
    public static StepTable Read(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        long format = r.Long("format");
        if (format != FormatVersion)
            throw DiagnosticException.Of(LayoutMismatch, "format", $"Step table format {format}; this build reads {FormatVersion}.");
        var spec = StepSpec.FromLayout(r.Text("layout"));
        long count = r.Long("count");
        if (count is < 0 or > int.MaxValue) throw DiagnosticException.Of(LayoutMismatch, "count", $"{count} is not a row count.");
        var table = new StepTable(spec, (int)count) { Count = (int)count };
        for (int c = 0; c < table._columns.Length; c++)
        {
            var bytes = r.Bytes(ColumnKey(c));
            int expected = table._count * spec.RowBytesAt(c);
            if (bytes.Length != expected)
                throw DiagnosticException.Of(LayoutMismatch, spec.Columns[c].Name, $"{bytes.Length} bytes are saved; {expected} are expected.");
            bytes.CopyTo(table._columns[c]);
        }
        r.Diagnostics.ThrowIfErrors();
        table.CheckOutcomes();
        return table;
    }

    /// <summary>Throws <c>steps.layout_mismatch</c> naming both layouts.</summary>
    public void RequireSameLayout(StepSpec other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(other, Spec) || other.Layout == Spec.Layout) return;
        throw DiagnosticException.Of(LayoutMismatch, "layout", $"The layouts differ: '{other.Layout}' is not '{Spec.Layout}'.");
    }

    void CheckOutcomes()
    {
        if (!Spec.Has(Std.Columns.Outcome)) return;
        foreach (var outcome in Column(Std.Columns.Outcome))
            if (outcome is not (StepOutcome.Continued or StepOutcome.Terminated or StepOutcome.Truncated))
                throw DiagnosticException.Of(BadValue, Std.Columns.Outcome.Name, $"{(byte)outcome} is not a step outcome.");
    }

    /// <summary>The source's index of this table's column <paramref name="column"/>; -1 when it has none.</summary>
    int SharedColumn(StepTable source, int column)
    {
        int s = source.Spec.IndexOf(Spec.Columns[column]);
        if (s >= 0 && source.Spec.RowBytesAt(s) != Spec.RowBytesAt(column))
            throw DiagnosticException.Of(LayoutMismatch, Spec.Columns[column].Name,
                $"The column '{Spec.Columns[column].Name}' is {source.Spec.WidthAt(s)} wide there and {Spec.WidthAt(column)} wide here.");
        return s;
    }

    static string ColumnKey(int index) => "column_" + index.ToString(CultureInfo.InvariantCulture);

    void CheckRow(int row)
    {
        if ((uint)row >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(row), $"Row {row} is outside 0..{_count - 1}.");
    }

    void Grow(int rows)
    {
        int capacity = Math.Max(Math.Max(rows, 4), Capacity * 2);
        var columns = new byte[_columns.Length][];
        for (int c = 0; c < columns.Length; c++)
        {
            columns[c] = new byte[capacity * Spec.RowBytesAt(c)];
            Buffer.BlockCopy(_columns[c], 0, columns[c], 0, _count * Spec.RowBytesAt(c));
        }
        _columns = columns;
        Capacity = capacity;
    }
}

/// <summary>Element types a column may hold: their sizes and layout tags.</summary>
static class ColumnElement
{
    public static int SizeOf(Type element) => TagOf(element) switch
    {
        "f64" or "i64" => 8,
        "f32" or "i32" => 4,
        _ => 1,
    };

    public static string TagOf(Type element) =>
        element == typeof(float) ? "f32"
        : element == typeof(double) ? "f64"
        : element == typeof(int) ? "i32"
        : element == typeof(long) ? "i64"
        : element == typeof(byte) ? "u8"
        : element == typeof(bool) ? "b8"
        : element == typeof(StepOutcome) ? "outcome"
        : throw new ArgumentException($"A step column holds float, double, int, long, byte, bool or StepOutcome; not {element.Name}.");

    public static StepColumn? ColumnOf(string tag, string name, int width) => tag switch
    {
        "f32" => StepColumn<float>.Derived(name, width, null),
        "f64" => StepColumn<double>.Derived(name, width, null),
        "i32" => StepColumn<int>.Derived(name, width, null),
        "i64" => StepColumn<long>.Derived(name, width, null),
        "u8" => StepColumn<byte>.Derived(name, width, null),
        "b8" => StepColumn<bool>.Derived(name, width, null),
        "outcome" => StepColumn<StepOutcome>.Derived(name, width, null),
        _ => null,
    };
}
