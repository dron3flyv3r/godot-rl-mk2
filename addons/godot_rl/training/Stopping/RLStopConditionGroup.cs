using System.Collections.Generic;
using Godot;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// Stop conditions combined into one: the group's own <see cref="RLStopCondition"/> children (groups included, so
/// groups nest). A child that is not enabled is left out; a group whose children are all off does nothing. Only the
/// group's behaviors count; a child that lists its own is reported and ignored. The group is the one module the Academy
/// sees, so its children are set up and asked through it.
/// </summary>
[GlobalClass]
public abstract partial class RLStopConditionGroup : RLStopCondition
{
    protected override void ConfigureCondition(RunSetup setup)
    {
        if (!HasConditionChildren())
            setup.Diagnostics.Error(StopCodes.EmptyGroup, Name, $"{Name} has no stop condition children; add some, or remove it.");
        var members = Members();
        foreach (var child in GetChildren())
            if (child is RLAcademyModule and not RLStopCondition)
                setup.Diagnostics.Warn(StopCodes.NotACondition, child.Name, $"{child.Name} is not a stop condition, so {Name} ignores it.");
        foreach (var member in members)
        {
            if (member.Behaviors.Count > 0)
                setup.Diagnostics.Warn(StopCodes.MemberBehaviorsIgnored, member.Name,
                    $"{member.Name} lists behaviors, but inside {Name} only {Name}'s behaviors count.");
            member.ConfigureRun(setup);
        }
    }

    protected internal sealed override StopCondition? CreateCondition()
    {
        var members = Members();
        if (members.Count == 0) return null;
        var conditions = new StopCondition[members.Count];
        for (int i = 0; i < conditions.Length; i++)
        {
            if (members[i].CreateCondition() is not { } condition) return null;
            conditions[i] = condition;
        }
        return Combine(conditions);
    }

    /// <summary>Return one condition that combines the children's conditions, given in child order.</summary>
    protected abstract StopCondition Combine(StopCondition[] members);

    /// <summary>The enabled stop condition children, in child order.</summary>
    List<RLStopCondition> Members()
    {
        var members = new List<RLStopCondition>();
        foreach (var child in GetChildren())
            if (child is RLStopCondition { Enabled: true } member) members.Add(member);
        return members;
    }

    bool HasConditionChildren()
    {
        foreach (var child in GetChildren())
            if (child is RLStopCondition) return true;
        return false;
    }
}
