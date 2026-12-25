using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Observations;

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

    /// <summary>Marks a column's image ranges in <see cref="Layout"/>; a layout without images reads as it always did.</summary>
    const string ImagesTag = "u8@";

    readonly List<StepColumn> _columns = new();
    readonly List<int> _widths = new();
    readonly List<int> _elementSizes = new();
    readonly List<RowPacking?> _packings = new();
    readonly ObservationSpec? _observation;
    string? _layout;

    public StepSpec() { }

    /// <summary>
    /// The layout of a behavior's steps: its columns of observations (<see cref="StepColumn.HoldsObservation"/>) are as wide
    /// as <paramref name="observation"/>, and stored steps keep the images in them as bytes.
    /// </summary>
    public StepSpec(ObservationSpec observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        _observation = observation;
    }

    public IReadOnlyList<StepColumn> Columns => _columns;

    /// <summary>
    /// Adds a column (again: no-op when the width agrees). A spec-width column needs <paramref name="width"/>, unless it holds
    /// observations and the spec was made for a behavior's.
    /// </summary>
    public void Add(StepColumn column, int? width = null)
    {
        ArgumentNullException.ThrowIfNull(column);
        if (!column.HoldsObservation || _observation is null) Add(column, ResolveWidth(column, width), packing: null);
        else if (width is null || width == _observation.TotalSize) Add(column, _observation.TotalSize, RowPacking.Of(_observation));
        else throw DiagnosticException.Of(WidthUnresolved, column.Name,
            $"The column '{column.Name}' holds observations of {_observation.TotalSize} values, not {width}.");
    }

    /// <summary>Adds a column of <paramref name="copies"/> flat observations of <paramref name="observation"/> after each other.</summary>
    internal void Add(StepColumn<float> column, ObservationSpec observation, int copies) =>
        Add(column, ResolveWidth(column, copies * observation.TotalSize), RowPacking.Of(observation, copies));

    void Add(StepColumn column, int resolved, RowPacking? packing)
    {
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
        _packings.Add(packing);
    }

    /// <summary>A column stored flat with a per-row offset (variable-size observations). Refused until a table can store one.</summary>
    public void AddRagged(StepColumn column) =>
        throw DiagnosticException.Of(RaggedUnsupported, column.Name, "Ragged columns (variable-size observations) are not supported yet.");

    public int WidthOf(StepColumn column) => _widths[RequireIndex(column)];
    public bool Has(StepColumn column) => IndexOf(column) >= 0;
    public bool IsFrozen { get; private set; }
    public void Freeze() => IsFrozen = true;

    /// <summary>Column names, widths and image ranges, checked once when a fragment or checkpoint is read.</summary>
    public string Layout => _layout ??= BuildLayout();

    internal int Count => _columns.Count;
    internal int WidthAt(int index) => _widths[index];
    /// <summary>Bytes of a row whose values are all readable in place.</summary>
    internal int RowBytesAt(int index) => _widths[index] * _elementSizes[index];
    /// <summary>How stored steps keep the column's rows; null when they are kept as they are.</summary>
    internal RowPacking? PackingAt(int index) => _packings[index];
    internal int StoredRowBytesAt(int index) => _packings[index]?.RowBytes ?? RowBytesAt(index);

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
            if (_packings[i] is { } packing) layout.Append(':').Append(ImagesTag).Append(packing.Layout);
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
                RowPacking? packing = null;
                if (parts.Length is not (3 or 4) || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int width) || width < 1
                    || ColumnElement.ColumnOf(parts[1], parts[0], width) is not { } column
                    || (parts.Length == 4 && (packing = PackingOf(column, parts[3])) is null))
                    throw DiagnosticException.Of(StepTable.LayoutMismatch, entry, $"'{entry}' is not a column of a step table layout.");
                spec.Add(column, width, packing);
            }
        spec.Freeze();
        return spec;
    }

    static RowPacking? PackingOf(StepColumn column, string images) =>
        column is StepColumn<float> { Width: { } width } && images.StartsWith(ImagesTag, StringComparison.Ordinal)
            ? RowPacking.Parse(images[ImagesTag.Length..], width) : null;
}
