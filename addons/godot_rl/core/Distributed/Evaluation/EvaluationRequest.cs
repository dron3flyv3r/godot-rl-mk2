using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// The learner asks one process to play <see cref="Episodes"/> evaluation episodes of <see cref="Behavior"/> with the
/// weights of <see cref="PolicyVersion"/>: its share of one evaluation (<see cref="EvaluationSplit"/>), bounded by <see cref="Cap"/>.
/// </summary>
public readonly record struct EvaluationRequest(BehaviorHandle Behavior, int PolicyVersion, int Episodes, EvaluationCap Cap = default)
{
    public void Write(WireBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        buffer.WriteU16(Behavior.Value);
        buffer.WriteI32(PolicyVersion);
        buffer.WriteI32(Episodes);
        Cap.Write(buffer);
    }

    public static EvaluationRequest Read(ReadOnlyMemory<byte> payload)
    {
        var reader = new WireReader(payload);
        var request = new EvaluationRequest(new BehaviorHandle(reader.ReadU16()), reader.ReadI32(), reader.ReadI32(), EvaluationCap.Read(ref reader));
        reader.ExpectEnd();
        return request;
    }
}
