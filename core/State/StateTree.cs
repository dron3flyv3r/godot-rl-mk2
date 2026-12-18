using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.Optim;

namespace GodotRL.State;

/// <summary>
/// Named registry of stateful parts under explicit stable names. Checkpoints, preflight and worker sync
/// all save and load through it.
/// </summary>
public sealed class StateTree : IStateful
{
    public static readonly DiagnosticCode Duplicate = new("state.duplicate", Severity.Error,
        "A saved-state entry is written or registered twice.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");
    public static readonly DiagnosticCode Unregistered = new("state.unregistered", Severity.Warning,
        "A part of training holds state that is not in the state tree, so it would not be saved.",
        "Add it to the state tree, or mark the field [NotSaved] (in code that extends GodotRL).");

    readonly List<(string Name, IStateful Part, bool Optional)> _parts = new();
    List<(string Path, ISyncedStatistic Statistic)>? _synced;

    /// <summary>Registers <paramref name="part"/> and returns it, so registration is one expression.</summary>
    public T Add<T>(string stableName, T part, bool optional = false) where T : IStateful
    {
        ArgumentNullException.ThrowIfNull(part);
        StateBlob.CheckName(stableName);
        foreach (var (name, _, _) in _parts)
            if (name == stableName) throw DiagnosticException.Of(Duplicate, stableName, $"'{stableName}' is already in this state tree.");
        _parts.Add((stableName, part, optional));
        _synced = null;
        return part;
    }

    /// <summary>A sub-tree, itself a part.</summary>
    public StateTree Child(string stableName) => Add(stableName, new StateTree());

    /// <summary>True when every part is a sub-tree that saves nothing (a module with no state): such a tree writes nothing.</summary>
    public bool SavesNothing
    {
        get
        {
            foreach (var (_, part, _) in _parts)
                if (part is not StateTree { SavesNothing: true }) return false;
            return true;
        }
    }

    /// <summary>Every part that merges across processes, with its path; walked once and cached.</summary>
    public IEnumerable<(string Path, ISyncedStatistic Statistic)> Synced
    {
        get
        {
            if (_synced is null)
            {
                _synced = new();
                CollectSynced("", _synced);
            }
            return _synced;
        }
    }

    void CollectSynced(string prefix, List<(string, ISyncedStatistic)> into)
    {
        foreach (var (name, part, _) in _parts)
        {
            if (part is ISyncedStatistic statistic) into.Add((prefix + name, statistic));
            if (part is StateTree child) child.CollectSynced(prefix + name + "/", into);
        }
    }

    /// <summary>Each part under <c>w.Child(name)</c>, in registration order.</summary>
    public void Save(StateWriter w)
    {
        foreach (var (name, part, _) in _parts) part.Save(w.Child(name));
    }

    /// <summary>
    /// Each part from its subtree. A missing subtree is <c>state.missing</c> (a warning for optional parts, which keep their
    /// fresh state), except a sub-tree that holds nothing to save (<see cref="SavesNothing"/>): it writes nothing, so
    /// nothing is missing. The outermost tree of a read reports unread keys and throws once if anything was wrong.
    /// </summary>
    public void Load(StateReader r)
    {
        r.Depth++;
        try
        {
            foreach (var (name, part, optional) in _parts)
            {
                if (!r.HasChild(name))
                {
                    if (part is StateTree { SavesNothing: true }) continue;
                    if (optional) r.Diagnostics.Warn(StateReader.Missing, r.PathOf(name), "Not in the saved state; it keeps its fresh state.");
                    else r.Diagnostics.Error(StateReader.Missing, r.PathOf(name), "Not in the saved state.");
                    continue;
                }
                part.Load(r.Child(name));
            }
        }
        finally
        {
            r.Depth--;
        }
        if (r.Depth > 0) return;
        r.ReportUnread();
        r.Diagnostics.ThrowIfErrors();
    }

    /// <summary>Reports fields of <paramref name="owner"/> that hold a module, optimizer or stateful part not in this tree.</summary>
    public void CheckRegistered(object owner, string ownerName, DiagnosticList diagnostics)
    {
        var registered = new HashSet<object>(ReferenceEqualityComparer.Instance);
        CollectParts(registered);
        foreach (var field in PartFields.Of(owner.GetType()))
        {
            var value = field.GetValue(owner);
            if (value is null || registered.Contains(value)) continue;
            diagnostics.Warn(Unregistered, ownerName + "." + field.Name,
                $"{field.Name} holds a {value.GetType().Name} that is not in the state tree: it would not be saved. " +
                "Add it to the tree, or mark the field [NotSaved].");
        }
    }

    void CollectParts(HashSet<object> into)
    {
        foreach (var (_, part, _) in _parts)
        {
            into.Add(part);
            if (part is StateTree child) child.CollectParts(into);
        }
    }

    /// <summary>Per type, the instance fields that can hold a saved part, reflected once.</summary>
    static class PartFields
    {
        static readonly ConcurrentDictionary<Type, FieldInfo[]> Cache = new();

        public static FieldInfo[] Of(Type type) => Cache.GetOrAdd(type, Scan);

        static FieldInfo[] Scan(Type type)
        {
            var fields = new List<FieldInfo>();
            for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (IsPart(f.FieldType) && !f.IsDefined(typeof(NotSavedAttribute))) fields.Add(f);
            return fields.ToArray();
        }

        static bool IsPart(Type type) =>
            typeof(NN.Module).IsAssignableFrom(type) || typeof(Optimizer).IsAssignableFrom(type) || typeof(IStateful).IsAssignableFrom(type);
    }
}
