using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.State;

namespace GodotRL.Algorithms;

/// <summary>Prepared worker fragments kept (not copied) until the next update adds them to the store.</summary>
internal sealed class WaitingFragments(StepSpec steps) : IStateful
{
    readonly List<StepTable> _tables = new();

    public int Rows { get; private set; }

    public void Add(StepTable table)
    {
        _tables.Add(table);
        Rows += table.Count;
    }

    public void MoveInto(StepTable added)
    {
        foreach (var table in _tables) added.Append(table);
        _tables.Clear();
        Rows = 0;
    }

    /// <summary>All waiting rows as one table.</summary>
    public void Save(StateWriter w)
    {
        var all = new StepTable(steps, Rows);
        foreach (var table in _tables) all.Append(table);
        all.Write(w.Child("steps"));
    }

    public void Load(StateReader r)
    {
        var saved = StepTable.Read(r.Child("steps"));
        saved.RequireSameLayout(steps);
        _tables.Clear();
        Rows = 0;
        if (saved.Count > 0) Add(saved);
    }
}
