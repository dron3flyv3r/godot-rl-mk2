using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Bridge;

/// <summary>
/// Key names that arrive from GDScript (metric and reward source names), resolved to keys once per name, so reading
/// a tick's columns builds no key. A GDScript metric's reduce, format and label arrive once, with its
/// first record (<see cref="DeclareMetric"/>); its records then go by the id the declaration gave it
/// (<see cref="GdStepperProxy"/>).
/// </summary>
internal static class WireKeys
{
    /// <summary>Reported once per metric name that arrives with a second reduce or format.</summary>
    public static readonly DiagnosticCode ConflictingMetric = new("bridge.conflicting_metric", Severity.Warning,
        "A metric was recorded with another way to combine or show its values than it already has; the first one wins.",
        "Declare the metric once (a static RLMetric) and record through it.");

    static readonly Dictionary<string, RewardSource?> s_sources = new();

    /// <summary>
    /// A GDScript metric's metadata, sent with the first record of its name: an undeclared metric is created with it.
    /// When the metric already has another reduce or format (a C# declaration, an earlier GDScript one), the first one
    /// stays and the conflict is reported once per name.
    /// </summary>
    /// <returns>The metric; null (reported once) when the name is not a valid key name.</returns>
    public static Metric? DeclareMetric(string name, Reduce reduce, MetricFormat format, string label)
    {
        var metric = Resolved(name, n => KeyIndex.ResolveMetric(n, MetricGroup.Game, reduce, format, label));
        if (metric is null || (metric.Reduce == reduce && metric.Format == format)) return metric;
        RLLog.WarnOnce(ConflictingMetric,
            $"Metric '{name}' is recorded as {reduce} {format} but is already {metric.Reduce} {metric.Format}; " +
            $"its values combine as {metric.Reduce}. Declare it once and share it.", name);
        return metric;
    }

    /// <summary>The reward source of this name; null (reported once) when the name is not a valid key name.</summary>
    public static RewardSource? RewardSource(string name)
    {
        if (!s_sources.TryGetValue(name, out var source)) s_sources[name] = source = Resolved(name, KeyIndex.ResolveRewardSource);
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

    /// <summary>Forgets every resolved name.</summary>
    internal static void Forget()
    {
        s_sources.Clear();
    }
}
