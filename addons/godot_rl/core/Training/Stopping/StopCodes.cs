using GodotRL.Diagnostics;

namespace GodotRL.Training.Stopping;

/// <summary>The diagnostic codes of the stop-condition nodes (<c>RLStopCondition</c> and the nodes that extend it).</summary>
public static class StopCodes
{
    /// <summary>A stop condition's value cannot be used (a reward that is not a number, minutes not above 0).</summary>
    public static readonly DiagnosticCode BadValue = new("stop.bad_value", Severity.Error,
        "A stop condition's value cannot be used: its reward is not a number, or its minutes are not above 0.",
        "Fix the value on the stop condition node in the Inspector.");
    /// <summary>An RLStopWhenAll or RLStopWhenAny has no stop condition children.</summary>
    public static readonly DiagnosticCode EmptyGroup = new("stop.empty_group", Severity.Error,
        "A group of stop conditions (RLStopWhenAll or RLStopWhenAny) has no stop condition nodes as children.",
        "Add stop condition nodes (RLStopAtReward, RLStopAfterTime…) as children of the group, or remove the group.");
    /// <summary>A child of a group is an Academy module but not a stop condition: the group ignores it.</summary>
    public static readonly DiagnosticCode NotACondition = new("stop.not_a_condition", Severity.Warning,
        "A group of stop conditions has a child that is not a stop condition; the group ignores it, and it does nothing there.",
        "Move the node to be a child of the Academy, or remove it.");
    /// <summary>A condition inside a group lists behaviors: only the group's own list counts.</summary>
    public static readonly DiagnosticCode MemberBehaviorsIgnored = new("stop.member_behaviors_ignored", Severity.Warning,
        "A stop condition inside a group lists behaviors, but only the group's own behaviors count.",
        "Clear the behaviors of the condition inside the group, and set them on the group instead.");
    /// <summary>An RLStopByRule has no rule, or its rule is not an RLStopRule.</summary>
    public static readonly DiagnosticCode NoRule = new("stop.no_rule", Severity.Error,
        "An RLStopByRule node has no rule, or its rule is not a script that extends RLStopRule.",
        "Set the node's Rule to a resource whose script extends RLStopRule.");
    /// <summary>An RLStopAtRating watches a behavior that has no rating.</summary>
    public static readonly DiagnosticCode NotRated = new("stop.not_rated", Severity.Warning,
        "A stop condition waits for a rating, but the behavior does not play against itself, so it has none.",
        "Add an RLSelfPlay node to the Academy, or use RLStopAtReward.");
}
