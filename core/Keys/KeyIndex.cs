using System;
using System.Collections.Concurrent;
using GodotRL.Diagnostics;

namespace GodotRL.Keys;

/// <summary>
/// The only route from a name back to a declared key, for file readers, wire decoders and the
/// GDScript and editor bridges. Built once by scanning <c>static readonly</c> key fields.
/// </summary>
public static class KeyIndex
{
    public static readonly DiagnosticCode InvalidName = new("key.invalid_name");
    public static readonly DiagnosticCode ConflictingDeclaration = new("key.conflicting_declaration");
    public static readonly DiagnosticCode MissingOwner = new("key.missing_owner");

    public static DiagnosticList Problems => throw new NotImplementedException();

    /// <summary>The declared key of kind <typeparamref name="TKey"/> with this name, or null.</summary>
    public static TKey? Find<TKey>(string name) where TKey : Key => throw new NotImplementedException();

    /// <summary>
    /// The declared metric, or an undeclared one created once and cached by name: in
    /// <paramref name="groupIfUndeclared"/> (a <c>metrics.bin</c> reader passes the header's group).
    /// Metrics built at run time (<c>param/&lt;field&gt;</c> of a curriculum, <c>game/…</c>) resolve here too.
    /// </summary>
    public static Metric ResolveMetric(string name, MetricGroup groupIfUndeclared = MetricGroup.Game) =>
        Metrics.GetOrAdd(name, n => Metric.Derived(n, groupIfUndeclared, MetricFormat.Number, Reduce.Mean, null));

    /// <summary>The declared reward source, or an undeclared one cached by name (episode summaries off the wire, GDScript sources).</summary>
    public static RewardSource ResolveRewardSource(string name) => RewardSources.GetOrAdd(name, n => new RewardSource(n));

    static readonly ConcurrentDictionary<string, Metric> Metrics = new(StringComparer.Ordinal);
    static readonly ConcurrentDictionary<string, RewardSource> RewardSources = new(StringComparer.Ordinal);
}
