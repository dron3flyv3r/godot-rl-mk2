using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Keys;

/// <summary>
/// The only route from a name back to a declared key, for file readers, wire decoders and the
/// GDScript and editor bridges. Built once by scanning <c>static readonly</c> key fields (and the keys
/// derived from them: <c>knob/…</c>, <c>reward/…</c>, <c>head/…</c>, <c>setting/…</c>).
/// </summary>
public static class KeyIndex
{
    public static readonly DiagnosticCode InvalidName = new("key.invalid_name", Severity.Error,
        "A key's name (a metric, reward source or other key) is not lowercase snake_case segments split by '/'.",
        "Rename it, for example &\"coin\" or &\"game/coins_found\".");
    public static readonly DiagnosticCode ConflictingDeclaration = new("key.conflicting_declaration", Severity.Error,
        "Two places declare a key (metric, reward source, setting…) with the same name.",
        "Declare each key once and share it.");
    public static readonly DiagnosticCode MissingOwner = new("key.missing_owner", Severity.Warning,
        "A key declared outside the plugin has no owner prefix, so it could clash with the plugin's keys.",
        "Give it an owner, for example 'lab.my_key' (in code that extends GodotRL).");
    public static readonly DiagnosticCode GenericDeclaration = new("key.generic_declaration", Severity.Error,
        "A key (a diagnostic code, metric or other key) is declared on a generic type, so the index cannot find it.",
        "Declare it on a non-generic class (for example a static 'Codes' class beside the generic type) and use it from there.");

    static readonly object Gate = new();
    static volatile Snapshot? _snapshot;
    static readonly ConcurrentDictionary<string, Metric> RuntimeMetrics = new(StringComparer.Ordinal);
    static readonly ConcurrentDictionary<string, RewardSource> RuntimeRewardSources = new(StringComparer.Ordinal);

    static KeyIndex() => AppDomain.CurrentDomain.AssemblyLoad += (_, e) =>
    {
        if (e.LoadedAssembly.IsDefined(typeof(GodotRLExtensionAttribute))) _snapshot = null;
    };

    /// <summary>Everything the last scan found wrong.</summary>
    public static DiagnosticList Problems => Current.Problems;

    /// <summary>
    /// Every key of kind <typeparamref name="TKey"/> declared as a static readonly field (derived keys left out):
    /// <see cref="Std"/>'s first, then by declaring type; each type's in declaration order.
    /// </summary>
    public static IReadOnlyList<TKey> Declared<TKey>() where TKey : Key => Current.Declared<TKey>();

    /// <summary>True when the plugin itself declares <paramref name="key"/> (not a game or an outside extension).</summary>
    public static bool IsBuiltin(Key key) => Current.Builtin.Contains(key);

    /// <summary>The declared key of kind <typeparamref name="TKey"/> with this name, or null.</summary>
    public static TKey? Find<TKey>(string name) where TKey : Key => Current.Find<TKey>(name);

    /// <summary>
    /// The declared metric, or an undeclared one created once and cached by name: in
    /// <paramref name="groupIfUndeclared"/> (a <c>metrics.bin</c> reader passes the header's group).
    /// Metrics built at run time (<c>param/&lt;field&gt;</c> of a curriculum, <c>game/…</c>) resolve here too.
    /// An invalid name is a <see cref="DiagnosticException"/> with <see cref="InvalidName"/>.
    /// </summary>
    public static Metric ResolveMetric(string name, MetricGroup groupIfUndeclared = MetricGroup.Game) =>
        ResolveMetric(name, groupIfUndeclared, Reduce.Mean, MetricFormat.Number);

    /// <summary>
    /// As <see cref="ResolveMetric(string, MetricGroup)"/>, an undeclared metric created with this metadata (a GDScript
    /// <c>RLMetric</c>, a <c>metrics.bin</c> header, a worker's records). The first metadata of a name wins: a caller that
    /// gets back another <see cref="Metric.Reduce"/> or <see cref="Metric.Format"/> than it asked for has a conflict.
    /// </summary>
    public static Metric ResolveMetric(string name, MetricGroup groupIfUndeclared, Reduce reduce, MetricFormat format, string? label = null) =>
        Find<Metric>(name) ?? RuntimeMetrics.GetOrAdd(name,
            static (n, meta) => Checked(n, () => new Metric(n, meta.Group, meta.Format, meta.Reduce, meta.Label)),
            (Group: groupIfUndeclared, Format: format, Reduce: reduce, Label: string.IsNullOrEmpty(label) ? null : label));

    /// <summary>The declared reward source, or an undeclared one cached by name (episode summaries off the wire, GDScript sources).</summary>
    public static RewardSource ResolveRewardSource(string name) =>
        Find<RewardSource>(name) ?? RuntimeRewardSources.GetOrAdd(name, static n => Checked(n, () => new RewardSource(n)));

    /// <summary>A private index over explicit types (tests that need conflicting or badly named declarations).</summary>
    internal static Snapshot BuildFrom(IEnumerable<Type> types) => Build(types);

    static T Checked<T>(string name, Func<T> create) where T : Key
    {
        try { return create(); }
        catch (ArgumentException e) { throw DiagnosticException.Of(InvalidName, name, e.Message); }
    }

    static Snapshot Current
    {
        get
        {
            var s = _snapshot;
            if (s is not null) return s;
            lock (Gate)
            {
                s = _snapshot ?? Build(Catalog.ExtensionTypes(exportedOnly: false));
                _snapshot = s;
                return s;
            }
        }
    }

    static Snapshot Build(IEnumerable<Type> types)
    {
        var problems = new DiagnosticList();
        var byName = new Dictionary<string, List<Key>>(StringComparer.Ordinal);
        var declaredBy = new Dictionary<Key, string>(ReferenceEqualityComparer.Instance);
        var declared = new List<(Key Key, Type Type, FieldInfo Field)>();

        foreach (var type in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
            foreach (var field in KeyFieldsOf(type))
            {
                if (type.IsGenericTypeDefinition)
                {
                    problems.Error(GenericDeclaration, $"{type.FullName}.{field.Name}",
                        $"'{type.Name}' is generic: declare '{field.Name}' on a non-generic class.");
                    continue;
                }
                string where = $"{type.FullName}.{field.Name}";
                Key? key;
                try { key = (Key?)field.GetValue(null); }
                catch (Exception e)
                {
                    problems.Error(InvalidName, where, Inner(e).Message);
                    continue;
                }
                if (key is null) continue;
                if (!Catalog.IsBuiltinType(type) && !key.IsGameFacing && !KeyName.HasOwner(key.Name))
                    problems.Warn(MissingOwner, where,
                        $"'{key.Name}' is declared outside the plugin; give it an owner ('lab.{key.Name}') so it cannot clash.");
                declared.Add((key, type, field));
                Add(key, where, reportConflict: !key.IsGameFacing);
                foreach (var derived in key.DerivedKeys) Add(derived, where, reportConflict: false);
            }

        var inOrder = declared
            .OrderBy(d => IsStd(d.Type) ? 0 : 1).ThenBy(d => IsStd(d.Type) ? d.Type.MetadataToken : 0)
            .ThenBy(d => d.Type.FullName, StringComparer.Ordinal).ThenBy(d => d.Field.MetadataToken)
            .Select(d => d.Key).Distinct(ReferenceEqualityComparer.Instance).Cast<Key>().ToArray();
        var builtin = declared.Where(d => Catalog.IsBuiltinType(d.Type)).Select(d => d.Key).ToFrozenSet();
        return new Snapshot(byName.ToFrozenDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.Ordinal), inOrder, builtin, problems);

        void Add(Key key, string where, bool reportConflict)
        {
            if (!byName.TryGetValue(key.Name, out var keys)) byName[key.Name] = keys = new List<Key>(1);
            foreach (var known in keys)
            {
                if (ReferenceEquals(known, key)) return;
                if (known.GetType() != key.GetType()) continue;
                if (reportConflict)
                    problems.Error(ConflictingDeclaration, where,
                        $"{key.GetType().Name} '{key.Name}' is also declared by {declaredBy[known]}; declare it once and share it.");
                return;
            }
            keys.Add(key);
            declaredBy[key] = where;
        }
    }

    static bool IsStd(Type type)
    {
        while (type.DeclaringType is { } outer) type = outer;
        return type == typeof(Std);
    }

    static IEnumerable<FieldInfo> KeyFieldsOf(Type type)
    {
        FieldInfo[] fields;
        try { fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly); }
        catch (TypeLoadException) { return []; }
        return fields.Where(f => f.IsInitOnly && typeof(Key).IsAssignableFrom(f.FieldType)).OrderBy(f => f.Name, StringComparer.Ordinal);
    }

    static Exception Inner(Exception e) =>
        e is TargetInvocationException or TypeInitializationException && e.InnerException is not null ? Inner(e.InnerException) : e;

    internal sealed record Snapshot(FrozenDictionary<string, Key[]> ByName, Key[] DeclaredKeys, FrozenSet<Key> Builtin, DiagnosticList Problems)
    {
        public TKey[] Declared<TKey>() where TKey : Key => DeclaredKeys.OfType<TKey>().ToArray();

        public TKey? Find<TKey>(string name) where TKey : Key
        {
            if (!ByName.TryGetValue(name, out var keys)) return null;
            foreach (var key in keys)
                if (key is TKey typed) return typed;
            return null;
        }
    }
}
