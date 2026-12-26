using System;
using System.Globalization;

namespace GodotRL.Tools;

/// <summary>
/// Gives an option the type it has. A Godot slider says its value as a double, and C# lets a view set a float or int option to one: such a
/// number is converted when nothing of it is lost.
/// </summary>
internal static class OptionNumber
{
    /// <exception cref="ArgumentException">The option cannot hold the value; the message names both types.</exception>
    public static object ToOwnType(ToolOptionEntry option, object value)
    {
        var own = Nullable.GetUnderlyingType(option.Property.PropertyType) ?? option.Property.PropertyType;
        if (own.IsInstanceOfType(value)) return value;
        string ownName = ToolProperty.NameOf(own), given = ToolProperty.NameOf(value.GetType());
        if (!IsNumber(own) || !IsNumber(value.GetType())) throw new ArgumentException($"{option.Name} is of type {ownName} and cannot be set to a value of type {given}.");
        if (IsWhole(own) && !IsWhole(value.GetType()) && !double.IsInteger(Convert.ToDouble(value, CultureInfo.InvariantCulture)))
            throw new ArgumentException($"{option.Name} is of type {ownName} and cannot be set to a {given} with a fraction. Round it first.");
        try { return Convert.ChangeType(value, own, CultureInfo.InvariantCulture); }
        catch (OverflowException) { throw new ArgumentException($"{option.Name} is of type {ownName} and cannot be set to a {given} that large."); }
    }

    static bool IsNumber(Type type) => !type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;

    static bool IsWhole(Type type) => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64;
}
