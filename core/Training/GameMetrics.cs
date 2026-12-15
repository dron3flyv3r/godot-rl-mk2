using System;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>
/// Game metrics recorded between updates (<c>RL.record</c>), each tagged with the table version of the
/// recording agent's draw. Serializable, so workers ship them to the learner.
/// </summary>
public sealed class GameMetrics
{
    public void Record(Metric metric, float value, TableVersion version) => throw new NotImplementedException();
    public void ReduceInto(MetricFrame frame) => throw new NotImplementedException();
    public void Clear() => throw new NotImplementedException();

    /// <summary>Records as (metric name, value, table version); names resolve through <c>KeyIndex.ResolveMetric</c> on read.</summary>
    public void Write(StateWriter w) => throw new NotImplementedException();
    /// <summary>Adds the records in <paramref name="r"/> to this set.</summary>
    public void Read(StateReader r) => throw new NotImplementedException();
}
