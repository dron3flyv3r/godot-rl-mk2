using System;
using System.Collections.Generic;
using GodotRL.Devices;

namespace GodotRL.Tensors;

/// <summary>
/// Reuses tensor storage across repeated computations (a training step, a decision), so the hot loop
/// allocates almost nothing after warm-up.
/// </summary>
/// <remarks>
/// <para><c>using (arena.Begin()) { ... }</c>: every tensor operation on this thread takes its storage from
/// the arena, on whatever device it runs; when the scope ends the storage goes back for the next scope.
/// A tensor created inside a scope is valid only inside it: reading it afterwards throws.</para>
/// <para>Reused storage is zeroed, so results are the same with and without an arena. One arena serves
/// one thread at a time.</para>
/// </remarks>
public sealed class TensorArena
{
    [ThreadStatic] static TensorArena? _current;

    // Free storage per device, by length. Usually one device: the last one is kept at hand.
    readonly List<(Device Device, Dictionary<int, Stack<Storage>> Free)> _pools = new();
    Device? _lastDevice;
    Dictionary<int, Stack<Storage>>? _lastPool;
    readonly List<Storage> _rented = new();
    readonly Dictionary<int, Stack<float[]>> _freeHost = new();
    readonly List<float[]> _rentedHost = new();
    readonly Dictionary<int, Stack<int[]>> _freeIndices = new();
    readonly List<int[]> _rentedIndices = new();
    bool _active;

    public static TensorArena? Current => _current;

    internal int Generation { get; private set; } = 1;

    /// <summary>Storage blocks created so far (each is reused afterwards).</summary>
    public int ArrayCount { get; private set; }

    /// <summary>Values in all storage created so far.</summary>
    public long FloatCount { get; private set; }

    public Scope Begin()
    {
        if (_active) throw new InvalidOperationException("This TensorArena already has an open scope.");
        _active = true;
        var previous = _current;
        _current = this;
        return new Scope(this, previous);
    }

    /// <summary>Zeroed storage of <paramref name="length"/> values on <paramref name="device"/>, back to the pool when the scope ends.</summary>
    internal Storage Rent(Device device, int length)
    {
        var pool = PoolOf(device);
        Storage storage;
        if (pool.TryGetValue(length, out var stack) && stack.Count > 0)
        {
            storage = stack.Pop();
            if (length > 0) device.Fill(storage, 0f);
        }
        else
        {
            storage = device.Allocate(length);
            ArrayCount++;
            FloatCount += length;
        }
        _rented.Add(storage);
        return storage;
    }

    /// <summary>A zeroed host array (copies of values from devices without host memory), back to the pool when the scope ends.</summary>
    internal float[] RentHost(int length)
    {
        if (length == 0) return Array.Empty<float>();
        float[] array;
        if (_freeHost.TryGetValue(length, out var stack) && stack.Count > 0)
        {
            array = stack.Pop();
            Array.Clear(array);
        }
        else array = new float[length];
        _rentedHost.Add(array);
        return array;
    }

    /// <summary>A host index array (gather indices an op keeps for its backward pass), back to the pool when the scope ends.</summary>
    internal int[] RentIndices(int length)
    {
        if (length == 0) return Array.Empty<int>();
        int[] array = _freeIndices.TryGetValue(length, out var stack) && stack.Count > 0 ? stack.Pop() : new int[length];
        _rentedIndices.Add(array);
        return array;
    }

    Dictionary<int, Stack<Storage>> PoolOf(Device device)
    {
        if (ReferenceEquals(device, _lastDevice)) return _lastPool!;
        Dictionary<int, Stack<Storage>>? pool = null;
        foreach (var (d, free) in _pools)
            if (ReferenceEquals(d, device)) pool = free;
        if (pool is null)
        {
            pool = new Dictionary<int, Stack<Storage>>();
            _pools.Add((device, pool));
        }
        _lastDevice = device;
        _lastPool = pool;
        return pool;
    }

    void End(TensorArena? previous)
    {
        foreach (var storage in _rented)
        {
            var pool = PoolOf(storage.Device);
            if (!pool.TryGetValue(storage.Length, out var stack)) pool[storage.Length] = stack = new Stack<Storage>();
            stack.Push(storage);
        }
        _rented.Clear();
        foreach (var array in _rentedHost)
        {
            if (!_freeHost.TryGetValue(array.Length, out var stack)) _freeHost[array.Length] = stack = new Stack<float[]>();
            stack.Push(array);
        }
        _rentedHost.Clear();
        foreach (var array in _rentedIndices)
        {
            if (!_freeIndices.TryGetValue(array.Length, out var stack)) _freeIndices[array.Length] = stack = new Stack<int[]>();
            stack.Push(array);
        }
        _rentedIndices.Clear();
        Generation++;
        _active = false;
        _current = previous;
    }

    public readonly struct Scope : IDisposable
    {
        readonly TensorArena? _arena;
        readonly TensorArena? _previous;

        internal TensorArena Arena => _arena!;

        internal Scope(TensorArena arena, TensorArena? previous)
        {
            _arena = arena;
            _previous = previous;
        }

        public void Dispose()
        {
            if (_arena is null) return;
            if (_current != _arena) throw new InvalidOperationException("TensorArena scopes must end in the order they began, on the thread that began them.");
            _arena.End(_previous);
        }
    }
}
