using System;
using System.Collections.Generic;

namespace GodotRL.Discovery;

/// <summary>
/// A <see cref="GdCatalogAttribute"/> family measured for the manifest: its descriptor base, const names, entries in
/// catalog order, and the GDScript kernels that run its entries.
/// </summary>
public sealed record CatalogFamily(
    Type Kind, string ConstName, IReadOnlyList<CatalogEntry> Entries,
    IReadOnlyList<string> KernelBases, string? KernelScripts, IReadOnlyList<GdKernelScript> Kernels)
{
    public bool HasGdKernels => KernelBases.Count > 0;
}
