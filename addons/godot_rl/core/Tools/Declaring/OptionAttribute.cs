using System;

namespace GodotRL.Tools;

/// <summary>A setting of the tool the user changes on its page; the tool runs again after a change.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class OptionAttribute : Attribute
{
    public double Min { get; set; } = double.NegativeInfinity;
    public double Max { get; set; } = double.PositiveInfinity;
    public string? Label { get; set; }
    public string? Help { get; set; }
    /// <summary>How the page shows it.</summary>
    public OptionLook Look { get; set; }
    /// <summary>No control on the page: a click in the result or the tool's own view edits it.</summary>
    public bool Hidden { get; set; }
}
