namespace GodotRL.Tools.BuiltIn;

/// <summary>How much something found in the observations matters. The worst last.</summary>
public enum ObservationLevel : byte
{
    /// <summary>Good to know; it does no harm by itself.</summary>
    Note,
    /// <summary>It likely makes learning harder.</summary>
    Warning,
}
