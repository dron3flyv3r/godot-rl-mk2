using System;
using GodotRL.Data;
using GodotRL.Keys;

namespace GodotRL.Algorithms;

/// <summary>
/// Generalized advantage estimation over the step log, before its closed steps are cut into a store. Declares
/// <see cref="Std.Columns.Advantage"/>, <see cref="Std.Columns.Return"/> and its own <see cref="Bootstrap"/>; reads
/// the stored value head. Walks each agent's trajectory backwards through <see cref="StepLog.Next"/>: a terminated
/// step bootstraps from 0, a truncated one from <see cref="Bootstrap"/> (<c>V(final observation)</c>), a continued
/// one whose next step is still open from that open step's stored value.
/// </summary>
public sealed class GaeAdvantages
{
    public static readonly StepColumn<float> Bootstrap = new("bootstrap");

    public GaeAdvantages(AlgorithmSetup setup, float gamma, float lambda) => throw new NotImplementedException();

    public float Gamma => throw new NotImplementedException();
    public float Lambda => throw new NotImplementedException();
    /// <summary>Bootstrap = V(final observation).</summary>
    public void OnTruncated(in TruncatedSteps steps) => throw new NotImplementedException();
    /// <summary>Writes Advantage and Return on every closed row of <paramref name="log"/>.</summary>
    public void Prepare(StepLog log) => throw new NotImplementedException();
    /// <summary>Of the stored value head against <c>Return</c> over the rows of <paramref name="steps"/>.</summary>
    public float ExplainedVariance(StepTable steps) => throw new NotImplementedException();
}
