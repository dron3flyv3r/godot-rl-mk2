using System;
using GodotRL.Actions;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Observations;
using GodotRL.Policies;

namespace GodotRL.Algorithms;

/// <summary>
/// The policy an algorithm's trainer builds for a behavior, before it is built: the policy context (observations, the
/// action layout with the heads the algorithm needs, its settings) and the source in force (the config's code
/// <see cref="AlgorithmConfig.Policy"/>, else the behavior's network, else the algorithm's default network). The trainer
/// and the editor's network preview use the same plan, so the editor shows the network a run trains. <see cref="Actions"/>
/// are the actions with the heads the policy gives them.
/// </summary>
public sealed record PolicyPlan(PolicyContext Context, PolicySource Source, ActionSpec Actions)
{
    /// <summary>The plan, or null with the reasons in <paramref name="diagnostics"/> (actions the algorithm cannot take).</summary>
    public static PolicyPlan? For(AlgorithmConfig config, ObservationSpec observations, ActionSpec actions, PolicySource? network,
                                  DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(config);
        return For(config, AlgorithmKind.For(config).Traits, observations, actions, network, diagnostics);
    }

    internal static PolicyPlan? For(AlgorithmConfig config, AlgorithmTraits traits, ObservationSpec observations, ActionSpec actions,
                                    PolicySource? network, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(traits);
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var problems = new DiagnosticList();
        traits.CheckActions(actions, problems);
        var resolved = problems.HasErrors ? null : actions.ResolveHeads(traits.RequiredCaps, problems);
        diagnostics.AddRange(problems);
        if (resolved is null || problems.HasErrors) return null;
        var context = new PolicyContext(observations, resolved.Layout, traits.Heads, AlgorithmTrainer.PolicySettings, diagnostics);
        return new PolicyPlan(context, config.Policy ?? network ?? config.DefaultNetwork, resolved);
    }
}
