using System;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Optim;

namespace GodotRL.Algorithms.A2c;

/// <summary>
/// Advantage actor-critic (synchronous): PPO without the ratio. Each update is one gradient step on the whole
/// rollout, with GAE advantages (λ = 1 by default: n-step returns). The constructor offers
/// <c>Std.Knobs.EntropyCoef</c> over <c>EntropyCoef</c> and <c>Std.Knobs.LearningRate</c> (through its optimizer).
/// Its store is <c>new Rollout(spec, config.StepsPerUpdate)</c>; its step floor (<see cref="IStepFloor"/>) is a short
/// n-step piece, <see cref="StepsPerAgent"/>: A2C learns from short pieces by design (with λ = 1 the GAE look-ahead
/// would ask for the most). Two loss groups, one step: <c>Policy</c>
/// (<see cref="A2cPolicyLoss"/>, <see cref="EntropyBonus"/>) and <c>Value</c> (<see cref="ValueLoss"/>). A policy with
/// memory trains on every sequence of the rollout in one batch.
/// </summary>
public sealed class A2c : Algorithm<A2cConfig, Rollout>, IStepFloor
{
    public static readonly AlgorithmTraits Traits = new("a2c", "A2C",
        [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true)
    {
        WarmUpUpdates = 300, // one gradient step each
    };

    /// <summary>The classic n-step piece each agent gives an update.</summary>
    public const int StepsPerAgent = 5;

    readonly GaeAdvantages _gae;
    readonly Optimizer _optimizer;
    readonly LossGroup _policyLoss;
    readonly LossGroup _valueLoss;
    readonly ISampler<ExperienceStore> _wholeRollout;

    public A2c(A2cConfig config, AlgorithmSetup setup) : base(config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(setup);
        _gae = new GaeAdvantages(setup, config.Gamma, config.Lambda);
        setup.Knob(Std.Knobs.EntropyCoef, config.EntropyCoef);
        _optimizer = setup.Optimizer(OptimizerSlot.Main, config.Optimizer, setup.Policy.Parameters());
        _policyLoss = setup.LossGroup(LossGroupKey.Policy, new A2cPolicyLoss(config.NormalizeAdvantages), new EntropyBonus());
        _valueLoss = setup.LossGroup(LossGroupKey.Value, new ValueLoss(config.ValueCoef));
        _wholeRollout = setup.Policy.State.HasMemory
            ? new SequenceSampler(config.SequenceLength, int.MaxValue)
            : ShuffleSampler.Whole();
    }

    public int MinStepsPerAgent => StepsPerAgent;

    protected override Rollout CreateStore(StoreSpec spec) => new(spec, Config.StepsPerUpdate);
    protected override void OnTruncated(in TruncatedSteps steps) => _gae.OnTruncated(steps);
    protected override void Prepare(StepLog log) => _gae.Prepare(log);

    protected override void Update(Rollout data, UpdateContext ctx)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(ctx);
        foreach (var batch in ctx.Batches(data, _wholeRollout))
            ctx.Step(_policyLoss.Sum(batch, ctx) + _valueLoss.Sum(batch, ctx), _optimizer);
        ctx.Record(Std.Metrics.ExplainedVariance, _gae.ExplainedVariance(data.Steps));
    }
}
