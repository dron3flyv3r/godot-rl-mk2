using GodotRL.Diagnostics;

namespace GodotRL.NN.Networks;

/// <summary>Problems with a network script's renames.</summary>
public static class NetworkCodes
{
    public static readonly DiagnosticCode StaleRename = new("network.stale_rename", Severity.Warning,
        "A network script renames a path that the resumed run's saved network does not have.",
        "Remove the rename once no run you resume was saved before it.");
}
