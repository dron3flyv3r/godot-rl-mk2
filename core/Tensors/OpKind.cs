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

/// <summary>An op's CPU kernel over a whole tensor (Map family): one call per tensor, never per element.</summary>
public delegate void CpuMap(ReadOnlySpan<float> x, Span<float> o, in OpArgs args);

/// <summary>An op's CPU kernel over two same-shaped operands (Binary family); the device handles broadcasting.</summary>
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
                    BackwardRule? backward, OpLowering? lowering, Func<Tensor, Tensor>? composite)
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
    /// <summary>The GDScript runtime (web, non-.NET builds) can run this op: it is in <see cref="Ops.GdScriptKernels"/>.</summary>
    public bool HasGdScriptKernel => Ops.GdScriptKernels.Contains(this);

    public static OpKind Map(string id, string label, CpuMap cpu, BackwardRule? backward,
                             OpTraits traits = OpTraits.None, Func<Tensor, Tensor>? composite = null) =>
        new(id, label, OpFamily.Map, traits, cpu, null, backward, null, composite);

    public static OpKind Binary(string id, string label, CpuBinary cpu, BackwardRule? backward) =>
        new(id, label, OpFamily.Binary, OpTraits.None, null, cpu, backward, null, null);

    /// <summary>
    /// An op family outside Map and Binary (an outside convolution): a device runs it natively through
    /// <c>Device.TryRun</c> (arguments in <see cref="OpArgs.Of{T}"/>) or declines, and the caller composes it.
    /// </summary>
    public static OpKind Function(string id, string label, BackwardRule? backward, OpTraits traits = OpTraits.None) =>
        new(id, label, OpFamily.Function, traits, null, null, backward, null, null);

    internal static OpKind Builtin(string id, string label, OpFamily family, BackwardRule? backward,
                                   OpTraits traits = OpTraits.None) =>
        new(id, label, family, traits, null, null, backward, null, null);
}
