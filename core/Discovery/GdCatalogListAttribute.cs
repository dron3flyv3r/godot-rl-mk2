using System;

namespace GodotRL.Discovery;

/// <summary>
/// Marks a public static parameterless method returning <c>IEnumerable&lt;string&gt;</c> whose ids
/// <c>rl_catalog.gd</c> lists as <see cref="ConstName"/>: a derived view of a catalog (the activation ops).
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class GdCatalogListAttribute(string constName) : Attribute
{
    public string ConstName { get; } = constName;
}
