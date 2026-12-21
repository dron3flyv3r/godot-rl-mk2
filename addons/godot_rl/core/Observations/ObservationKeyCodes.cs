using GodotRL.Diagnostics;

namespace GodotRL.Observations;

/// <summary>The diagnostic codes of <see cref="ObservationKey{T}"/> (declared outside the generic type).</summary>
public static class ObservationKeyCodes
{
    public static readonly DiagnosticCode UnsupportedType = new("observation.key_type", Severity.Error,
        "An observation key was made with a value type or range it does not take (for example only one end of a range).",
        "Give both ends of the range or neither, and use a key kind made for the value's type.");
    public static readonly DiagnosticCode BadName = new("observation.key_name", Severity.Error,
        "An observation key's name is not lowercase snake_case segments split by '/'.",
        "Rename the key, for example &\"to_coin\" or &\"enemy/distance\".");
}
