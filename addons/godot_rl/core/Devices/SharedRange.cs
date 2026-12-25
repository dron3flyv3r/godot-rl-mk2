using System;
using System.Threading;
using System.Threading.Tasks;

namespace GodotRL.Devices;

/// <summary>One range being worked on by several threads: each takes the next free block until none is left.</summary>
internal sealed class SharedRange<TWork>(int count, int blockSize, TWork work) where TWork : struct, IRangeWork
{
    readonly TWork _work = work;
    int _taken = -1;

    public void Run(int threads) =>
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, _ => TakeBlocks());

    void TakeBlocks()
    {
        for (long start = NextStart(); start < count; start = NextStart())
            _work.Run((int)start, (int)Math.Min(count, start + blockSize));
    }

    long NextStart() => (long)Interlocked.Increment(ref _taken) * blockSize;
}
