using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.Seeding;
using GodotRL.Training;

namespace GodotRL.SelfPlay;

/// <summary>
/// The models that play a side which does not train: one per behavior. They choose as in training (drawn from their odds,
/// not always the best action), so an old version is met as it was. A behavior is loaded when it first plays.
/// </summary>
public sealed class SidePlayers(IReadOnlyDictionary<string, ModelFile> models, SeedSequence seeds)
{
    readonly Dictionary<string, PolicyDecider> _deciders = new(StringComparer.Ordinal);

    /// <summary>Null for a behavior this side has no model of; it plays the newest policy.</summary>
    public PolicyDecider? Of(string behavior)
    {
        if (_deciders.TryGetValue(behavior, out var decider)) return decider;
        if (!models.TryGetValue(behavior, out var model)) return null;
        var diagnostics = new DiagnosticList();
        var policy = Inference.Policy.From(model, diagnostics);
        diagnostics.ThrowIfErrors();
        return _deciders[behavior] = new PolicyDecider(policy, ActMode.Sample(), seeds.Spawn(behavior));
    }

    public static SidePlayers Of(SavedLineUp saved, SeedSequence seeds)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var models = new Dictionary<string, ModelFile>(StringComparer.Ordinal);
        for (int i = 0; i < saved.Models.Count; i++) models[saved.LineUp.Behaviors[i]] = saved.Models[i];
        return new SidePlayers(models, seeds);
    }
}
