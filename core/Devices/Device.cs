using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>Device memory holding a tensor's values. Only devices and their fused code see it.</summary>
public abstract class Storage
{
    protected Storage(Device device, int length)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        Device = device;
        Length = length;
    }

    public Device Device { get; }
    public int Length { get; }
}

/// <summary>What a device is, for logs and run.json.</summary>
public sealed record DeviceInfo(string Name, string Kind, int Threads);

/// <summary>
/// The storage-level compute seam. Tensor ops work out shapes, then call these primitives. A device that
/// lacks an op returns false from <see cref="Supports"/>; fused paths are capability interfaces
/// (<see cref="IFusedAdam"/>), never virtuals here. An op family the primitives do not cover (an outside conv)
/// asks <see cref="TryRun"/> first and falls back to its own composition when the device declines.
/// </summary>
public abstract class Device
{
    [ThreadStatic] static Device? _current;

    /// <summary>The device new tensors go to on this thread; the CPU by default.</summary>
    public static Device Current => _current ?? CpuDevice.Instance;

    /// <summary>Makes this device current until the scope is disposed.</summary>
    public Scope Use()
    {
        var previous = _current;
        _current = this;
        return new Scope(previous);
    }

    public abstract DeviceInfo Info { get; }
    public virtual bool Supports(OpKind op) => true;

    protected internal abstract Storage Allocate(int length);
    protected internal abstract void Upload(ReadOnlySpan<float> source, Storage destination);
    protected internal abstract void Download(Storage source, Span<float> destination);
    protected internal abstract void Fill(Storage destination, float value);
    protected internal abstract void Copy(Storage source, Storage destination);

    protected internal abstract void Map(OpKind op, Storage x, Storage o, in OpArgs args);
    protected internal abstract void Binary(OpKind op, Storage a, ReadOnlySpan<int> aShape, Storage b, ReadOnlySpan<int> bShape,
                                            Storage o, ReadOnlySpan<int> oShape);
    protected internal abstract void Broadcast(Storage x, ReadOnlySpan<int> xShape, Storage o, ReadOnlySpan<int> outShape);

    protected internal abstract void SumAll(Storage x, Storage o);
    protected internal abstract void SumAxis(Storage x, int outer, int n, int inner, Storage o);
    protected internal abstract void MaxAxis(Storage x, int outer, int n, int inner, Storage o, Storage arg);
    protected internal abstract void MaxAxisBackward(Storage g, Storage arg, int outer, int n, int inner, Storage o);
    /// <summary>Adds the sum of squares of <paramref name="x"/> to <paramref name="total"/> (gradient clipping).</summary>
    protected internal abstract double SumSquares(Storage x, double total);
    protected internal abstract void LogSoftmax(Storage x, int rows, int cols, Storage o);
    protected internal abstract void LogSoftmaxBackward(Storage g, Storage y, int rows, int cols, Storage o);

    protected internal abstract void MatMul(Storage a, Storage b, Storage c, int m, int k, int n, bool transposeA, bool transposeB);
    protected internal abstract void Transpose(Storage x, int rows, int cols, Storage o);
    protected internal abstract void CopyBlock(Storage source, Storage destination, int rows, int count,
                                               int sourceStride, int sourceOffset, int destinationStride, int destinationOffset);
    protected internal abstract void Gather(Storage x, ReadOnlySpan<int> indices, int cols, Storage o);
    protected internal abstract void GatherBackward(Storage g, ReadOnlySpan<int> indices, int cols, Storage o);

    /// <summary>
    /// Runs any op the device knows natively, by <see cref="OpKind"/> (built-in or outside) and its arguments
    /// (<see cref="OpArgs.Of{T}"/> for a family of its own). False: not handled here, the caller composes it.
    /// </summary>
    protected internal virtual bool TryRun(OpKind op, ReadOnlySpan<Storage> inputs, Storage output, in OpArgs args) => false;

    public readonly struct Scope : IDisposable
    {
        readonly Device? _previous;
        internal Scope(Device? previous) => _previous = previous;
        public void Dispose() => _current = _previous;
    }
}
