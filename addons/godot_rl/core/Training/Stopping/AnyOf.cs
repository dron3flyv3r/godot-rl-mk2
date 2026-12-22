using System;

namespace GodotRL.Training.Stopping;

/// <summary>
/// Met once any member is met.
/// <para>The reason is the first met member's.</para>
/// </summary>
public sealed class AnyOf(params StopCondition[] members) : StopConditionGroup(members)
{
    protected override string? Answer(ReadOnlySpan<string?> answers)
    {
        foreach (string? answer in answers)
            if (answer is not null) return answer;
        return null;
    }
}
