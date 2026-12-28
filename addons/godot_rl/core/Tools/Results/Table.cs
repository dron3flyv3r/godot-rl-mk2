using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace GodotRL.Tools;

/// <summary>
/// A table in the form the page draws, whatever its rows were made from. A cell is a number, a bool or a text, a <see cref="TableCell"/> for one with a colour or a format,
/// or a <see cref="Histogram"/>, which is drawn small.
/// </summary>
public abstract record Table : Result, IPickable
{
    public abstract IReadOnlyList<string> Titles { get; }
    public abstract int RowCount { get; }
    public abstract object Cell(int row, int column);
    /// <summary>The option a click on a row sets, by property name; null when rows cannot be clicked.</summary>
    public abstract string? PickedOption { get; }
    /// <summary>What a click on <paramref name="row"/> sets the option to.</summary>
    public abstract object? PickedValue(int row);
    public abstract object? ChosenValue { get; }
    int IPickable.PickCount => RowCount;
}

public sealed record Table<T>(IReadOnlyList<T> Rows, params IReadOnlyList<(string Title, Func<T, object> Value)> Columns) : Table
{
    ItemPick? Pick { get; init; }

    public override IReadOnlyList<string> Titles => [.. Columns.Select(column => column.Title)];
    public override int RowCount => Rows.Count;
    public override object Cell(int row, int column) => Columns[column].Value(Rows[row]);
    public override string? PickedOption => Pick?.Option;
    public override object? PickedValue(int row) => Pick?.ValueOf(row);
    public override object? ChosenValue => Pick?.Chosen;

    /// <summary>A click on a row sets <paramref name="option"/> (<c>() =&gt; Layer</c>), and the tool runs again.</summary>
    public Table<T> Picks<TValue>(Expression<Func<TValue>> option, Func<T, TValue> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return this with { Pick = ItemPick.Of(option, row => value(Rows[row])) };
    }
}
