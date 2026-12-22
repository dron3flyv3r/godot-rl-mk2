using System;
using System.Collections.Generic;

namespace GodotRL.Training.Stopping;

/// <summary>
/// Several stop conditions combined into one.
/// <para>Every check asks every member, so a member that keeps state sees every check; the group then answers from all of their answers.</para>
/// </summary>
public abstract class StopConditionGroup : StopCondition
{
    readonly StopCondition[] _members;
    readonly string?[] _answers;

    protected StopConditionGroup(StopCondition[] members)
    {
        ArgumentNullException.ThrowIfNull(members);
        if (members.Length == 0) throw new ArgumentException("A group needs at least one condition.", nameof(members));
        if (Array.IndexOf(members, null) >= 0) throw new ArgumentException("A group's conditions cannot be null.", nameof(members));
        _members = (StopCondition[])members.Clone();
        _answers = new string?[members.Length];
    }

    /// <summary>The combined conditions.</summary>
    public IReadOnlyList<StopCondition> Members => _members;

    public sealed override string? Check(TrainingContext ctx)
    {
        for (int i = 0; i < _members.Length; i++) _answers[i] = _members[i].Check(ctx);
        return Answer(_answers);
    }

    /// <summary>The group's answer from its members' answers (null: that member is not met), in member order.</summary>
    protected abstract string? Answer(ReadOnlySpan<string?> answers);
}
