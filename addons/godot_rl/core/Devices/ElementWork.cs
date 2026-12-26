using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>Elementwise kernels over whole arrays, split over threads when the arrays are large.</summary>
internal static class ElementWork
{
    /// <summary>Values one thread takes at a time. A multiple of every vector width, so only the array's end is a partial vector.</summary>
    const int ValueBlock = 1 << 15;

    /// <summary>What one value costs in multiply-adds: moving it through memory is most of the work.</summary>
    const int ValueCost = 4;

    public static void Map(CpuMap kernel, float[] x, float[] o, in OpArgs args) =>
        CpuThreads.For(o.Length, ValueBlock, (long)o.Length * ValueCost, new MapWork(kernel, x, o, args));

    public static void Binary(CpuBinary kernel, float[] a, float[] b, float[] o) =>
        CpuThreads.For(o.Length, ValueBlock, (long)o.Length * ValueCost, new BinaryWork(kernel, a, b, o));

    readonly struct MapWork(CpuMap kernel, float[] x, float[] o, OpArgs args) : IRangeWork
    {
        public void Run(int start, int end) => kernel(x.AsSpan(start, end - start), o.AsSpan(start, end - start), args);
    }

    readonly struct BinaryWork(CpuBinary kernel, float[] a, float[] b, float[] o) : IRangeWork
    {
        public void Run(int start, int end) =>
            kernel(a.AsSpan(start, end - start), b.AsSpan(start, end - start), o.AsSpan(start, end - start));
    }
}
