using System;

namespace GodotRL.Discovery;

/// <summary>
/// Marks a C# enum or static class whose names a GDScript twin repeats. The contract parity test reads every
/// marked type (<see cref="Mirrors"/>) and compares it with <see cref="Script"/>, so a new section is one new C#
/// file plus its GDScript twin. On a class, every public nested type is a section of the same script too, named
/// after itself, unless it carries its own attribute.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Enum, Inherited = false)]
public sealed class GdMirrorAttribute(string script) : Attribute
{
    /// <summary>The twin's <c>res://</c> path.</summary>
    public string Script { get; } = script;

    /// <summary>
    /// Where in <see cref="Script"/> the names live: null for the inner class or enum named like the C# type,
    /// <c>""</c> for the script's own top-level constants, otherwise the inner class or enum of that name.
    /// </summary>
    public string? Member { get; init; }
}
