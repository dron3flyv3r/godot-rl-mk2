using GodotRL.Diagnostics;

namespace GodotRL.MultiProcess;

/// <summary>Problems <c>RLMultiProcess</c> finds in its own settings and in the scene it spreads.</summary>
public static class MultiProcessCodes
{
    public static readonly DiagnosticCode BadValue = new("multiprocess.bad_value", Severity.Error,
        "A setting of the RLMultiProcess node is out of range, so the run cannot spread over workers.",
        "Set the number named in the message to a value inside its range.");

    public static readonly DiagnosticCode NoReplicatorCopies = new("multiprocess.no_replicator_copies", Severity.Warning,
        "Copies per worker is more than 1, but the scene has no RLArenaCopies node for the copies to multiply.",
        "Add an RLArenaCopies node, or set Copies Per Worker to 1.");

}
