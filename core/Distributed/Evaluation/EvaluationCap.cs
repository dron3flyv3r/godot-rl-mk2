using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Evaluation;

/// <summary>
/// What bounds an evaluation so it can never stall a round (zero means no bound). An episode that has taken
/// <see cref="MaxEpisodeSteps"/> decisions is ended as truncated and counted with what it earned so far. An evaluation
/// that has run <see cref="MaxSeconds"/> of wall time in a process ends there, and every episode it left open is ended
/// as truncated the same way. Both are checked at the process's decisions, and the report says how many episodes were truncated.
/// </summary>
public readonly record struct EvaluationCap(int MaxEpisodeSteps, float MaxSeconds)
{
    public static EvaluationCap None => default;

    public bool HasStepCap => MaxEpisodeSteps > 0;
    public bool HasTimeCap => MaxSeconds > 0f;

    public void Write(WireBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        buffer.WriteI32(MaxEpisodeSteps);
        buffer.WriteF32(MaxSeconds);
    }

    public static EvaluationCap Read(ref WireReader reader) => new(reader.ReadI32(), reader.ReadF32());
}
