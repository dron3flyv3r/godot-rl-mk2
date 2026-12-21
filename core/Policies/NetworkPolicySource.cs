using System;
using GodotRL.NN.Networks;

namespace GodotRL.Policies;

/// <summary>A policy from a network written in C# (a <see cref="Network"/>, or a Godot resource implementing <see cref="INetworkDefinition"/>).</summary>
public sealed class NetworkPolicySource(INetworkDefinition network) : TracedPolicySource
{
    public INetworkDefinition Network { get; } = network ?? throw new ArgumentNullException(nameof(network));

    public override TracedNetwork Trace(PolicyContext context) => NetworkTracer.Trace(Network, context);
}
