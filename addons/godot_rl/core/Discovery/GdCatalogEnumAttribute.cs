using System;

namespace GodotRL.Discovery;

/// <summary>Marks a public enum that <c>rl_catalog.gd</c> repeats under the same name (members in GDScript spelling).</summary>
[AttributeUsage(AttributeTargets.Enum, Inherited = false)]
public sealed class GdCatalogEnumAttribute : Attribute { }
