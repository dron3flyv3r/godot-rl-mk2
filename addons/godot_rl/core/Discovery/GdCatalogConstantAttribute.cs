using System;

namespace GodotRL.Discovery;

/// <summary>Marks a public static int or string field that <c>rl_catalog.gd</c> repeats as <see cref="ConstName"/>.</summary>
[AttributeUsage(AttributeTargets.Field, Inherited = false)]
public sealed class GdCatalogConstantAttribute(string constName) : Attribute
{
    public string ConstName { get; } = constName;
}
