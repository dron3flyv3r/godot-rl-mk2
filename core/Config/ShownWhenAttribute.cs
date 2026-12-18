using System;

namespace GodotRL.Config;

/// <summary>
/// On a <c>[Hyper]</c> property: the Inspector shows it only while <see cref="Setting"/>, a bool or enum <c>[Hyper]</c>
/// of the same config, holds <see cref="Value"/> (Min Steps Per Agent only while Step Floor is Fixed). The value is saved,
/// read and checked either way. The generated config leaf hides it in <c>_ValidateProperty</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ShownWhenAttribute(string setting, object value) : Attribute
{
    /// <summary>The property name of the setting it depends on (<c>nameof</c>).</summary>
    public string Setting { get; } = setting;
    public object Value { get; } = value;
}
