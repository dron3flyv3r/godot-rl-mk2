using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// What one process played for an <see cref="EvaluationRequest"/>: the episodes that ended, and their reward and length
/// summed in the order they ended. The learner merges the sums of every process in worker-id order.
/// </summary>
public readonly record struct EvaluationReport(BehaviorHandle Behavior, int PolicyVersion, int Episodes, double RewardSum, double LengthSum)
{
    public void Write(WireBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        buffer.WriteU16(Behavior.Value);
        buffer.WriteI32(PolicyVersion);
        buffer.WriteI32(Episodes);
        buffer.WriteF64(RewardSum);
        buffer.WriteF64(LengthSum);
    }

    public static EvaluationReport Read(ReadOnlyMemory<byte> payload)
    {
        var reader = new WireReader(payload);
        var report = new EvaluationReport(new BehaviorHandle(reader.ReadU16()), reader.ReadI32(), reader.ReadI32(), reader.ReadF64(), reader.ReadF64());
        reader.ExpectEnd();
        return report;
    }
}
