using GodotRL.Diagnostics;

namespace GodotRL.SelfPlay;

/// <summary>The diagnostic codes of the self-play nodes and resources.</summary>
public static class SelfPlayCodes
{
    public static readonly DiagnosticCode BadValue = new("self_play.bad_value", Severity.Error,
        "A self-play setting cannot be used.",
        "Fix the value the message names, in the Inspector.");
    public static readonly DiagnosticCode NoOpponentModel = new("self_play.no_opponent_model", Severity.Error,
        "An RLModelOpponent has no model, or one that is not a file of its own.",
        "Set its Models to .rlmodel files, or remove the opponent.");
    public static readonly DiagnosticCode NoRule = new("self_play.no_rule", Severity.Error,
        "An RLSamplerByRule has no rule, or its rule is not a script that extends RLOpponentRule.",
        "Set its Rule to a resource whose script extends RLOpponentRule.");
}
