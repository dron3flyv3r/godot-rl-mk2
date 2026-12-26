using System;
using System.Linq;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>What the host needs from an <c>[Input]</c> or <c>[Option]</c> property's declaration.</summary>
internal static class ToolProperty
{
    /// <summary>Why the host cannot set the property, or null.</summary>
    public static string? FaultOf(PropertyInfo property, bool isBoth) =>
        isBoth ? "It is both an [Input] and an [Option]."
        : property.GetIndexParameters().Length > 0 ? "An indexer cannot be an [Input] or [Option]."
        : property.GetMethod is not { IsPublic: true } get ? "It needs a public getter."
        : get.IsStatic ? "It is static; every open page needs its own value."
        : property.SetMethod is not { IsPublic: true } ? "It needs a public setter (set or init)."
        : null;

    /// <summary>A nullable property is optional: <c>int?</c>, or <c>LayerRef?</c> in code with nullable reference types on.</summary>
    public static bool IsNullable(PropertyInfo property) =>
        Nullable.GetUnderlyingType(property.PropertyType) is not null
        || new NullabilityInfoContext().Create(property).ReadState == NullabilityState.Nullable;

    /// <summary>The type as its author wrote it: <c>IReadOnlyList&lt;TrainingRun&gt;</c>.</summary>
    public static string NameOf(Type type) =>
        type.IsArray ? NameOf(type.GetElementType()!) + "[]"
        : type.IsGenericType ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(NameOf))}>"
        : Type.GetTypeCode(type) switch
        {
            _ when type.IsEnum => type.Name,
            TypeCode.Single => "float",
            TypeCode.Double => "double",
            TypeCode.Int32 => "int",
            TypeCode.Int64 => "long",
            TypeCode.Boolean => "bool",
            TypeCode.String => "string",
            _ => type.Name,
        };
}
