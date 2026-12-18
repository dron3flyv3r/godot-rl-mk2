using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// The learner asks one process to play <see cref="Episodes"/> evaluation episodes of <see cref="Behavior"/> with the
/// weights of <see cref="PolicyVersion"/>: its share of one evaluation (<see cref="EvaluationSplit"/>).
/// </summary>
public readonly record struct EvaluationRequest(string Behavior, int PolicyVersion, int Episodes)
{
    public void Write(WireBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        buffer.WriteString(Behavior);
        buffer.WriteI32(PolicyVersion);
        buffer.WriteI32(Episodes);
    }

    public static EvaluationRequest Read(ReadOnlyMemory<byte> payload)
    {
        var reader = new WireReader(payload);
        var request = new EvaluationRequest(reader.ReadString(), reader.ReadI32(), reader.ReadI32());
        reader.ExpectEnd();
        return request;
    }
}
