using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Tensors;

/// <summary>
/// A custom differentiable op from outside the op table: forward with autograd off, backward in tensor
/// ops, recorded under its <see cref="OpAttribute"/> id. Exports as its forward ops.
/// </summary>
public abstract class TensorFunction
{
    public Tensor Apply(params ReadOnlySpan<Tensor> inputs)
    {
        if (inputs.Length == 0) throw new ArgumentException("A tensor function needs at least one input.", nameof(inputs));
        var kind = FunctionKinds.Of(GetType());
        var ctx = new FunctionContext(this, inputs[0].Device);
        Tensor output;
        using (Autograd.NoGrad()) output = Forward(ctx, inputs);
        return Tensor.Result(output.Storage, output.ShapeArray, kind, OpArgs.Of(ctx), inputs);
    }

    protected abstract Tensor Forward(FunctionContext ctx, ReadOnlySpan<Tensor> inputs);
    protected abstract void Backward(FunctionContext ctx, Tensor grad, Span<Tensor?> inputGrads);

    internal void RunBackward(FunctionContext ctx, Tensor grad, Span<Tensor?> inputGrads) => Backward(ctx, grad, inputGrads);
}

/// <summary><c>[Op("lab.my_op")]</c> on a <see cref="TensorFunction"/>: its stable id.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OpAttribute(string id) : Attribute
{
    public string Id { get; } = id;
    public string? Label { get; init; }
}

/// <summary>Saves tensors between a <see cref="TensorFunction"/>'s forward and backward.</summary>
public sealed class FunctionContext
{
    readonly List<Tensor> _saved = new();
    readonly Device _device;

    internal FunctionContext(TensorFunction function, Device device)
    {
        Function = function;
        _device = device;
    }

    internal TensorFunction Function { get; }

    /// <summary>True under a trace: take the plain tensor-op path so the trace records it.</summary>
    public bool Tracing => false;

    public void Save(params ReadOnlySpan<Tensor> tensors)
    {
        foreach (var t in tensors) _saved.Add(t);
    }

    /// <summary>
    /// Host values of any tensor, leaf or not (autograd is off inside <c>Forward</c>), so a function can run its own
    /// managed kernel; downloads from a non-host device. Not under <see cref="Tracing"/>.
    /// </summary>
    public ReadOnlySpan<float> Read(Tensor tensor) => tensor.Read();

    /// <summary>A new leaf for the function's output, filled by the caller's kernel.</summary>
    public Tensor Output(params ReadOnlySpan<int> shape) => Tensor.Zeros(_device, shape);

    public Tensor Saved(int index) => _saved[index];
}

/// <summary>The one <see cref="OpKind"/> of each <see cref="TensorFunction"/> class, made once from its <see cref="OpAttribute"/>.</summary>
internal static class FunctionKinds
{
    static readonly ConcurrentDictionary<Type, OpKind> Kinds = new();

    public static OpKind Of(Type functionType) => Kinds.GetOrAdd(functionType, Create);

    static OpKind Create(Type type)
    {
        var attribute = type.GetCustomAttribute<OpAttribute>(inherit: false)
            ?? throw new InvalidOperationException($"{type.Name} needs [Op(\"owner.id\")] to give its op a stable id.");
        return OpKind.Function(attribute.Id, attribute.Label ?? type.Name, RunBackward);
    }

    static void RunBackward(in BackwardContext c, Span<Tensor?> inputGrads)
    {
        var ctx = c.Args.Payload<FunctionContext>();
        ctx.Function.RunBackward(ctx, c.Grad, inputGrads);
    }
}

/// <summary>Synthesizes the op of every <c>[Op]</c> <see cref="TensorFunction"/> class for the op catalog.</summary>
public sealed class TensorFunctionSource : DescriptorSource<OpKind>
{
    public override Type Marker => typeof(OpAttribute);

    public override IEnumerable<OpKind> From(Type type, DiagnosticList problems)
    {
        if (!typeof(TensorFunction).IsAssignableFrom(type) || type.GetCustomAttribute<OpAttribute>(inherit: false) is null) yield break;
        if (type.IsAbstract)
        {
            problems.Error(CatalogCodes.BadDeclaration, type.FullName ?? type.Name, "[Op] is on an abstract class.");
            yield break;
        }
        yield return FunctionKinds.Of(type);
    }
}
