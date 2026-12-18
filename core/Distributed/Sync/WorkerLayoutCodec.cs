using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Sync;

/// <summary>A <see cref="WorkerLayout"/> as two i32: workers, then copies per worker.</summary>
public sealed class WorkerLayoutCodec : ISyncCodec<WorkerLayout>
{
    public static readonly WorkerLayoutCodec Instance = new();

    public void Write(WireBuffer buffer, WorkerLayout value)
    {
        buffer.WriteI32(value.Workers);
        buffer.WriteI32(value.CopiesPerWorker);
    }

    public WorkerLayout Read(ref WireReader reader)
    {
        int workers = reader.ReadI32(), copies = reader.ReadI32();
        if (workers < 1 || copies < 1) throw new WireFormatException($"{workers} × {copies} is not a worker layout.");
        return new WorkerLayout(workers, copies);
    }
}
