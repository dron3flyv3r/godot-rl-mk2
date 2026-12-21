using System;
using GodotRL.NN.Tracing;
using GodotRL.Policies;

namespace GodotRL.NN.Networks;

/// <summary>
/// Traces a network script into a graph: builds it, finds its modules' paths, runs <c>forward()</c> once per stream
/// that <see cref="INetworkDefinition.Sharing"/> asks for (each with its own weights), puts the algorithm's heads on
/// each body (the action joins a Q head's features when the body did not read it), and analyzes the shapes.
/// </summary>
public static class NetworkTracer
{
    public static TracedNetwork Trace(INetworkDefinition network, PolicyContext context) =>
        Trace(new CodeStreamBody(network), context);

    /// <summary>Any language's body: streams, heads, the action join and the analysis are the same for all.</summary>
    public static TracedNetwork Trace(IStreamBody body, PolicyContext context)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(context);
        throw TraceRecorder.NotBuilt();
    }
}
