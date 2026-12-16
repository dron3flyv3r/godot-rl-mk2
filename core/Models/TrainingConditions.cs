using System.Text.Json;
using GodotRL.Diagnostics;

namespace GodotRL.Models;

/// <summary>
/// What a model was trained under that changes how it must be played, written under <c>"training"</c> in the header.
/// A model trained at decision period 4 expects a decision every 4th physics tick.
/// </summary>
public sealed record TrainingConditions
{
    public TrainingConditions(int decisionPeriod)
    {
        if (decisionPeriod < 1) throw new System.ArgumentOutOfRangeException(nameof(decisionPeriod), "A decision period is at least 1.");
        DecisionPeriod = decisionPeriod;
    }

    /// <summary>Physics ticks between two decisions.</summary>
    public int DecisionPeriod { get; }

    internal void WriteJson(Utf8JsonWriter writer) => writer.WriteNumber("decision_period", DecisionPeriod);

    internal static TrainingConditions Read(HeaderJson data)
    {
        int period = data.Whole("decision_period");
        return period >= 1 ? new TrainingConditions(period) : throw HeaderJson.Bad(data.Path + ".decision_period", "A decision period is at least 1.");
    }
}
