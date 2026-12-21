using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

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

    internal ActionBranch WithoutHead() => Head is null ? this : new(Name, Kind, Size, Range, Labels, null);

    public bool Equals(ActionBranch? other) =>
        other is not null
        && Name == other.Name
        && Kind == other.Kind
        && Size == other.Size
        && Range == other.Range
        && SameLabels(Labels, other.Labels)
        && Head?.Id == other.Head?.Id;

    public override bool Equals(object? obj) => obj is ActionBranch b && Equals(b);
    public override int GetHashCode() => HashCode.Combine(Name, Kind, Size, Range, Head?.Id);

    static bool SameLabels(IReadOnlyList<string>? a, IReadOnlyList<string>? b) =>
        a is null || b is null ? a is null && b is null : a.SequenceEqual(b, StringComparer.Ordinal);
}

/// <summary>A behavior's action branches, in order.</summary>
public sealed class ActionSpec : IEquatable<ActionSpec>
{
    public static readonly DiagnosticCode NoHead = new("actions.no_head", Severity.Error,
        "No action head serves one of the actions: the head named is not in this build, or none fits the algorithm.",
        "Use an action kind the algorithm trains, or name a head that exists in this build (a model made with an extension needs that extension).");
    public static readonly DiagnosticCode HeadKindMismatch = new("actions.head_kind_mismatch", Severity.Error,
        "An action head is set for a kind of action it does not serve (a choice head on a range action, or the other way round).",
        "Pick an action head made for that kind of action, or leave the head to the default.");
    public static readonly DiagnosticCode HeadLacksCaps = new("actions.head_lacks_caps", Severity.Error,
        "The algorithm needs an action head that can do more than the one picked for an action.",
        "Leave the action head to the default for this algorithm, or pick a head that the algorithm supports.");
    public static readonly DiagnosticCode Unresolved = new("actions.unresolved", Severity.Error,
        "An action branch has no action head when its layout is built.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");
    public static readonly DiagnosticCode BadBranch = new("actions.bad_branch", Severity.Error,
        "An action branch in a model or config is malformed (no kind, no positive size, or a range without numbers).",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    ActionLayout? _layout;

    public ActionSpec(params ActionBranch[] branches) => Branches = branches;

    public IReadOnlyList<ActionBranch> Branches { get; }

    /// <summary>Built once when every branch has a head; cached.</summary>
    public ActionLayout Layout => _layout ??= new ActionLayout(this);

    /// <summary>
    /// Every branch with a head: a chosen one is checked against <paramref name="required"/>; otherwise the
    /// catalog's default head of the lowest rank that has the capabilities.
    /// </summary>
    public ActionSpec ResolveHeads(HeadCaps required, DiagnosticList diagnostics)
    {
        var resolved = new ActionBranch[Branches.Count];
        for (int i = 0; i < resolved.Length; i++)
        {
            var branch = Branches[i];
            var head = branch.Head is { } chosen
                ? Checked(chosen, branch, required, PathOf(branch, i), diagnostics)
                : DefaultHead(branch, required, PathOf(branch, i), diagnostics);
            resolved[i] = head is null ? branch.WithoutHead() : branch.With(head);
        }
        return new ActionSpec(resolved);
    }

    static ActionHeadKind? Checked(ActionHeadKind head, ActionBranch branch, HeadCaps required, string path, DiagnosticList diagnostics)
    {
        if (!Serves(head, branch.Kind))
        {
            diagnostics.Error(HeadKindMismatch, path,
                $"The action head '{head.Id}' does not serve {branch.Kind.ToString().ToLowerInvariant()} branches.");
            return null;
        }
        if (!HasCaps(head, required))
        {
            diagnostics.Error(HeadLacksCaps, path,
                $"The algorithm needs an action head with {required & ~head.Caps}; '{head.Id}' has {head.Caps}.");
            return null;
        }
        head.Check(branch, diagnostics);
        return head;
    }

    static ActionHeadKind? DefaultHead(ActionBranch branch, HeadCaps required, string path, DiagnosticList diagnostics)
    {
        ActionHeadKind? best = null;
        int bestRank = int.MaxValue;
        foreach (var head in Catalog<ActionHeadKind>.All)
        {
            if (head.DefaultRank(branch.Kind) is not int rank || rank >= bestRank) continue;
            if (!Serves(head, branch.Kind) || !HasCaps(head, required)) continue;
            best = head;
            bestRank = rank;
        }
        if (best is null)
        {
            diagnostics.Error(NoHead, path,
                $"No default action head serves {branch.Kind.ToString().ToLowerInvariant()} branches with {required}.");
            return null;
        }
        best.Check(branch, diagnostics);
        return best;
    }

    static bool Serves(ActionHeadKind head, ActionBranchKind kind) =>
        head.Caps.HasFlag(HeadCaps.Discrete) == (kind == ActionBranchKind.Discrete);

    static bool HasCaps(ActionHeadKind head, HeadCaps required) => (head.Caps & required) == required;

    internal static string PathOf(ActionBranch branch, int index) =>
        "actions." + (string.IsNullOrEmpty(branch.Name) ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : branch.Name);

    public bool Equals(ActionSpec? other) => other is not null && Branches.SequenceEqual(other.Branches);
    public override bool Equals(object? obj) => obj is ActionSpec s && Equals(s);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var branch in Branches) hash.Add(branch);
        return hash.ToHashCode();
    }

    /// <summary>The header form: <c>[{"name", "kind", "head", "size", "low", "high", "labels"}]</c>.</summary>
    public void WriteJson(Utf8JsonWriter w)
    {
        w.WriteStartArray();
        foreach (var branch in Branches)
        {
            w.WriteStartObject();
            w.WriteString("name", branch.Name ?? "");
            w.WriteString("kind", KindName(branch.Kind));
            if (branch.Head is { } head) w.WriteString("head", head.Id);
            w.WriteNumber("size", branch.Size);
            if (branch.Kind == ActionBranchKind.Continuous)
            {
                w.WriteNumber("low", branch.Range.Low);
                w.WriteNumber("high", branch.Range.High);
            }
            else if (branch.Labels is { } labels)
            {
                w.WriteStartArray("labels");
                foreach (var label in labels) w.WriteStringValue(label);
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    public static ActionSpec ReadJson(JsonElement json, DiagnosticList diagnostics)
    {
        if (json.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Error(BadBranch, "actions", "The actions must be a list of branches.");
            return new ActionSpec();
        }
        var branches = new List<ActionBranch>();
        int index = 0;
        foreach (var entry in json.EnumerateArray())
        {
            if (ReadBranch(entry, $"actions[{index}]", diagnostics) is { } branch) branches.Add(branch);
            index++;
        }
        return new ActionSpec(branches.ToArray());
    }

    static ActionBranch? ReadBranch(JsonElement json, string path, DiagnosticList diagnostics)
    {
        if (json.ValueKind != JsonValueKind.Object
            || !TryString(json, "kind", out var kindName)
            || !json.TryGetProperty("size", out var sizeJson) || !sizeJson.TryGetInt32(out int size) || size < 1)
        {
            diagnostics.Error(BadBranch, path, "A branch needs a kind and a positive size.");
            return null;
        }
        string? name = TryString(json, "name", out var n) && n.Length > 0 ? n : null;
        ActionBranch branch;
        switch (kindName)
        {
            case "discrete":
                branch = ActionBranch.Discrete(name, size, ReadLabels(json));
                break;
            case "continuous":
                if (!TryFloat(json, "low", out float low) || !TryFloat(json, "high", out float high))
                {
                    diagnostics.Error(BadBranch, path, "A continuous branch needs numbers 'low' and 'high'.");
                    return null;
                }
                branch = ActionBranch.Continuous(name, size, new ContinuousRange(low, high));
                break;
            default:
                diagnostics.Error(BadBranch, path, $"Unknown branch kind '{kindName}' (discrete or continuous).");
                return null;
        }
        if (!TryString(json, "head", out var headId)) return branch;
        if (Catalog<ActionHeadKind>.TryGet(headId, out var head)) return branch.With(head);
        diagnostics.Error(NoHead, path, $"The action head '{headId}' is not in this build.");
        return branch;
    }

    static string[]? ReadLabels(JsonElement json) =>
        json.TryGetProperty("labels", out var labels) && labels.ValueKind == JsonValueKind.Array
            ? labels.EnumerateArray().Select(l => l.GetString() ?? "").ToArray()
            : null;

    static bool TryString(JsonElement json, string key, out string value)
    {
        value = json.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()! : "";
        return p.ValueKind == JsonValueKind.String;
    }

    static bool TryFloat(JsonElement json, string key, out float value)
    {
        value = 0f;
        return json.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetSingle(out value);
    }

    static string KindName(ActionBranchKind kind) => kind == ActionBranchKind.Discrete ? "discrete" : "continuous";
}
