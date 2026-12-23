using System;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Algorithms.Ppo;

/// <summary>PPO settings: the shared ones of a clipped policy update, then its own. The generated Inspector resource is <c>RLPpoConfig</c>.</summary>
public sealed record PpoConfig : ClippedPolicyConfig
{
    [Hyper(Group = "Loss", Min = 0, Help = "Value loss weight.")] public float ValueCoef { get; init; } = 0.5f;
    [Hyper(Min = 1, SoftMax = 256, Group = "Memory", Help = "Networks with memory train on chunks of this many consecutive steps of one agent.")] public int SequenceLength { get; init; } = 16;

    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);
}

/// <summary>
/// PPO-clip: GAE and a <see cref="ClippedPolicyUpdate"/> whose minibatches step the policy and the value head together:
/// the groups <c>Policy</c> and <c>Value</c> (<see cref="ValueLoss"/>) are summed into one loss for one optimizer, so a
/// config <c>LossTerm</c> may join either. Its store is <c>new Rollout(spec, config.StepsPerUpdate)</c>; its step floor
/// (<see cref="IStepFloor"/>) is <see cref="AdvantageHorizon.Floor"/> of its Gamma and Lambda. A policy with memory trains
/// unchanged.
/// </summary>
public sealed class Ppo : Algorithm<PpoConfig, Rollout>, IStepFloor
{
    public static readonly AlgorithmTraits Traits = new("ppo", "PPO",
        [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);

    readonly GaeAdvantages _gae;
    readonly LossGroup _valueLoss;
    readonly Action<LossBatch, UpdateContext> _step;

    public Ppo(PpoConfig config, AlgorithmSetup setup) : base(config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(setup);
        _gae = new GaeAdvantages(setup, config.Gamma, config.Lambda);
        Policy = new ClippedPolicyUpdate(config, setup, config.SequenceLength);
        _valueLoss = setup.LossGroup(LossGroupKey.Value, new ValueLoss(config.ValueCoef));
        _step = Step;
    }

    /// <summary>How the policy trains: its loss, optimizer and minibatches.</summary>
    public ClippedPolicyUpdate Policy { get; }

    /// <summary>About three advantage look-aheads per agent (<see cref="AdvantageHorizon.Floor"/>): 51 at γ 0.99, λ 0.95.</summary>
    public int MinStepsPerAgent => AdvantageHorizon.Floor(Config.Gamma, Config.Lambda);

    protected override Rollout CreateStore(StoreSpec spec) => new(spec, Config.StepsPerUpdate);
    protected override void OnTruncated(in TruncatedSteps steps) => _gae.OnTruncated(steps);
    protected override void Prepare(StepLog log) => _gae.Prepare(log);

    protected override void Update(Rollout data, UpdateContext ctx)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(ctx);
        Policy.Run(data, ctx, _step);
        ctx.Record(Std.Metrics.ExplainedVariance, _gae.ExplainedVariance(data.Steps));
    }

    void Step(LossBatch batch, UpdateContext ctx) =>
        ctx.Step(Policy.Loss.Sum(batch, ctx) + _valueLoss.Sum(batch, ctx), Policy.Optimizer);
}
