using System;

namespace GodotRL.Training.Stopping;

/// <summary>
/// Met once every member is met at the same check.
/// <para>The reason joins theirs with "and".</para>
/// </summary>
public sealed class AllOf(params StopCondition[] members) : StopConditionGroup(members)
{
    protected override string? Answer(ReadOnlySpan<string?> answers)
    {
        foreach (string? answer in answers)
            if (answer is null) return null;
        return string.Join(" and ", answers.ToArray());
    }
}
