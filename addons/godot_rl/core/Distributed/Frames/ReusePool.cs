using System;
using System.Collections.Generic;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// Objects of one kind kept for reuse on the hot path: <see cref="Rent"/> takes a kept one (or makes one the first
/// times), <see cref="Return"/> keeps it again, so receiving and loading allocate nothing once enough are kept. The
/// objects keep their grown storage; the renter refills them. Main thread only.
/// </summary>
internal sealed class ReusePool<T>(Func<T> create) where T : class
{
    readonly Stack<T> _free = new();

    public T Rent() => _free.TryPop(out var item) ? item : create();

    public void Return(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _free.Push(item);
    }
}
