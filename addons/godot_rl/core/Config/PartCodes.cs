using GodotRL.Diagnostics;

namespace GodotRL.Config;

public static class PartCodes
{
    /// <summary>A run config names a kind no catalog entry has, or one the slot does not accept.</summary>
    public static readonly DiagnosticCode UnknownKind = new("config.unknown_kind", Severity.Error,
        "A saved config names a kind (for example an optimizer) that does not exist; the default kind is kept.",
        "Pick the kind again in the Inspector; a kind from an extension needs that extension.");
    /// <summary>An Inspector slot was cleared.</summary>
    public static readonly DiagnosticCode EmptySlot = new("config.empty_slot", Severity.Error,
        "An algorithm setting that holds a part (such as the optimizer) is empty.",
        "Pick a kind for it in the Inspector.");
    /// <summary>A kind is not in any catalog, so a file cannot name it.</summary>
    public static readonly DiagnosticCode UnlistedKind = new("config.unlisted_kind", Severity.Error,
        "A config part's type is in no catalog, so a file cannot name it.",
        "Declare the part in an assembly marked [GodotRLExtension] (in code that extends GodotRL).");
}
