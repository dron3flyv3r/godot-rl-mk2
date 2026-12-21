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
    public static readonly DiagnosticCode ScriptError = new("network.script_error", Severity.Error,
        "A network script stopped on a script error while it was traced, so the network it describes is incomplete.",
        "Fix the script error the message names, at its line. A GDScript number function (abs, clamp, max, exp) cannot take a traced value: call the value's method instead (x.abs(), x.clamp(low, high), x.maximum(y), x.exp()).");
    public static readonly DiagnosticCode LayerCalledTwice = new("network.layer_called_twice", Severity.Error,
        "A network script called one layer twice in one forward(). Each call of a layer is one node with its own weights, so a layer is called once.",
        "Make a second layer for the second call (weight sharing is not supported).");
}
