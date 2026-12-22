using Godot;
using GodotRL.Stopping;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// Ends training when a GDScript rule says so.
/// <para><see cref="Rule"/> is a resource whose script extends <c>RLStopRule</c>, asked through its
/// <c>_stop_reason</c>. Every session works on its own copy of the rule.</para>
/// </summary>
[GlobalClass]
public partial class RLStopByRule : RLStopCondition
{
    /// <summary>Your rule: a resource whose script extends <c>RLStopRule</c>.</summary>
    [Export(PropertyHint.ResourceType, "RLStopRule")]
    public Resource? Rule { get; set; }

    protected override void ConfigureCondition(RunSetup setup)
    {
        if (!RuleCondition.IsRule(Rule))
            setup.Diagnostics.Error(StopCodes.NoRule, Name,
                Rule is null ? $"{Name} has no rule; set its Rule." : $"{Name}'s rule does not extend RLStopRule; set a rule that does.");
    }

    protected internal override StopCondition? CreateCondition() =>
        RuleCondition.IsRule(Rule) ? new RuleCondition(Rule!.Duplicate()) : null;
}
