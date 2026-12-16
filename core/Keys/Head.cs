using System;
using System.Collections.Generic;
using GodotRL.Observations;

namespace GodotRL.Keys;

/// <summary>Which branch of a network a head (or an emitted node) belongs to.</summary>
public enum BranchGroup : byte { Shared = 0, Actor = 1, Critic = 2 }

/// <summary>A named network output declared by an algorithm.</summary>
public sealed class Head : Key
{
    /// <summary>A head of <paramref name="size"/> values per row (a value head: 1).</summary>
    public Head(string name, int size, bool exported = false, bool stored = false,
                BranchGroup branch = BranchGroup.Actor, IReadOnlyList<ObservationKey>? extraInputs = null,
                string? label = null) : this(name, (int?)size, exported, stored, branch, extraInputs, label)
    {
        if (size < 1) throw new ArgumentOutOfRangeException(nameof(size), "A head has at least one value; use Head.FromActions for a policy head.");
    }

    Head(string name, int? size, bool exported, bool stored, BranchGroup branch,
         IReadOnlyList<ObservationKey>? extraInputs, string? label) : base(name, label)
    {
        Size = size;
        Exported = exported;
        Stored = stored;
        Branch = branch;
        ExtraInputs = extraInputs ?? Array.Empty<ObservationKey>();
        Column = StepColumn<float>.Derived("head/" + name, size, Label);
    }

    /// <summary>A head whose row is the action layout's parameter row (a policy head; DQN's Q values).</summary>
    public static Head FromActions(string name, bool exported = false, bool stored = false,
                                   BranchGroup branch = BranchGroup.Actor, string? label = null) =>
        new(name, null, exported, stored, branch, null, label);

    /// <summary>Values per row; null when the action layout sets it (<see cref="FromActions"/>).</summary>
    public int? Size { get; }
    /// <summary>Written to the .rlmodel; only exported heads and their ancestors reach inference.</summary>
    public bool Exported { get; }
    /// <summary>The value computed while acting is kept per step, in <see cref="Column"/>.</summary>
    public bool Stored { get; }
    public BranchGroup Branch { get; }
    /// <summary>Network inputs the head reads besides the observation (a Q head reads the action).</summary>
    public IReadOnlyList<ObservationKey> ExtraInputs { get; }
    public StepColumn<float> Column { get; }
    internal override Key[] DerivedKeys => [Column];
}
