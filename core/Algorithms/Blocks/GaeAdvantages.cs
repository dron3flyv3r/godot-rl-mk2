using System;
using GodotRL.Data;
using GodotRL.Keys;

namespace GodotRL.Algorithms;

/// <summary>
/// Generalized advantage estimation over a rollout. Declares <see cref="Std.Columns.Advantage"/>,
/// <see cref="Std.Columns.Return"/> and its own <see cref="Bootstrap"/>; reads the stored value head.
/// A truncated step bootstraps from <c>V(final observation)</c>; the open step at the end from its value.
/// </summary>
public sealed class GaeAdvantages
{
    public static readonly StepColumn<float> Bootstrap = new("bootstrap");

    public GaeAdvantages(AlgorithmSetup setup, float gamma, float lambda) => throw new NotImplementedException();

    public float Gamma => throw new NotImplementedException();
    public float Lambda => throw new NotImplementedException();
    /// <summary>Bootstrap = V(final observation).</summary>
    public void OnTruncated(in TruncatedSteps steps) => throw new NotImplementedException();
    /// <summary>Writes Advantage and Return.</summary>
    public void Prepare(Rollout rollout) => throw new NotImplementedException();
    public float ExplainedVariance(Rollout rollout) => throw new NotImplementedException();
}
