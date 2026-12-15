using System;
using GodotRL.NN.Layers;

namespace GodotRL.Inference.Kernels;

/// <summary><c>y = act(x·W + b)</c>, W <c>[in, out]</c>; SIMD over rows.</summary>
public static class LinearKernel
{
    public static IInferenceKernel Create(LinearSettings settings, KernelContext context) => throw new NotImplementedException();
}

/// <summary>An elementwise op (activation, clamp, affine) from the op table's CPU map.</summary>
public static class MapKernel
{
    public static IInferenceKernel Create(MapSettings settings, KernelContext context) => throw new NotImplementedException();
}

/// <summary>An elementwise binary op of two inputs (or an input and a constant).</summary>
public static class BinaryKernel
{
    public static IInferenceKernel Create(BinarySettings settings, KernelContext context) => throw new NotImplementedException();
}

/// <summary>A fixed or trained row, repeated for every input row (a Gaussian's log std).</summary>
public static class ConstantKernel
{
    public static IInferenceKernel Create(ConstantSettings settings, KernelContext context) => throw new NotImplementedException();
}

/// <summary>Joins inputs along the last axis.</summary>
public static class ConcatKernel
{
    public static IInferenceKernel Create(ConcatSettings settings, KernelContext context) => throw new NotImplementedException();
}
