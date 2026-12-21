using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Policies;

namespace GodotRL.Networks;

/// <summary>The policy source of a behavior's <b>Network</b> field: null when empty (the algorithm's default), else its script in either language.</summary>
internal static class BehaviorNetwork
{
    public static readonly DiagnosticCode NotANetwork = new("network.not_a_network", Severity.Error,
        "A behavior's Network field holds a resource that is not a network script.",
        "Pick a script that extends RLNetwork (GDScript) or RLCsNetwork (C#), or leave the field empty for the algorithm's default.");

    public static PolicySource? SourceOf(Resource? network, DiagnosticList diagnostics)
    {
        switch (network)
        {
            case null: return null;
            case RLCsNetwork cs: return new NetworkPolicySource(cs);
            case var gd when gd.HasMethod(RLContract.Network.Trace): return new GdNetworkSource(gd);
            default:
                diagnostics.Error(NotANetwork, network.ResourcePath, $"'{network.ResourcePath}' is a {network.GetClass()}, not a network script.");
                return null;
        }
    }
}
