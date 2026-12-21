using System;
using GodotRL.Diagnostics;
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
/// <remarks>
/// <see cref="Allocate"/> returns zeroed storage. Map, Binary and a same-shape copy may write over an input;
/// every other primitive gets distinct storage. Later primitives and <see cref="Download"/> on one thread see
/// earlier results.
/// </remarks>
public abstract class Device
{
    /// <summary>A device without a kernel for an op that has no composite.</summary>
    public static readonly DiagnosticCode MissingOp = new("device.missing_op", Severity.Error,
        "The compute device has no kernel for an operation, and the operation has no fallback.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    [ThreadStatic] static Device? _current;

    /// <summary>The device new tensors go to on this thread; the CPU by default.</summary>
    public static Device Current => _current ?? CpuDevice.Instance;

    /// <summary>Makes this device current until the scope is disposed.</summary>
    public Scope Use()
    {
        var previous = _current;
        _current = this;
        return new Scope(this, previous);
    }

    public abstract DeviceInfo Info { get; }
    public virtual bool Supports(OpKind op) => true;
    public override string ToString() => Info.Name;

    protected internal abstract Storage Allocate(int length);
    protected internal abstract void Upload(ReadOnlySpan<float> source, Storage destination);
    protected internal abstract void Download(Storage source, Span<float> destination);
    protected internal abstract void Fill(Storage destination, float value);
    protected internal abstract void Copy(Storage source, Storage destination);

    /// <summary>
    /// A device whose storage is host memory returns it here, so reads and writes need no copy. Others return
    /// false and get <see cref="Upload"/>/<see cref="Download"/>.
    /// </summary>
    protected internal virtual bool TryGetHostSpan(Storage storage, out Span<float> span)
    {
        span = default;
        return false;
    }

    protected internal abstract void Map(OpKind op, Storage x, Storage o, in OpArgs args);
    /// <summary><c>o = op(a, b)</c> with NumPy broadcasting; <paramref name="oShape"/> is the broadcast of both shapes.</summary>
    protected internal abstract void Binary(OpKind op, Storage a, ReadOnlySpan<int> aShape, Storage b, ReadOnlySpan<int> bShape,
                                            Storage o, ReadOnlySpan<int> oShape);
    protected internal abstract void Broadcast(Storage x, ReadOnlySpan<int> xShape, Storage o, ReadOnlySpan<int> outShape);

    protected internal abstract void SumAll(Storage x, Storage o);
    /// <summary>Sums the middle axis of <c>x [outer, n, inner]</c> into <c>o [outer, inner]</c>.</summary>
    protected internal abstract void SumAxis(Storage x, int outer, int n, int inner, Storage o);
    /// <summary>Maximum over the middle axis; <paramref name="arg"/> gets the first maximum's position as a float.</summary>
    protected internal abstract void MaxAxis(Storage x, int outer, int n, int inner, Storage o, Storage arg);
    protected internal abstract void MaxAxisBackward(Storage g, Storage arg, int outer, int n, int inner, Storage o);
    /// <summary>Adds the sum of squares of <paramref name="x"/> to <paramref name="total"/> (gradient clipping).</summary>
    protected internal abstract double SumSquares(Storage x, double total);
    protected internal abstract void LogSoftmax(Storage x, int rows, int cols, Storage o);
    protected internal abstract void LogSoftmaxBackward(Storage g, Storage y, int rows, int cols, Storage o);

    /// <summary>Sums a broadcast gradient back down to <paramref name="outShape"/>, the shape it was broadcast from.</summary>
    protected internal virtual void ReduceToShape(Storage g, ReadOnlySpan<int> gShape, Storage o, ReadOnlySpan<int> outShape)
    {
        int rank = gShape.Length, lead = rank - outShape.Length;
        Span<int> shape = stackalloc int[rank];
        gShape.CopyTo(shape);
        var current = g;
        for (int axis = 0; axis < rank; axis++)
        {
            int target = axis < lead ? 1 : outShape[axis - lead];
            if (target != 1 || shape[axis] == 1) continue;
            var (outer, n, inner) = ShapeUtil.Split(shape, axis);
            var reduced = Scratch(outer * inner);
            SumAxis(current, outer, n, inner, reduced);
            current = reduced;
            shape[axis] = 1;
        }
        Copy(current, o);
    }

    /// <summary><c>C[m, n] = op(A) · op(B)</c>; A is stored <c>[k, m]</c> when transposed, B <c>[n, k]</c>.</summary>
    protected internal abstract void MatMul(Storage a, Storage b, Storage c, int m, int k, int n, bool transposeA, bool transposeB);
    protected internal abstract void Transpose(Storage x, int rows, int cols, Storage o);
    /// <summary>
    /// For each of <paramref name="rows"/> rows, copies (or with <paramref name="accumulate"/>, adds) <paramref name="count"/>
    /// values from <c>source[sourceOffset + r·sourceStride]</c> to <c>destination[destinationOffset + r·destinationStride]</c>.
    /// </summary>
    protected internal abstract void CopyBlock(Storage source, Storage destination, int rows, int count,
                                               int sourceStride, int sourceOffset, int destinationStride, int destinationOffset,
                                               bool accumulate);
    /// <summary><c>o[r] = x[r, indices[r]]</c>.</summary>
    protected internal abstract void Gather(Storage x, ReadOnlySpan<int> indices, int cols, Storage o);
    protected internal abstract void GatherBackward(Storage g, ReadOnlySpan<int> indices, int cols, Storage o);

    /// <summary>
    /// Runs any op the device knows natively, by <see cref="OpKind"/> (built-in or outside) and its arguments
    /// (<see cref="OpArgs.Of{T}"/> for a family of its own). False: not handled here, the caller composes it.
    /// </summary>
    protected internal virtual bool TryRun(OpKind op, ReadOnlySpan<Storage> inputs, Storage output, in OpArgs args) => false;

    /// <summary>Zeroed working memory: from the thread's arena inside a scope, else newly allocated.</summary>
    protected Storage Scratch(int length) => TensorArena.Current is { } arena ? arena.Rent(this, length) : Allocate(length);

    /// <summary>The storage behind a tensor, for device subclasses and their fused code only.</summary>
    protected static Storage StorageOf(Tensor tensor) => tensor.Storage;

    public readonly struct Scope : IDisposable
    {
        readonly Device? _device;
        readonly Device? _previous;

        internal Scope(Device device, Device? previous)
        {
            _device = device;
            _previous = previous;
        }

        public void Dispose()
        {
            if (_device is null) return;
            if (!ReferenceEquals(_current, _device))
                throw new InvalidOperationException("Device scopes must end in the order they began, on the thread that began them.");
            _current = _previous;
        }
    }
}
