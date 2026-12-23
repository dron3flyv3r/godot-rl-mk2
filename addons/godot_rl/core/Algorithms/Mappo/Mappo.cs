using System;
using GodotRL.Algorithms.Teams;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Algorithms.Mappo;

/// <summary>MAPPO settings. The generated Inspector resource is <c>RLMappoConfig</c>.</summary>
public sealed record MappoConfig : TeamAlgorithmConfig
{
    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);
}

/// <summary>
/// PPO whose critic sees the whole team (Yu et al. 2021): each agent acts on what it sees itself, and learns from an
/// estimate that knew what every teammate saw.
/// </summary>
public sealed class Mappo : Algorithm<MappoConfig, Rollout>, IStepFloor
{
    public static readonly AlgorithmTraits Traits = new("mappo", "MAPPO",
        [Std.Heads.Policy], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both);

    readonly TeamPolicyUpdate _update;

    public Mappo(MappoConfig config, AlgorithmSetup setup) : base(config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _update = new TeamPolicyUpdate(config, setup, team => new SlotCritic(team, config.CriticUnits));
    }

    /// <summary>What judges the team; trained beside the policy and never exported.</summary>
    public TeamCritic Critic => _update.Critic;

    public int MinStepsPerAgent => AdvantageHorizon.Floor(Config.Gamma, Config.Lambda);

    protected override Rollout CreateStore(StoreSpec spec) => new(spec, Config.StepsPerUpdate);
    protected override void Update(Rollout data, UpdateContext ctx) => _update.Run(data, ctx);
}
