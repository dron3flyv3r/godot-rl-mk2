using System;
using GodotRL.Algorithms.Teams;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Algorithms.Poca;

/// <summary>MA-POCA settings. The generated Inspector resource is <c>RLPocaConfig</c>.</summary>
public sealed record PocaConfig : TeamAlgorithmConfig
{
    [Hyper(Group = "Team critic", Min = 1, SoftMax = 16, Help = "How many ways the team critic compares the members. Critic Units must be a multiple of it.")]
    public int AttentionHeads { get; init; } = 4;

    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);

    protected override void CheckRules(DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (AttentionHeads > 0 && CriticUnits % AttentionHeads != 0)
            diagnostics.Error(ConfigCodes.CrossField, nameof(AttentionHeads), $"{CriticUnits} critic units cannot be shared by {AttentionHeads} attention heads.");
    }
}

/// <summary>
/// MA-POCA (Cohen et al. 2021): PPO with a critic that sees the whole team, however many play, and a baseline that knows what
/// the others did but not what this member did, so each member learns from its own part in the result.
/// </summary>
public sealed class Poca : Algorithm<PocaConfig, Rollout>, IStepFloor
{
    public static readonly AlgorithmTraits Traits = new("poca", "MA-POCA",
        [Std.Heads.Policy], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both);

    readonly TeamPolicyUpdate _update;

    public Poca(PocaConfig config, AlgorithmSetup setup) : base(config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _update = new TeamPolicyUpdate(config, setup, team => new MemberCritic(team, config.CriticUnits, config.AttentionHeads));
    }

    /// <summary>What judges the team; trained beside the policy and never exported.</summary>
    public TeamCritic Critic => _update.Critic;

    public int MinStepsPerAgent => AdvantageHorizon.Floor(Config.Gamma, Config.Lambda);

    protected override Rollout CreateStore(StoreSpec spec) => new(spec, Config.StepsPerUpdate);
    protected override void Update(Rollout data, UpdateContext ctx) => _update.Run(data, ctx);
}
