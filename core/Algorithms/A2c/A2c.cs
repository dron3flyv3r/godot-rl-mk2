using System;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Optim;

namespace GodotRL.Algorithms.A2c;

/// <summary>
/// Advantage actor-critic (synchronous): PPO without the ratio. Each update is one gradient step on the whole
/// rollout, with GAE advantages (λ = 1 by default: n-step returns). The constructor offers
/// <c>Std.Knobs.EntropyCoef</c> over <c>EntropyCoef</c> and <c>Std.Knobs.LearningRate</c> (through its optimizer).
/// Its store is <c>new Rollout(spec, config.StepsPerUpdate)</c>. Two loss groups, one step: <c>Policy</c>
/// (<see cref="A2cPolicyLoss"/>, <see cref="EntropyBonus"/>) and <c>Value</c> (<see cref="ValueLoss"/>). A policy with
/// memory trains on every sequence of the rollout in one batch.
/// </summary>
public sealed class A2c : Algorithm<A2cConfig, Rollout>
{
    public static readonly AlgorithmTraits Traits = new("a2c", "A2C",
        [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);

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
        _optimizer = setup.Optimizer(config.Optimizer, setup.Policy.Parameters());
        _policyLoss = setup.LossGroup(LossGroupKey.Policy, new A2cPolicyLoss(config.NormalizeAdvantages), new EntropyBonus());
        _valueLoss = setup.LossGroup(LossGroupKey.Value, new ValueLoss(config.ValueCoef));
        _wholeRollout = setup.Policy.State.HasMemory
            ? new SequenceSampler(config.SequenceLength, int.MaxValue)
            : new ShuffleSampler(int.MaxValue, shuffle: false);
    }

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
