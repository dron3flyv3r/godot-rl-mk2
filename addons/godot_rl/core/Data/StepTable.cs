using System;
using System.Globalization;
using System.Runtime.InteropServices;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Data;

/// <summary>
/// Rows of steps in typed columns, row-major per column (one contiguous array each). Allocation-free reads and
/// writes after construction. Serializable from day one (<see cref="Write"/>/<see cref="Read"/>).
/// <para>A live table (the constructor) holds every value in place. A stored one (<see cref="Stored"/>: the log, stores,
/// fragments, checkpoints) keeps the images in columns of observations as bytes, a quarter of the memory. Such a column has
/// no floats to point at, so <see cref="Column"/>, <see cref="Row"/> and <see cref="At"/> refuse it: read it with
/// <see cref="ReadRow"/>, <see cref="ReadRows"/> or <see cref="Tensor"/>, or gather its rows into a live table. Rows move
/// between the two kinds with the same calls. Without images both are the same.</para>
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

    public static readonly DiagnosticCode ImagesAsBytes = new("steps.images_as_bytes", Severity.Error,
        "Stored steps keep images as bytes, and code asked for them as floats in place.",
        "Read the column with ReadRow, ReadRows or Tensor, or gather the rows into a new StepTable first (in code that extends GodotRL).");
    public static readonly DiagnosticCode ImageRange = new("steps.image_range", Severity.Error,
        "An image observation holds a value that is not from 0 to 1.",
        "Write image values from 0 to 1 (divide a color byte by 255). For values on another scale, declare the key with tensor() instead of image().");
    public static readonly DiagnosticCode TooLarge = new("steps.too_large", Severity.Error,
        "The steps to keep do not fit in one table: one of their columns would be over 2 GB.",
        "Lower Steps per update, use fewer agents, or make the images smaller.");

    readonly RowPacking?[] _packings;
    readonly int[] _rowBytes;
    byte[][] _columns;
    int _count;

    /// <summary>A live table. Freezes <paramref name="spec"/>: a table's columns never change.</summary>
    public StepTable(StepSpec spec, int capacity) : this(spec, capacity, isStored: false) { }

    /// <summary>A table for steps that are kept: images as bytes.</summary>
    public static StepTable Stored(StepSpec spec, int capacity) => new(spec, capacity, isStored: true);

    StepTable(StepSpec spec, int capacity, bool isStored)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        spec.Freeze();
        Spec = spec;
        IsStored = isStored;
        _packings = new RowPacking?[spec.Count];
        _rowBytes = new int[spec.Count];
        for (int c = 0; c < _rowBytes.Length; c++)
        {
            _packings[c] = isStored ? spec.PackingAt(c) : null;
            _rowBytes[c] = isStored ? spec.StoredRowBytesAt(c) : spec.RowBytesAt(c);
        }
        CheckSize(capacity);
        Capacity = capacity;
        _columns = new byte[spec.Count][];
        for (int c = 0; c < _columns.Length; c++) _columns[c] = new byte[capacity * _rowBytes[c]];
    }

    public StepSpec Spec { get; }
    /// <summary>Made by <see cref="Stored"/>.</summary>
    public bool IsStored { get; }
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
                _columns[c].AsSpan(_count * _rowBytes[c], (value - _count) * _rowBytes[c]).Clear();
            _count = value;
        }
    }

    /// <summary>All rows of a column, [Count * width].</summary>
    public Span<T> Column<T>(StepColumn<T> column) where T : unmanaged
    {
        int c = InPlaceIndex(column);
        return MemoryMarshal.Cast<byte, T>(_columns[c].AsSpan(0, _count * _rowBytes[c]));
    }

    /// <summary>One row's slice of a column.</summary>
    public Span<T> Row<T>(StepColumn<T> column, int row) where T : unmanaged
    {
        CheckRow(row);
        return MemoryMarshal.Cast<byte, T>(RowBytes(InPlaceIndex(column), row));
    }

    public ref T At<T>(StepColumn<T> column, int row) where T : unmanaged => ref Row(column, row)[0];

    /// <summary>Copies the values of a row out, from its value <paramref name="first"/> on, as many as <paramref name="into"/> takes.</summary>
    public void ReadRow(StepColumn<float> column, int row, Span<float> into, int first = 0)
    {
        CheckRow(row);
        int c = Spec.RequireIndex(column);
        CheckValues(c, first, into.Length);
        ReadRow(c, row, into, first);
    }

    /// <summary>Copies the values of <paramref name="rows"/> out, row after row; <paramref name="into"/> is [rows * width].</summary>
    public void ReadRows(StepColumn<float> column, ReadOnlySpan<int> rows, Span<float> into)
    {
        int c = Spec.RequireIndex(column), width = Spec.WidthAt(c);
        for (int i = 0; i < rows.Length; i++)
        {
            CheckRow(rows[i]);
            ReadRow(c, rows[i], into.Slice(i * width, width), first: 0);
        }
    }

    /// <summary>Writes values over a row's, from its value <paramref name="first"/> on; the others stay.</summary>
    public void WriteRow(StepColumn<float> column, int row, ReadOnlySpan<float> values, int first = 0)
    {
        CheckRow(row);
        int c = Spec.RequireIndex(column);
        CheckValues(c, first, values.Length);
        if (_packings[c] is { } packing) Pack(packing, c, values, first, RowBytes(c, row));
        else MemoryMarshal.AsBytes(values).CopyTo(RowBytes(c, row)[(first * sizeof(float))..]);
    }

    /// <summary>
    /// Rows 0..Count-1 of the column at <paramref name="index"/> (in <see cref="StepSpec.Columns"/> order) as stored steps hold
    /// them: what checkpoints and the wire copy. Allocates only for a live table with images.
    /// </summary>
    internal ReadOnlySpan<byte> StoredBytes(int index)
    {
        if (IsStored || Spec.PackingAt(index) is not { } packing) return _columns[index].AsSpan(0, _count * _rowBytes[index]);
        var bytes = new byte[_count * packing.RowBytes];
        for (int row = 0; row < _count; row++)
            Pack(packing, index, FloatsAt(index, row), 0, bytes.AsSpan(row * packing.RowBytes, packing.RowBytes));
        return bytes;
    }

    /// <summary>The bytes of all rows of a column, as <see cref="StoredBytes"/> gave them.</summary>
    internal void LoadStoredBytes(int index, ReadOnlySpan<byte> bytes)
    {
        if (IsStored || Spec.PackingAt(index) is not { } packing)
        {
            bytes.CopyTo(_columns[index].AsSpan(0, _count * _rowBytes[index]));
            return;
        }
        for (int row = 0; row < _count; row++)
            packing.Unpack(bytes.Slice(row * packing.RowBytes, packing.RowBytes), 0, FloatsAt(index, row));
    }

    public void Clear() => _count = 0;

    /// <summary>Room for <paramref name="rows"/> rows in all; <c>steps.too_large</c> when they do not fit.</summary>
    internal void Reserve(int rows)
    {
        if (rows > Capacity) Grow(rows);
    }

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
            for (int i = 0; i < indices.Length; i++) CopyRow(source, s, indices[i], c, i);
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
            if (KeepsRowsAs(source, c, c)) Buffer.BlockCopy(source._columns[c], 0, _columns[c], start * _rowBytes[c], source._count * _rowBytes[c]);
            else for (int row = 0; row < source._count; row++) CopyRow(source, c, row, c, start + row);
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
            for (int i = 0; i < from.Length; i++) CopyRow(source, s, from[i], c, to[i]);
        }
    }

    /// <summary>A column as a tensor [Count, width] on the current device (a copy).</summary>
    public Tensors.Tensor Tensor(StepColumn<float> column)
    {
        int c = Spec.RequireIndex(column), width = Spec.WidthAt(c);
        var tensor = Tensors.Tensor.Zeros(_count, width);
        if (_count == 0) return tensor;
        using var write = tensor.OpenWrite();
        if (_packings[c] is null) Column(column).CopyTo(write.Values);
        else for (int row = 0; row < _count; row++) ReadRow(c, row, write.Values.Slice(row * width, width), first: 0);
        return tensor;
    }

    /// <summary>Format version, layout, row count, then each column's bytes, images as bytes in both kinds of table.</summary>
    public void Write(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("format", FormatVersion);
        w.Text("layout", Spec.Layout);
        w.Long("count", _count);
        for (int c = 0; c < _columns.Length; c++)
            w.Bytes(ColumnKey(c), StoredBytes(c));
    }

    /// <summary>A stored table with the written layout; <c>steps.layout_mismatch</c> or <c>steps.bad_value</c> when the data is not a step table.</summary>
    public static StepTable Read(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        long format = r.Long("format");
        if (format != FormatVersion)
            throw DiagnosticException.Of(LayoutMismatch, "format", $"Step table format {format}; this build reads {FormatVersion}.");
        var spec = StepSpec.FromLayout(r.Text("layout"));
        long count = r.Long("count");
        if (count is < 0 or > int.MaxValue) throw DiagnosticException.Of(LayoutMismatch, "count", $"{count} is not a row count.");
        var table = Stored(spec, (int)count);
        table.Count = (int)count;
        for (int c = 0; c < table._columns.Length; c++)
        {
            var bytes = r.Bytes(ColumnKey(c));
            int expected = table._count * table._rowBytes[c];
            if (bytes.Length != expected)
                throw DiagnosticException.Of(LayoutMismatch, spec.Columns[c].Name, $"{bytes.Length} bytes are saved; {expected} are expected.");
            table.LoadStoredBytes(c, bytes);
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

    /// <summary>The most rows a stored table of this layout holds: a column is one array.</summary>
    internal static int MostStoredRows(StepSpec spec)
    {
        int widest = 1;
        for (int c = 0; c < spec.Count; c++) widest = Math.Max(widest, spec.StoredRowBytesAt(c));
        return Array.MaxLength / widest;
    }

    /// <summary>The source's index of this table's column <paramref name="column"/>; -1 when it has none.</summary>
    int SharedColumn(StepTable source, int column)
    {
        int s = source.Spec.IndexOf(Spec.Columns[column]);
        if (s < 0) return s;
        if (source.Spec.RowBytesAt(s) != Spec.RowBytesAt(column))
            throw DiagnosticException.Of(LayoutMismatch, Spec.Columns[column].Name,
                $"The column '{Spec.Columns[column].Name}' is {source.Spec.WidthAt(s)} wide there and {Spec.WidthAt(column)} wide here.");
        if (source._packings[s] is { } there && _packings[column] is { } here && there.Layout != here.Layout)
            throw DiagnosticException.Of(LayoutMismatch, Spec.Columns[column].Name,
                $"The column '{Spec.Columns[column].Name}' has images at {there.Layout} there and at {here.Layout} here.");
        return s;
    }

    /// <summary>Both tables hold the column's rows as the same bytes.</summary>
    bool KeepsRowsAs(StepTable source, int from, int to) => source._packings[from] is null == _packings[to] is null;

    /// <summary>One row of one column, packed or unpacked when only one of the tables keeps images as bytes.</summary>
    void CopyRow(StepTable source, int from, int row, int to, int target)
    {
        if (KeepsRowsAs(source, from, to))
            Buffer.BlockCopy(source._columns[from], row * _rowBytes[to], _columns[to], target * _rowBytes[to], _rowBytes[to]);
        else if (_packings[to] is { } packing) Pack(packing, to, source.FloatsAt(from, row), 0, RowBytes(to, target));
        else source.ReadRow(from, row, FloatsAt(to, target), first: 0);
    }

    void ReadRow(int column, int row, Span<float> into, int first)
    {
        if (_packings[column] is { } packing) packing.Unpack(RowBytes(column, row), first, into);
        else FloatsAt(column, row).Slice(first, into.Length).CopyTo(into);
    }

    void Pack(RowPacking packing, int column, ReadOnlySpan<float> values, int first, Span<byte> row)
    {
        if (!packing.TryPack(values, first, row)) throw BadImage(Spec.Columns[column], packing.FirstBadValue(values, first));
    }

    /// <summary>The <see cref="ImageRange"/> problem of an image in <paramref name="column"/> that holds <paramref name="value"/>.</summary>
    internal static DiagnosticException BadImage(StepColumn column, float value) => DiagnosticException.Of(ImageRange, column.Name,
        string.Create(CultureInfo.InvariantCulture, $"An image in the column '{column.Name}' holds the value {value}; image values are from 0 to 1."));

    Span<byte> RowBytes(int column, int row) => _columns[column].AsSpan(row * _rowBytes[column], _rowBytes[column]);

    /// <summary>A row of a float column this table keeps in place.</summary>
    Span<float> FloatsAt(int column, int row) => MemoryMarshal.Cast<byte, float>(RowBytes(column, row));

    int InPlaceIndex(StepColumn column)
    {
        int c = Spec.RequireIndex(column);
        return _packings[c] is null ? c : throw DiagnosticException.Of(ImagesAsBytes, column.Name,
            $"These stored steps keep the images in the column '{column.Name}' as bytes, so it cannot be read or written in place as floats.");
    }

    void CheckValues(int column, int first, int count)
    {
        if (first < 0 || count > Spec.WidthAt(column) - first)
            throw new ArgumentOutOfRangeException(nameof(first), $"Values {first}..{first + count - 1} are outside a row of {Spec.WidthAt(column)}.");
    }

    bool Fits(long rows)
    {
        foreach (int bytes in _rowBytes)
            if (rows * bytes > Array.MaxLength) return false;
        return rows <= Array.MaxLength;
    }

    void CheckSize(int rows)
    {
        for (int c = 0; c < _rowBytes.Length; c++)
            if ((long)rows * _rowBytes[c] > Array.MaxLength)
                throw DiagnosticException.Of(TooLarge, Spec.Columns[c].Name,
                    $"{rows} steps of the column '{Spec.Columns[c].Name}' take {(long)rows * _rowBytes[c]} bytes; at most {Array.MaxLength / _rowBytes[c]} such steps fit.");
    }

    static string ColumnKey(int index) => "column_" + index.ToString(CultureInfo.InvariantCulture);

    void CheckRow(int row)
    {
        if ((uint)row >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(row), $"Row {row} is outside 0..{_count - 1}.");
    }

    void Grow(int rows)
    {
        CheckSize(rows);
        int capacity = Math.Max(rows, 4);
        if (Fits(Capacity * 2L)) capacity = Math.Max(capacity, Capacity * 2);
        var columns = new byte[_columns.Length][];
        for (int c = 0; c < columns.Length; c++)
        {
            columns[c] = new byte[capacity * _rowBytes[c]];
            Buffer.BlockCopy(_columns[c], 0, columns[c], 0, _count * _rowBytes[c]);
        }
        _columns = columns;
        Capacity = capacity;
    }
}
