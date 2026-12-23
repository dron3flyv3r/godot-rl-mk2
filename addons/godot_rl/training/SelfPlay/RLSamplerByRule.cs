using System;
using Godot;
using GodotRL.SelfPlay;

namespace GodotRL;

/// <summary>Chooses opponents by a GDScript rule: a resource whose script extends <c>RLOpponentRule</c>.</summary>
[GlobalClass]
public partial class RLSamplerByRule : RLOpponentSampler
{
    internal const string RuleScript = "res://addons/godot_rl/training/SelfPlay/rl_opponent_rule.gd";
    internal static readonly StringName Weight = "_weight";

    /// <summary>Your rule: a resource whose script extends <c>RLOpponentRule</c>.</summary>
    [Export(PropertyHint.ResourceType, "RLOpponentRule")] public Resource? Rule { get; set; }

    protected internal override OpponentSampler? Create(RunSetup setup)
    {
        if (RuleScripts.Extends(Rule, RuleScript)) return new RuleSampler(Rule!.Duplicate());
        setup.Diagnostics.Error(SelfPlayCodes.NoRule, nameof(RLSamplerByRule),
            Rule is null ? "The sampler has no rule; set its Rule." : "The sampler's rule does not extend RLOpponentRule; set a rule that does.");
        return null;
    }

    sealed class RuleSampler(Resource rule) : OpponentSampler
    {
        public override void Weights(ReadOnlySpan<PoolEntry> pool, float learnerRating, Span<float> weights)
        {
            for (int i = 0; i < pool.Length; i++) weights[i] = rule.Call(Weight, pool[i].Rating, pool.Length - 1 - i, learnerRating).AsSingle();
        }
    }
}
