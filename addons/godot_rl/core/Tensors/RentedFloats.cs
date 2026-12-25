using System;
using System.Buffers;

namespace GodotRL.Tensors;

/// <summary>
/// Working memory of a kernel from the shared pool: at least the asked length, <b>not</b> zeroed, returned on dispose.
/// Any thread may rent; the pool frees what is unused, so memory does not grow with the number of calls.
/// </summary>
internal readonly struct RentedFloats(int length) : IDisposable
{
    public float[] Array { get; } = ArrayPool<float>.Shared.Rent(length);

    public void Dispose() => ArrayPool<float>.Shared.Return(Array);
}
