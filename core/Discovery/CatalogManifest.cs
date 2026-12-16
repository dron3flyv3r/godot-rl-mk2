using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Fields;
using GodotRL.NN.Layers;
using GodotRL.Tensors;

namespace GodotRL.Discovery;

/// <summary>What a built-in GDScript kernel serves: an action head or a layer node.</summary>
public enum GdKernelRole : byte { Head = 0, Layer = 1 }

/// <summary>
/// A built-in GDScript kernel: the descriptor id it runs, the script it lives in (<c>res://…</c>) and the inner
/// class (empty when the script itself is the kernel).
/// </summary>
public sealed record GdKernelScript(string Id, GdKernelRole Role, string ScriptPath, string InnerClass);

/// <summary>Serializable snapshot of the catalog: what <c>Codegen</c> turns into <c>rl_catalog.gd</c>.</summary>
public sealed record CatalogManifest
{
    public IReadOnlyList<Entry> Ops { get; init; } = Array.Empty<Entry>();
    public IReadOnlyList<Entry> Layers { get; init; } = Array.Empty<Entry>();
    public IReadOnlyList<Entry> Heads { get; init; } = Array.Empty<Entry>();
    public IReadOnlyList<Entry> Algorithms { get; init; } = Array.Empty<Entry>();
    public IReadOnlyList<Entry> ValueKinds { get; init; } = Array.Empty<Entry>();
    /// <summary>Ops a layer may name as its activation, in catalog order.</summary>
    public IReadOnlyList<string> Activations { get; init; } = Array.Empty<string>();
    /// <summary>The GDScript kernels the manifest was measured against that run a descriptor: heads, then layers, in catalog order.</summary>
    public IReadOnlyList<GdKernelScript> GdKernels { get; init; } = Array.Empty<GdKernelScript>();
    public int ModelFormat { get; init; } = FormatVersion.NewestReadable;

    /// <summary>One descriptor as GDScript sees it.</summary>
    public sealed record Entry(string Id, string Label, bool IsBuiltin, int Since, GdSupport Gd);

    /// <summary>The catalogs as they are, without GDScript kernels (every head and layer is <see cref="GdSupport.None"/>).</summary>
    public static CatalogManifest Build() => Build([]);

    /// <summary>
    /// The catalogs measured against GDScript kernels: a head or layer is <see cref="GdSupport.Kernel"/> when a kernel
    /// with its id exists. A kernel whose id names no descriptor is left out.
    /// </summary>
    public static CatalogManifest Build(IReadOnlyList<GdKernelScript> gdKernels)
    {
        var heads = Catalog<ActionHeadKind>.All;
        var layers = Catalog<LayerType>.All;
        var headKernels = KernelsById(gdKernels, GdKernelRole.Head);
        var layerKernels = KernelsById(gdKernels, GdKernelRole.Layer);

        return new CatalogManifest
        {
            Ops = Catalog<OpKind>.All.Select(op => Of(op, op.Gd)).ToArray(),
            Layers = layers.Select(l => Of(l, layerKernels.ContainsKey(l.Id) ? GdSupport.Kernel : GdSupport.None)).ToArray(),
            Heads = heads.Select(h => Of(h, headKernels.ContainsKey(h.Id) ? GdSupport.Kernel : GdSupport.None)).ToArray(),
            Algorithms = Catalog<AlgorithmKind>.All.Select(a => Of(a, GdSupport.None)).ToArray(),
            ValueKinds = Catalog<ValueKind>.All.Select(v => Of(v, GdSupport.None)).ToArray(),
            Activations = Catalog<OpKind>.All.Where(op => op.Traits.HasFlag(OpTraits.Activation)).Select(op => op.Id).ToArray(),
            GdKernels = heads.Where(h => headKernels.ContainsKey(h.Id)).Select(h => headKernels[h.Id])
                .Concat(layers.Where(l => layerKernels.ContainsKey(l.Id)).Select(l => layerKernels[l.Id]))
                .ToArray(),
        };
    }

    static Dictionary<string, GdKernelScript> KernelsById(IReadOnlyList<GdKernelScript> kernels, GdKernelRole role)
    {
        var byId = new Dictionary<string, GdKernelScript>(StringComparer.Ordinal);
        foreach (var k in kernels)
            if (k.Role == role) byId.TryAdd(k.Id, k);
        return byId;
    }

    static Entry Of(Descriptor d, GdSupport gd) => new(d.Id, d.Label, d.IsBuiltin, d.Since, gd);
}
