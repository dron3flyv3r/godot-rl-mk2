using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>
/// The optional base of a controller: versions its tables and keeps per-field overrides. A subclass decides the
/// stage and its distributions and calls <see cref="Publish"/>; a table gets a new version only when its content
/// changed (an int ramp that rounds to the same value makes none). <see cref="Set"/> changes one field's draw from now
/// on, above whatever the subclass publishes. Stale and pinned episodes never reach <see cref="OnUpdate"/>: the
/// <see cref="CurriculumDriver"/> passes only those of <see cref="Current"/>.
/// <para>Saved: the version count and the overrides; a subclass saves its own state through
/// <see cref="SaveState"/>/<see cref="LoadState"/> and publishes its table again when it loads.</para>
/// </summary>
public abstract class ParamController : IParamController
{
    const string VersionKey = "version", OverridesKey = "overrides";

    readonly SortedDictionary<string, ParamDistribution> _overrides = new(StringComparer.Ordinal);
    ParamTable? _current;
    int _version;
    (StageRef Stage, string Label, ParamDistribution[] Values, IReadOnlyList<ParamTable> Revisits, double Share) _published;

    protected ParamController(FieldSchema fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        Fields = fields;
    }

    public FieldSchema Fields { get; }
    public ParamTable Current => _current ?? throw new InvalidOperationException($"{GetType().Name} published no table yet.");

    public abstract bool OnUpdate(CurriculumContext ctx);

    public virtual GoalProgress? GoalProgress => null;

    /// <summary>
    /// Makes this the current table, under the next version when its content (overrides applied) differs from the
    /// current one; <paramref name="keepVersion"/> keeps the version (a resumed controller republishing its table).
    /// True when the table changed.
    /// </summary>
    protected bool Publish(StageRef stage, string label, ParamDistribution[] values, IReadOnlyList<ParamTable>? revisits = null,
                           double revisitShare = 0, bool keepVersion = false)
    {
        ArgumentNullException.ThrowIfNull(values);
        _published = (stage, label, values, revisits ?? [], revisitShare);
        return Rebuild(keepVersion);
    }

    /// <summary>Draws <paramref name="field"/> from <paramref name="value"/> from now on (a new version); false for an unknown field.</summary>
    public bool Set(string field, ParamDistribution value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (Fields.Find(field) is null) return false;
        _overrides[field] = value;
        if (_published.Values is not null) Rebuild(keepVersion: false);
        return true;
    }

    /// <summary>Lets the subclass's own value of <paramref name="field"/> draw again.</summary>
    public bool Clear(string field)
    {
        if (!_overrides.Remove(field)) return false;
        if (_published.Values is not null) Rebuild(keepVersion: false);
        return true;
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Ints(VersionKey, [_version]);
        w.Text(OverridesKey, string.Join('\n', _overrides.Keys));
        int i = 0;
        foreach (var value in _overrides.Values)
        {
            var child = w.Child(OverridesKey + "_" + i++);
            child.Text("kind", value.Kind.Id);
            value.Write(child);
        }
        SaveState(w.Child("state"));
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _version = r.Ints(VersionKey) is [var version] ? version : 0;
        _overrides.Clear();
        string names = r.Text(OverridesKey);
        int i = 0;
        foreach (string name in names.Length == 0 ? [] : names.Split('\n'))
        {
            var child = r.Child(OverridesKey + "_" + i++);
            string id = child.Text("kind");
            if (Fields.Find(name) is { } slot && Catalog<ParamDistributionKind>.TryGet(id, out var kind))
                _overrides[name] = kind.Read(child, slot, r.Diagnostics);
            else r.Diagnostics.Warn(CurriculumCodes.ResumeChanged, name, $"The saved override of '{name}' ({id}) no longer fits; it is dropped.");
        }
        LoadState(r.Child("state"));
    }

    protected abstract void SaveState(StateWriter w);
    /// <summary>Restore the subclass's state and <see cref="Publish"/> its table (with <c>keepVersion</c>).</summary>
    protected abstract void LoadState(StateReader r);

    bool Rebuild(bool keepVersion)
    {
        var (stage, label, values, revisits, share) = _published;
        var effective = values;
        if (_overrides.Count > 0)
        {
            effective = (ParamDistribution[])values.Clone();
            foreach (var (field, value) in _overrides) effective[IndexOf(field)] = value;
        }
        var candidate = new ParamTable(stage, label, TableVersion.Controller(Math.Max(_version, 1)), Fields, effective)
        {
            Revisits = revisits, RevisitShare = share,
        };
        bool changed = _current is null || !SameContent(_current, candidate);
        if (!changed && !keepVersion) return false;
        if (_version == 0 || changed && !keepVersion) _version++;
        _current = candidate.WithVersion(TableVersion.Controller(_version));
        return changed;
    }

    int IndexOf(string field)
    {
        var slots = Fields.Slots;
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].Name == field) return i;
        throw new ArgumentException($"No field '{field}'.", nameof(field));
    }

    /// <summary>Same stage, label, revisits and draws: every distribution writes the same bytes.</summary>
    static bool SameContent(ParamTable a, ParamTable b) => Bytes(a).AsSpan().SequenceEqual(Bytes(b));

    static byte[] Bytes(ParamTable table)
    {
        var w = new StateWriter();
        table.WithVersion(TableVersion.Controller(1)).Write(w);
        return w.ToBytes();
    }
}
