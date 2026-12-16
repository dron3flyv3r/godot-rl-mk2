using System;
using System.Reflection;

namespace GodotRL.Discovery;

/// <summary>A <see cref="GdCatalogConstantAttribute"/> value: its const name and an int or string.</summary>
public sealed record CatalogConstant(string ConstName, object Value)
{
    internal static CatalogConstant Of(FieldInfo field)
    {
        var attribute = field.GetCustomAttribute<GdCatalogConstantAttribute>()
            ?? throw new ArgumentException($"{field.DeclaringType?.Name}.{field.Name} is not marked [GdCatalogConstant].", nameof(field));
        return field.GetValue(null) is { } value and (int or string)
            ? new CatalogConstant(attribute.ConstName, value)
            : throw new ArgumentException($"[GdCatalogConstant] {field.DeclaringType?.Name}.{field.Name} must be a static int or string.", nameof(field));
    }
}
