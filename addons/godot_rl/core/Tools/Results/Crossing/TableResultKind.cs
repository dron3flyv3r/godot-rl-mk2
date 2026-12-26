using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GodotRL.Discovery;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>Any <see cref="Table{T}"/>. One whose rows can be clicked is held, so a click finds the value it picks.</summary>
public sealed class TableResultKind : ResultKind<Table>
{
    [GdMirror("res://addons/godot_rl/editor/tools/results/table_result.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Titles = "titles", Rows = "rows";
    }

    public override string Id => "table";
    public override string Label => "Table";

    internal override Dictionary<string, object> Fields(Table result, ResultTree tree)
    {
        int columns = result.Titles.Count;
        var fields = new Dictionary<string, object>
        {
            [Keys.Titles] = new List<object>(result.Titles),
            [Keys.Rows] = new List<object>(Enumerable.Range(0, result.RowCount).Select(row =>
                new List<object>(Enumerable.Range(0, columns).Select(column => Plain(result.Cell(row, column)))))),
        };
        if (result.PickedOption is not null) fields[ResultTree.Keys.Held] = tree.Hold(result);
        return fields;
    }

    /// <summary>Numbers and bools stay what they are, so the page can sort and align them; anything else is its text.</summary>
    static object Plain(object? cell) => cell switch
    {
        null => "",
        string or bool or long or double => cell,
        float number => (double)number,
        sbyte or byte or short or ushort or int or uint => Convert.ToInt64(cell, CultureInfo.InvariantCulture),
        ulong or decimal => Convert.ToDouble(cell, CultureInfo.InvariantCulture),
        Enum choice => KeyName.WordsOf(choice.ToString()),
        IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
        _ => cell.ToString() ?? "",
    };
}
