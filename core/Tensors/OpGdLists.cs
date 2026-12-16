using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tensors;

/// <summary>The op views <c>rl_catalog.gd</c> lists for the GDScript runtime: built-in ops only, in catalog order.</summary>
public static class OpGdLists
{
    /// <summary>Ops a layer may name as its activation.</summary>
    [GdCatalogList("ACTIVATIONS")]
    public static IEnumerable<string> Activations() =>
        Catalog<OpKind>.All.Where(op => op.IsBuiltin && op.Traits.HasFlag(OpTraits.Activation)).Select(op => op.Id);

    /// <summary>The map functions the GDScript kernels run; math_kernels.gd's table holds exactly these.</summary>
    [GdCatalogList("MAP_FUNCTIONS")]
    public static IEnumerable<string> MapFunctions() => GdKernelOps(OpFamily.Map);

    /// <summary>The binary functions the GDScript kernels run; math_kernels.gd's table holds exactly these.</summary>
    [GdCatalogList("BINARY_FUNCTIONS")]
    public static IEnumerable<string> BinaryFunctions() => GdKernelOps(OpFamily.Binary);

    static IEnumerable<string> GdKernelOps(OpFamily family) =>
        Catalog<OpKind>.All.Where(op => op.IsBuiltin && op.Family == family && op.Gd == GdSupport.Kernel).Select(op => op.Id);
}
