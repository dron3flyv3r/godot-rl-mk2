using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.State;
using GodotRL.Teams;

namespace GodotRL.Algorithms;

/// <summary>Prepared worker fragments kept (not copied) until the next update adds them to the store.</summary>
internal sealed class WaitingFragments(StepSpec steps, TeamRecord? team) : IStateful
{
    readonly List<StepTable> _tables = new();

    public int Rows { get; private set; }

    public void Add(StepTable table)
    {
        team?.Added(table);
        Keep(table);
    }

    public void MoveInto(StepTable added)
    {
        foreach (var table in _tables)
        {
            int first = added.Count;
            added.Append(table);
            team?.Join(added, first);
        }
        _tables.Clear();
        Rows = 0;
    }

    void Keep(StepTable table)
    {
        _tables.Add(table);
        Rows += table.Count;
    }

    /// <summary>All waiting rows as one table, and how many each fragment has when they name team frames of their own.</summary>
    public void Save(StateWriter w)
    {
        var all = StepTable.Stored(steps, Rows);
        foreach (var table in _tables) all.Append(table);
        all.Write(w.Child("steps"));
        if (team is null) return;
        var sizes = new int[_tables.Count];
        for (int i = 0; i < sizes.Length; i++) sizes[i] = _tables[i].Count;
        w.Ints("fragments", sizes);
    }

    public void Load(StateReader r)
    {
        var saved = StepTable.Read(r.Child("steps"));
        saved.RequireSameLayout(steps);
        _tables.Clear();
        Rows = 0;
        if (team is null)
        {
            if (saved.Count > 0) Keep(saved);
            return;
        }
        int first = 0;
        foreach (int size in r.Ints("fragments"))
        {
            var rows = new int[size];
            for (int i = 0; i < size; i++) rows[i] = first + i;
            var table = StepTable.Stored(steps, size);
            table.Gather(saved, rows);
            Keep(table);
            first += size;
        }
    }
}
