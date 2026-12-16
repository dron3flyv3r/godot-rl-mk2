using System;
using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Bridge;

/// <summary>
/// Key names that arrive from GDScript (metric and reward source names), resolved to keys once per name and cached,
/// so reading a tick's columns builds no key.
/// </summary>
internal static class WireKeys
{
    static readonly Dictionary<string, Metric> s_metrics = new();
    static readonly Dictionary<string, RewardSource> s_sources = new();

    /// <summary>How an unseen metric name becomes a key (<see cref="KeyIndex.ResolveMetric"/>).</summary>
    internal static Func<string, Metric> ResolveMetric { get; set; } = name => KeyIndex.ResolveMetric(name);
    /// <summary>How an unseen reward source name becomes a key (<see cref="KeyIndex.ResolveRewardSource"/>).</summary>
    internal static Func<string, RewardSource> ResolveRewardSource { get; set; } = KeyIndex.ResolveRewardSource;

    public static Metric Metric(string name)
    {
        if (!s_metrics.TryGetValue(name, out var metric)) s_metrics[name] = metric = ResolveMetric(name);
        return metric;
    }

    public static RewardSource RewardSource(string name)
    {
        if (!s_sources.TryGetValue(name, out var source)) s_sources[name] = source = ResolveRewardSource(name);
        return source;
    }

    /// <summary>Forgets every resolved name (after the resolvers changed).</summary>
    internal static void Forget()
    {
        s_metrics.Clear();
        s_sources.Clear();
    }
}
