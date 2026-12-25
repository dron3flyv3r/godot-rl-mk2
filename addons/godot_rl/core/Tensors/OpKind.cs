using System;
using GodotRL.Discovery;
using GodotRL.Tracing;

namespace GodotRL.Tensors;

/// <summary>The family of an op: which device primitive runs it and how the GDScript runtime groups it.</summary>
public enum OpFamily : byte { Map, Binary, Reduce, Shape, Linear, Convolution, Function, Internal }

[Flags]
public enum OpTraits : byte
{
    None = 0,
    /// <summary>Usable as a layer's activation; listed in the generated <c>RLActivation</c>.</summary>
    Activation = 1,
    /// <summary>Output rows depend on more than one input row.</summary>
    MixesRows = 2,
    NotDifferentiable = 4,
}

/// <summary>
/// An op's CPU kernel over many values (Map family), never one call per element. Each output must depend on its own input
/// only: a large tensor is handed over in parts, from several threads.
/// </summary>
public delegate void CpuMap(ReadOnlySpan<float> x, Span<float> o, in OpArgs args);

/// <summary>
/// An op's CPU kernel over two same-shaped operands (Binary family); the device handles broadcasting. Called for parts of
/// large tensors from several threads, like <see cref="CpuMap"/>.
/// </summary>
public delegate void CpuBinary(ReadOnlySpan<float> a, ReadOnlySpan<float> b, Span<float> o);

/// <summary>Writes the gradient of each input from the output gradient, in tensor ops.</summary>
public delegate void BackwardRule(in BackwardContext c, Span<Tensor?> inputGrads);

/// <summary>Rewrites an op into the primitive set when a model is traced for export.</summary>
public delegate LoweredValue OpLowering(LoweringContext c, ReadOnlySpan<Tensor> inputs, Tensor result, in OpArgs args);

/// <summary>
/// One tensor op: its id (the string in model files and GDScript tables), CPU dispatch, backward rule and
/// lowering. Built-ins sit in <see cref="Ops"/>; outside code adds Map and Binary ops with the same factories.
/// </summary>
public sealed class OpKind : Descriptor
{
    readonly string _id, _label;

    internal OpKind(string id, string label, OpFamily family, OpTraits traits, CpuMap? cpuMap, CpuBinary? cpuBinary,
                    BackwardRule? backward, OpLowering? lowering, Func<Tensor, Tensor>? composite, GdSupport gd)
    {
        _id = id;
        _label = label;
        Family = family;
        Traits = traits;
        CpuMap = cpuMap;
        CpuBinary = cpuBinary;
        Backward = backward;
        Lowering = lowering;
        Composite = composite;
        Gd = gd;
    }

    public override string Id => _id;
    public override string Label => _label;
    public OpFamily Family { get; }
    public OpTraits Traits { get; }
    public CpuMap? CpuMap { get; }
    public CpuBinary? CpuBinary { get; }
    /// <summary>Null: not differentiable.</summary>
    public BackwardRule? Backward { get; }
    /// <summary>Null: the op exports as itself (a GDScript kernel with this id exists) or fails with <c>op.no_primitive</c>.</summary>
    public OpLowering? Lowering { get; }
    /// <summary>The op written as other ops: the fallback on a device without a kernel for it.</summary>
    public Func<Tensor, Tensor>? Composite { get; }
    /// <summary>
    /// How the GDScript runtime (web, non-.NET builds) runs this op. <see cref="GdSupport.Kernel"/> on a Map or Binary
    /// op: <c>RLCatalog.MAP_FUNCTIONS</c>/<c>BINARY_FUNCTIONS</c> list it and the GDScript map or binary kernel has a
    /// function for its id.
    /// </summary>
    public GdSupport Gd { get; }
    public bool HasGdScriptKernel => Gd == GdSupport.Kernel;

    public static OpKind Map(string id, string label, CpuMap cpu, BackwardRule? backward,
                             OpTraits traits = OpTraits.None, Func<Tensor, Tensor>? composite = null, GdSupport gd = GdSupport.None) =>
        new(id, label, OpFamily.Map, traits, cpu, null, backward, null, composite, gd);

    public static OpKind Binary(string id, string label, CpuBinary cpu, BackwardRule? backward, GdSupport gd = GdSupport.None) =>
        new(id, label, OpFamily.Binary, OpTraits.None, null, cpu, backward, null, null, gd);

    /// <summary>
    /// An op family outside Map and Binary (an outside convolution): a device runs it natively through
    /// <c>Device.TryRun</c> (arguments in <see cref="OpArgs.Of{T}"/>) or declines, and the caller composes it.
    /// </summary>
    public static OpKind Function(string id, string label, BackwardRule? backward, OpTraits traits = OpTraits.None) =>
        new(id, label, OpFamily.Function, traits, null, null, backward, null, null, GdSupport.None);

    internal static OpKind Builtin(string id, string label, OpFamily family, BackwardRule? backward,
                                   OpTraits traits = OpTraits.None) =>
        new(id, label, family, traits, null, null, backward, null, null, GdSupport.None);
}
