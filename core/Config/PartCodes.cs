using GodotRL.Diagnostics;

namespace GodotRL.Config;

public static class PartCodes
{
    /// <summary>A run config names a kind no catalog entry has, or one the slot does not accept.</summary>
    public static readonly DiagnosticCode UnknownKind = new("config.unknown_kind");
    /// <summary>An Inspector slot was cleared.</summary>
    public static readonly DiagnosticCode EmptySlot = new("config.empty_slot");
    /// <summary>A kind is not in any catalog, so a file cannot name it.</summary>
    public static readonly DiagnosticCode UnlistedKind = new("config.unlisted_kind");
}
