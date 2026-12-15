using System;
using System.Collections.Generic;
using GodotRL.Observations;

namespace GodotRL.Keys;

/// <summary>Which branch of a network a head (or an emitted node) belongs to.</summary>
public enum BranchGroup : byte { Shared = 0, Actor = 1, Critic = 2 }

/// <summary>A named network output declared by an algorithm.</summary>
public sealed class Head : Key
{
    public Head(string name, int size = 0, bool exported = false, bool stored = false,
                BranchGroup branch = BranchGroup.Actor, IReadOnlyList<ObservationKey>? extraInputs = null,
                string? label = null) : base(name, label)
    {
        if (size < 0) throw new ArgumentOutOfRangeException(nameof(size));
        Size = size;
        Exported = exported;
        Stored = stored;
        Branch = branch;
        ExtraInputs = extraInputs ?? Array.Empty<ObservationKey>();
        Column = new StepColumn<float>("head/" + name, width: size);
    }

    /// <summary>Values per row; 0 means the action layout sets it.</summary>
    public int Size { get; }
    /// <summary>Written to the .rlmodel; only exported heads and their ancestors reach inference.</summary>
    public bool Exported { get; }
    /// <summary>The value computed while acting is kept per step, in <see cref="Column"/>.</summary>
    public bool Stored { get; }
    public BranchGroup Branch { get; }
    public IReadOnlyList<ObservationKey> ExtraInputs { get; }
    public StepColumn<float> Column { get; }
}
