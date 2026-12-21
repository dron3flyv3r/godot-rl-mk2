using GodotRL.Diagnostics;

namespace GodotRL.NN.Networks;

/// <summary>Problems with a network script's renames.</summary>
public static class NetworkCodes
{
    public static readonly DiagnosticCode StaleRename = new("network.stale_rename", Severity.Warning,
        "A network script renames a path that no loaded model has.",
        "Remove the rename once no model you use was trained before it.");
}
