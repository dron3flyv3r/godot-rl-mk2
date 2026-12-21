using System;
using Godot;
using GodotRL.NN.Networks;
using GodotRL.Policies;

namespace GodotRL.Networks;

/// <summary>
/// A policy from a GDScript network (<c>RLNetwork</c>): the script records itself through the network contract
/// (<c>_rl_network_trace</c>, one call per stream: <see cref="GdStreamBody"/>) as graph JSON; the core's tracer adds the
/// heads, analyzes and builds it.
/// </summary>
internal sealed class GdNetworkSource(Resource network) : TracedPolicySource
{
    public Resource Network { get; } = network ?? throw new ArgumentNullException(nameof(network));

    public override TracedNetwork Trace(PolicyContext context) => NetworkTracer.Trace(new GdStreamBody(Network), context);
}
