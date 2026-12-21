using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GodotRL.Discovery;

/// <summary>
/// Serializable snapshot of what GDScript must know of the catalog: what <c>Codegen</c> turns into
/// <c>rl_catalog.gd</c>. Every part is found by attribute: <see cref="GdCatalogAttribute"/> families,
/// <see cref="GdCatalogListAttribute"/> lists, <see cref="GdCatalogConstantAttribute"/> constants and
/// <see cref="GdCatalogEnumAttribute"/> enums.
/// </summary>
public sealed record CatalogManifest
{
    /// <summary>Ordered by const name.</summary>
    public IReadOnlyList<CatalogFamily> Families { get; init; } = [];
    /// <summary>By declaring type, then declaration order.</summary>
    public IReadOnlyList<CatalogList> Lists { get; init; } = [];
    public IReadOnlyList<CatalogConstant> Constants { get; init; } = [];
    public IReadOnlyList<Type> Enums { get; init; } = [];

    /// <summary>The catalogs as they are, without GDScript kernels (every entry is <see cref="GdSupport.None"/>).</summary>
    public static CatalogManifest Build() => Build([]);

    /// <summary>
    /// The catalogs measured against GDScript kernels: an entry is <see cref="GdSupport.Kernel"/> when a kernel of its
    /// family with its id exists. A kernel whose id names no descriptor is left out.
    /// </summary>
    public static CatalogManifest Build(IReadOnlyList<GdKernelScript> gdKernels) =>
        Build(Catalog.ExtensionTypes(exportedOnly: true), gdKernels, Catalog.ItemsOf);

    /// <summary>A manifest of explicit types, their descriptors included (tests).</summary>
    internal static CatalogManifest Build(IReadOnlyCollection<Type> types, IReadOnlyList<GdKernelScript> gdKernels) =>
        Build(types, gdKernels, family => Catalog.ItemsOf(family, types));

    static CatalogManifest Build(IEnumerable<Type> typeList, IReadOnlyList<GdKernelScript> gdKernels, Func<Type, IReadOnlyList<Descriptor>> itemsOf)
    {
        var types = typeList.OrderBy(t => t.FullName, StringComparer.Ordinal).ToArray();
        return new CatalogManifest
        {
            Families = CatalogFamilies.Find(types).Select(f => FamilyOf(f, itemsOf(f), gdKernels)).ToArray(),
            Lists = types.SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(m => m.IsDefined(typeof(GdCatalogListAttribute)))
                .OrderBy(m => m.DeclaringType!.FullName, StringComparer.Ordinal).ThenBy(m => m.MetadataToken)
                .Select(CatalogList.Of).ToArray(),
            Constants = types.SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(f => f.IsDefined(typeof(GdCatalogConstantAttribute)))
                .Select(CatalogConstant.Of).ToArray(),
            Enums = types.Where(t => t.IsEnum && t.IsDefined(typeof(GdCatalogEnumAttribute))).ToArray(),
        };
    }

    static CatalogFamily FamilyOf(Type family, IReadOnlyList<Descriptor> items, IReadOnlyList<GdKernelScript> gdKernels)
    {
        var gd = CatalogFamilies.AttributeOf(family);
        var kernelById = new Dictionary<string, GdKernelScript>(StringComparer.Ordinal);
        foreach (var k in gdKernels)
            if (k.Family == family) kernelById.TryAdd(k.Id, k);
        var entries = items.Select(d => new CatalogEntry(d.Id, d.Label, d.IsBuiltin, d.Since,
            kernelById.ContainsKey(d.Id) ? GdSupport.Kernel : GdSupport.None, d.NeedsGdKernel)).ToArray();
        var kernels = items.Where(d => kernelById.ContainsKey(d.Id)).Select(d => kernelById[d.Id]).ToArray();
        return new CatalogFamily(family, gd.ConstName, entries, gd.KernelBases, gd.KernelScripts, kernels);
    }
}
