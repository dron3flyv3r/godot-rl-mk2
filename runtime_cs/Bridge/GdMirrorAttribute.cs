using System;

namespace GodotRL.Bridge;

/// <summary>
/// Marks a C# section whose names a GDScript script mirrors: <paramref name="script"/>'s inner class or enum
/// <see cref="Member"/> (null: the one named like the C# type; empty: the script's own constants).
/// </summary>
/// <remarks>Stands in for <c>GodotRL.Discovery.GdMirrorAttribute</c> in this namespace until that one exists.</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Enum, Inherited = false)]
internal sealed class GdMirrorAttribute(string script) : Attribute
{
    public string Script { get; } = script;
    public string? Member { get; init; }
}
