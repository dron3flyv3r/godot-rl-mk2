using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Bridge;

/// <summary>Game metrics recorded since the last call, with the recording agent and its draw's table version.</summary>
internal sealed class RecordedMetrics
{
    public List<int> Agents { get; } = new();
    /// <summary>Resolved once per declared name (<see cref="WireKeys.DeclareMetric"/>).</summary>
    public List<Metric> Metrics { get; } = new();
    public List<float> Values { get; } = new();
    public List<int> TableVersions { get; } = new();

    public void Clear()
    {
        Agents.Clear();
        Metrics.Clear();
        Values.Clear();
        TableVersions.Clear();
    }
}
