using System;

namespace GodotRL.Discovery;

/// <summary>
/// Marks a <see cref="Descriptor"/> base as a family GDScript sees: <c>rl_catalog.gd</c> gets a
/// <see cref="ConstName"/> list of its built-in ids. A family whose descriptors run as GDScript kernels names the
/// kernels' base classes (<see cref="KernelBases"/>): its list then holds the built-ins that have a kernel, and
/// <see cref="KernelScripts"/> names the generated id → [script, inner class] dictionary. Families opt in; a new
/// one needs no edit of the generator.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GdCatalogAttribute(string constName) : Attribute
{
    public string ConstName { get; } = constName;

    /// <summary>The GDScript <c>class_name</c>s a kernel of this family extends; empty when it has no kernels.</summary>
    public string[] KernelBases { get; init; } = [];

    /// <summary>The const name of the kernel script dictionary, or null for none.</summary>
    public string? KernelScripts { get; init; }
}
