using GodotRL.Diagnostics;

namespace GodotRL.Models.Starting;

/// <summary>What starting from a trained model reports.</summary>
public static class StartCodes
{
    public static readonly DiagnosticCode NoMatch = new("start_model.no_match", Severity.Error,
        "The model a run should start from does not fit the behavior: another network, or no observation or action in common.",
        "Use the network (kind, layers and activation) the model was trained with, or pick another model. The message lists what differs.");
    public static readonly DiagnosticCode ScalingDiffers = new("start_model.scaling_differs", Severity.Error,
        "The model a run should start from was trained with other observation scaling than the algorithm uses now.",
        "Set Normalize Observations and Observation Clip on the algorithm to what the message says.");
    public static readonly DiagnosticCode Loaded = new("start_model.loaded", Severity.Info,
        "A run starts from a trained model. The message lists what was carried over and what is new.",
        "Nothing to fix: check that the list is what you expect.");
    public static readonly DiagnosticCode DroppedObservations = new("start_model.dropped_observations", Severity.Warning,
        "The model a run starts from used observations the agent no longer has, so the agent may act differently at first.",
        "Give the agent those observations again under the same names, or let training make up for them.");
    public static readonly DiagnosticCode OtherActionRange = new("start_model.other_action_range", Severity.Warning,
        "A range action of the model a run starts from had other limits, so the same decision now does something else in the game.",
        "Give the action its old range and scale it in your game, or let training adapt.");
    public static readonly DiagnosticCode OtherDecisionPeriod = new("start_model.other_decision_period", Severity.Warning,
        "The model a run starts from was trained deciding at another rate than the agents decide now.",
        "Set the behavior's Decision Mode and Decision Period to those in the message, or let training adapt.");
}
