using System;
using System.Collections.Generic;
using GodotRL.Data;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// Step tables of one layout, reused: the learner decodes each fragment into one, hands it to its trainer (which keeps it
/// until the next update copies it into the store) and returns it once that update has ended. Tables keep their grown
/// storage, so receiving allocates nothing once the pool holds enough.
/// </summary>
internal sealed class StepTablePool
{
    readonly Stack<StepTable> _free = new();

    public StepTablePool(StepSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        Spec = spec;
    }

    public StepSpec Spec { get; }

    public StepTable Rent() => _free.TryPop(out var table) ? table : new StepTable(Spec, 64);

    public void Return(StepTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        table.Clear();
        _free.Push(table);
    }
}
