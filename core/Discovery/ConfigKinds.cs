using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Discovery;

/// <summary>Every <see cref="ConfigKind"/> of every family, found like any catalog: no list to edit when a family is added.</summary>
public static class ConfigKinds
{
    /// <summary>The direct subclasses of <see cref="ConfigKind"/> in the extension assemblies, by name.</summary>
    public static IReadOnlyList<Type> Families => Find(Catalog.ExtensionTypes(exportedOnly: true));

    public static IReadOnlyList<Type> Find(IEnumerable<Type> types) =>
        types.Where(t => t.BaseType == typeof(ConfigKind)).OrderBy(t => t.FullName, StringComparer.Ordinal).ToArray();

    /// <summary>Every kind of every family, each family's in catalog order (built-ins first).</summary>
    public static IReadOnlyList<ConfigKind> All => Families.SelectMany(Catalog.ItemsOf).Cast<ConfigKind>().ToArray();
}
