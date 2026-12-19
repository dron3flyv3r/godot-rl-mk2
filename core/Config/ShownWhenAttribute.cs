using System;

namespace GodotRL.Config;

/// <summary>
/// On a <c>[Hyper]</c> property, or an export of a node or resource of one's own: the Inspector shows it only while
/// <see cref="Setting"/>, a bool or enum setting of the same type, holds <see cref="Value"/> (Min Steps Per Agent only
/// while Step Floor is Fixed). The value is saved, read and checked either way. The generated config leaf hides it in
/// <c>_ValidateProperty</c>; a hand-written type calls <c>ShownWhenRules.Apply</c> from its own.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ShownWhenAttribute(string setting, object value) : Attribute
{
    /// <summary>The property name of the setting it depends on (<c>nameof</c>).</summary>
    public string Setting { get; } = setting;
    public object Value { get; } = value;
}
