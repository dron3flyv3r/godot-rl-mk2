using System;
using GodotRL.NN.Networks;

namespace GodotRL.Policies;

/// <summary>
/// A policy from a network script, in any language: <see cref="Trace"/> gives the graph, which builds a
/// <see cref="GraphPolicy"/>. The renames it traced are kept for the model loader.
/// </summary>
public abstract class TracedPolicySource : PolicySource
{
    /// <summary>The last trace; null before <see cref="Build"/>.</summary>
    public TracedNetwork? Traced { get; private set; }

    public abstract TracedNetwork Trace(PolicyContext context);

    public sealed override PolicyModel Build(PolicyContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Traced = Trace(context);
        return new GraphPolicy(Traced.Graph, context);
    }
}
