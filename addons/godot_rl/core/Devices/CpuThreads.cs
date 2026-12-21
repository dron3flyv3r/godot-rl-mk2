using System;
using System.Threading.Tasks;

namespace GodotRL.Devices;

/// <summary>How many threads the CPU device may use for large matrix products.</summary>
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

    /// <summary>
    /// How many contiguous ranges of <paramref name="count"/> rows (multiples of <paramref name="granularity"/>) to
    /// split <paramref name="work"/> multiply-adds into; below 2 the caller runs on its own thread.
    /// </summary>
    public static int ChunksFor(int count, long work, int granularity) =>
        (int)Math.Min(Math.Min(_maxThreads, work / Math.Max(1, ParallelThreshold)), count / Math.Max(1, granularity));

    /// <summary>Runs <paramref name="body"/>(start, end) over <paramref name="chunks"/> contiguous ranges in parallel.</summary>
    public static void ForRanges(int count, int chunks, int granularity, Action<int, int> body)
    {
        int units = (count + granularity - 1) / granularity;
        Parallel.For(0, chunks, new ParallelOptions { MaxDegreeOfParallelism = chunks }, c =>
        {
            int start = (int)((long)units * c / chunks) * granularity;
            int end = Math.Min(count, (int)((long)units * (c + 1) / chunks) * granularity);
            if (start < end) body(start, end);
        });
    }
}
