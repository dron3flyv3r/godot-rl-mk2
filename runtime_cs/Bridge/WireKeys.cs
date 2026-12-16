using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Bridge;

/// <summary>
/// Key names that arrive from GDScript (metric and reward source names), resolved to keys once per name and cached,
/// so reading a tick's columns builds no key.
/// </summary>
internal static class WireKeys
{
    static readonly Dictionary<string, Metric?> s_metrics = new();
    static readonly Dictionary<string, RewardSource?> s_sources = new();

    /// <summary>How an unseen metric name becomes a key (<see cref="KeyIndex.ResolveMetric"/>).</summary>
    internal static Func<string, Metric> ResolveMetric { get; set; } = name => KeyIndex.ResolveMetric(name);
    /// <summary>How an unseen reward source name becomes a key (<see cref="KeyIndex.ResolveRewardSource"/>).</summary>
    internal static Func<string, RewardSource> ResolveRewardSource { get; set; } = KeyIndex.ResolveRewardSource;

    /// <summary>The metric of this name; null (reported once) when the name is not a valid key name.</summary>
    public static Metric? Metric(string name)
    {
        if (!s_metrics.TryGetValue(name, out var metric)) s_metrics[name] = metric = Resolved(name, ResolveMetric);
        return metric;
    }

    /// <summary>The reward source of this name; null (reported once) when the name is not a valid key name.</summary>
    public static RewardSource? RewardSource(string name)
    {
        if (!s_sources.TryGetValue(name, out var source)) s_sources[name] = source = Resolved(name, ResolveRewardSource);
        return source;
    }

    static T? Resolved<T>(string name, Func<string, T> resolve) where T : class
    {
        try { return resolve(name); }
        catch (DiagnosticException e)
        {
            foreach (var problem in e.Diagnostics.All) RLLog.Report(problem);
            RLLog.Error($"'{name}' is not a valid name; its values are dropped.");
            return null;
        }
    }

    /// <summary>Forgets every resolved name (after the resolvers changed).</summary>
    internal static void Forget()
    {
        s_metrics.Clear();
        s_sources.Clear();
    }
}
