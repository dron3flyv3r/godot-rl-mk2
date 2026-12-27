namespace GodotRL.Tools;

/// <summary>How the page shows an option, where its type has more than one way.</summary>
public enum OptionLook : byte
{
    /// <summary>The control its type has.</summary>
    Normal,
    /// <summary>The few choices of an enum, a layer or an action as buttons beside each other; a drop-down when there are too many.</summary>
    Buttons,
}
