using System;
using System.Collections.Generic;
using System.Text.Json;
using GodotRL.Diagnostics;

namespace GodotRL.Actions;

/// <summary>A branch's space; a head serves one. Mirrored as <c>RLActionBranch.ActionBranchKind</c>.</summary>
public enum ActionBranchKind : byte { Discrete = 0, Continuous = 1 }

/// <summary>One action branch: name, kind, size (choices or values), range, labels, and its head once resolved.</summary>
public sealed class ActionBranch : IEquatable<ActionBranch>
{
    ActionBranch(string? name, ActionBranchKind kind, int size, ContinuousRange range, IReadOnlyList<string>? labels, ActionHeadKind? head)
    {
        Name = name;
        Kind = kind;
        Size = size;
        Range = range;
        Labels = labels;
        Head = head;
    }

    public string? Name { get; }
    public ActionBranchKind Kind { get; }
    /// <summary>Choices (discrete) or values (continuous).</summary>
    public int Size { get; }
    public ContinuousRange Range { get; }
    public IReadOnlyList<string>? Labels { get; }
    /// <summary>Null until <see cref="ActionSpec.ResolveHeads"/> picks one, or chosen with <see cref="With{THead}"/>.</summary>
    public ActionHeadKind? Head { get; }

    public static ActionBranch Discrete(string? name, int choices, IReadOnlyList<string>? labels = null) =>
        choices >= 1 ? new(name, ActionBranchKind.Discrete, choices, default, labels, null)
                     : throw new ArgumentOutOfRangeException(nameof(choices));

    public static ActionBranch Continuous(string? name, int size, ContinuousRange range) =>
        size >= 1 ? new(name, ActionBranchKind.Continuous, size, range, null, null)
                  : throw new ArgumentOutOfRangeException(nameof(size));

    /// <summary>This branch with the head kind <typeparamref name="THead"/> from the catalog.</summary>
    public ActionBranch With<THead>() where THead : ActionHeadKind => With(Discovery.Catalog<ActionHeadKind>.Of<THead>());

    public ActionBranch With(ActionHeadKind head) => new(Name, Kind, Size, Range, Labels, head);

    public bool Equals(ActionBranch? other) => throw new NotImplementedException();
    public override bool Equals(object? obj) => obj is ActionBranch b && Equals(b);
    public override int GetHashCode() => throw new NotImplementedException();
}

/// <summary>A behavior's action branches, in order.</summary>
public sealed class ActionSpec : IEquatable<ActionSpec>
{
    public static readonly DiagnosticCode NoHead = new("actions.no_head");
    public static readonly DiagnosticCode HeadKindMismatch = new("actions.head_kind_mismatch");
    public static readonly DiagnosticCode HeadLacksCaps = new("actions.head_lacks_caps");
    public static readonly DiagnosticCode Unresolved = new("actions.unresolved");

    public ActionSpec(params ActionBranch[] branches) => Branches = branches;

    public IReadOnlyList<ActionBranch> Branches { get; }

    /// <summary>Built once when every branch has a head; cached.</summary>
    public ActionLayout Layout => throw new NotImplementedException();

    /// <summary>
    /// Every branch with a head: a chosen one is checked against <paramref name="required"/>; otherwise the
    /// catalog's default head of the lowest rank that has the capabilities.
    /// </summary>
    public ActionSpec ResolveHeads(HeadCaps required, DiagnosticList diagnostics) => throw new NotImplementedException();

    public bool Equals(ActionSpec? other) => throw new NotImplementedException();
    public override bool Equals(object? obj) => obj is ActionSpec s && Equals(s);
    public override int GetHashCode() => throw new NotImplementedException();

    /// <summary>The header form: <c>[{"name", "kind", "head", "size", "low", "high", "labels"}]</c>.</summary>
    public void WriteJson(Utf8JsonWriter w) => throw new NotImplementedException();
    public static ActionSpec ReadJson(JsonElement json, DiagnosticList diagnostics) => throw new NotImplementedException();
}
