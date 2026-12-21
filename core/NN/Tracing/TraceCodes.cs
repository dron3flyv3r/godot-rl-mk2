using GodotRL.Diagnostics;

namespace GodotRL.NN.Tracing;

/// <summary>Problems found while a network script is traced.</summary>
public static class TraceCodes
{
    public static readonly DiagnosticCode DataBranch = new("network.data_branch", Severity.Error,
        "A network script used a traced value as a number or a condition. A network is traced once, before training, so there are no values yet.",
        "Branch on the network's settings (its exported fields) only, never on what a layer computes.");
    public static readonly DiagnosticCode NoAction = new("network.no_action", Severity.Error,
        "A network script read the action in a part of the network that has no action input.",
        "Read the action only where it exists (a Q critic's body); check HasAction first.");
    public static readonly DiagnosticCode NotTraced = new("network.not_traced", Severity.Error,
        "A network script used a layer outside forward() or a value from another trace.",
        "Make layers in _build() and use them only inside forward() or heads().");
}
