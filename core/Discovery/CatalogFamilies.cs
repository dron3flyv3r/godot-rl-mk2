using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GodotRL.Discovery;

/// <summary>The <see cref="GdCatalogAttribute"/> descriptor bases, ordered by const name. Found by reflection at generation time.</summary>
public static class CatalogFamilies
{
    public static IReadOnlyList<Type> All => Find(Catalog.ExtensionTypes(exportedOnly: true));

    public static IReadOnlyList<Type> Find(IEnumerable<Type> types) =>
        types.Where(t => typeof(Descriptor).IsAssignableFrom(t) && t.IsDefined(typeof(GdCatalogAttribute), inherit: false))
            .OrderBy(t => AttributeOf(t).ConstName, StringComparer.Ordinal)
            .ToArray();

    public static GdCatalogAttribute AttributeOf(Type family) =>
        family.GetCustomAttribute<GdCatalogAttribute>(inherit: false)
        ?? throw new ArgumentException($"{family.Name} is not marked [GdCatalog].", nameof(family));
}
