using System;

namespace GodotRL.Devices;

/// <summary>
/// Splits large kernels over threads. Safe to use from several threads at once and inside itself (the learner updates in
/// the background while the game decides): every call has its own state, and the calling thread always works too.
/// </summary>
internal static class CpuThreads
{
    static int _maxThreads = Math.Max(1, Environment.ProcessorCount);

    public static int MaxThreads
    {
        get => _maxThreads;
        set => _maxThreads = Math.Max(1, value);
    }

    /// <summary>
    /// Multiply-adds per thread worth starting a thread for. A 64×128·128×128 product (~1M, one PPO minibatch
    /// layer) runs in ~20 µs on one core, about what handing it to other threads costs.
    /// </summary>
    public static long ParallelThreshold { get; set; } = 1 << 21;

    /// <summary>Threads worth using for <paramref name="work"/> multiply-adds in <paramref name="blocks"/> independent blocks.</summary>
    public static int ThreadsFor(int blocks, long work) =>
        (int)Math.Clamp(work / Math.Max(1, ParallelThreshold), 1, Math.Min(_maxThreads, Math.Max(1, blocks)));

    /// <summary>
    /// Runs <paramref name="body"/> over [0, <paramref name="count"/>): in one call on this thread (no allocation), or, when
    /// <paramref name="work"/> multiply-adds are worth it, block by block on several threads. Each thread takes the next
    /// free block, so slow cores take fewer. Every block starts at a multiple of <paramref name="blockSize"/>.
    /// </summary>
    public static void For<TWork>(int count, int blockSize, long work, in TWork body) where TWork : struct, IRangeWork
    {
        if (count <= 0) return;
        int threads = ThreadsFor((count + blockSize - 1) / blockSize, work);
        if (threads < 2) body.Run(0, count);
        else new SharedRange<TWork>(count, blockSize, body).Run(threads);
    }
}
