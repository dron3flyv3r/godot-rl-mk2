using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.Observations;
using GodotRL.Optim;
using GodotRL.Policies;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms.Sac;

/// <summary>
/// Soft actor-critic (Haarnoja et al. 2018, with α tuning): a tanh-squashed Gaussian policy, twin Q critics
/// (<c>Std.Heads.Q</c> and <see cref="Q2"/>, each on its own torso) with Polyak-averaged targets, and a learned
/// temperature, trained off-policy from a <see cref="Replay"/>. Continuous actions only, no memory.
/// <para>Each update runs <c>GradientSteps</c> batches drawn uniformly from the replay (the update stream draws the
/// rows, the algorithm's own stream the actions). Per batch, in this order: one reparameterized sample <c>(ã, log π(ã|s))</c> from the actor; α is pinned; the α step (while tuning); the critic
/// step against <see cref="SoftTdTarget"/>; the actor step with the critics just stepped; the targets follow. Three
/// optimizers (actor, critics, α; each has its own config and gradient-norm metric, the actor's follows <c>Std.Knobs.LearningRate</c>), three loss groups a config
/// <c>LossTerm</c> may join: <c>Policy</c> (<see cref="SacActorLoss"/>), <see cref="Critic"/>
/// (<see cref="SacCriticLoss"/>), <see cref="Alpha"/> (<see cref="SacAlphaLoss"/>). α is the
/// <c>Std.Knobs.EntropyCoef</c> knob: setting it fixes α and stops the tuning.</para>
/// </summary>
public class Sac : Algorithm<SacConfig, Replay>
{
    /// <summary>The second Q critic; the first is <c>Std.Heads.Q</c>.</summary>
    public static readonly Head Q2 = new("q2", 1, branch: BranchGroup.Critic, extraInputs: [ObservationKey.Action]);

    public static readonly LossGroupKey Critic = new("critic");
    public static readonly LossGroupKey Alpha = new("alpha", "temperature");

    public static readonly AlgorithmTraits Traits = new("sac", "SAC", [Std.Heads.Policy, Std.Heads.Q, Q2],
        [LossGroupKey.Policy, Critic, Alpha], ActionKinds.Continuous, HeadCaps.Reparameterized | HeadCaps.Bounded);

    public static readonly Metric ActorLoss = new("train/actor_loss", MetricGroup.Learning);
    public static readonly Metric CriticLoss = new("train/critic_loss", MetricGroup.Learning);
    public static readonly Metric AlphaLoss = new("train/alpha_loss", MetricGroup.Learning);
    public static readonly Metric ActorGradNorm = new("train/actor_grad_norm", MetricGroup.Learning, label: "Actor gradient norm");
    public static readonly Metric CriticGradNorm = new("train/critic_grad_norm", MetricGroup.Learning, label: "Critic gradient norm");
    public static readonly Metric TemperatureGradNorm = new("train/temperature_grad_norm", MetricGroup.Learning, label: "Temperature gradient norm");

    /// <summary>The actor's optimizer; its learning rate is the <c>Std.Knobs.LearningRate</c> knob.</summary>
    public static readonly OptimizerSlot ActorOptimizerSlot = new("actor_optimizer", ActorGradNorm, Std.Knobs.LearningRate);
    public static readonly OptimizerSlot CriticOptimizerSlot = new("critic_optimizer", CriticGradNorm);
    public static readonly OptimizerSlot TemperatureOptimizerSlot = new("temperature_optimizer", TemperatureGradNorm);

    /// <summary>[rows, action values]: the batch's reparameterized action <c>ã ~ π(·|s)</c>, with gradient to the actor.</summary>
    public static readonly LossValue SampledAction = new("sac/sampled_action");
    /// <summary>[rows]: <c>log π(ã|s)</c> of <see cref="SampledAction"/>, with gradient to the actor.</summary>
    public static readonly LossValue SampledLogProb = new("sac/sampled_log_prob");
    /// <summary>[1]: α for this batch, fixed before the batch's α step.</summary>
    public static readonly LossValue CurrentAlpha = new("sac/alpha");
    /// <summary>[rows]: <see cref="SoftTdTarget"/>, without gradient.</summary>
    public static readonly LossValue TdTarget = new("sac/td_target");

    /// <summary>
    /// The most α starts at when the policy comes from a trained model. It is sure of its actions, and the usual first α would
    /// reward it for giving them up.
    /// </summary>
    public const float TrainedAlpha = 0.01f;

    readonly CriticSet _critics;
    readonly SacTemperature _temperature;
    readonly KnobControl<float> _alpha;
    readonly Optimizer _actorOptimizer;
    readonly Optimizer _criticOptimizer;
    readonly Optimizer _alphaOptimizer;
    readonly LossGroup _actorGroup;
    readonly LossGroup _criticGroup;
    readonly LossGroup _alphaGroup;
    readonly UniformSampler _sampler;
    readonly PolicyModel _policy;
    readonly ActionLayout _layout;
    readonly Rng _rng;
    ActionDistribution? _nextDistribution;
    Tensor? _sampledLogProb;

    public Sac(SacConfig config, AlgorithmSetup setup) : base(config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(setup);
        _policy = setup.Policy;
        _layout = setup.Actions;
        _rng = setup.Rng;
        setup.Steps.Add(Std.Columns.NextObservation, _policy.Observations.TotalSize);
        _critics = new CriticSet(setup, "critics", [Std.Heads.Q, Q2], new TargetUpdate.Polyak(config.Tau));
        _temperature = setup.State.Add("temperature", new SacTemperature(setup.StartsTrained ? MathF.Min(config.InitialAlpha, TrainedAlpha) : config.InitialAlpha, config.TargetEntropy ?? -_layout.ValueSize));
        setup.HoldWithPolicy(_temperature.Parameters());
        _alpha = setup.Knob(Std.Knobs.EntropyCoef, _ => _temperature.Value);
        _actorOptimizer = setup.Optimizer(ActorOptimizerSlot, config.ActorOptimizer, ActorParameters(_policy, _critics));
        _criticOptimizer = setup.Optimizer(CriticOptimizerSlot, config.CriticOptimizer, _critics.Parameters);
        _alphaOptimizer = setup.Optimizer(TemperatureOptimizerSlot, config.TemperatureOptimizer, _temperature.Parameters());
        setup.Provide(SampledAction, Sample);
        setup.Provide(SampledLogProb, b =>
        {
            b.Get(SampledAction);
            return _sampledLogProb!;
        });
        setup.Provide(CurrentAlpha, _ => Tuning ? _temperature.Alpha() : FixedAlpha());
        setup.Provide(TdTarget, SoftTdTarget);
        _alphaGroup = setup.LossGroup(Alpha, new SacAlphaLoss(_temperature));
        _criticGroup = setup.LossGroup(Critic, new SacCriticLoss(_critics));
        _actorGroup = setup.LossGroup(LossGroupKey.Policy, new SacActorLoss(_critics));
        _sampler = new UniformSampler(config.BatchSize, config.GradientSteps);
    }

    /// <summary>The Q critics and their targets.</summary>
    public CriticSet Critics => _critics;
    public SacTemperature Temperature => _temperature;
    /// <summary>The algorithm's own stream (<c>rng/algorithm</c>): the reparameterized samples are drawn from it.</summary>
    internal Rng Rng => _rng;
    /// <summary>α is learned unless the <c>Std.Knobs.EntropyCoef</c> knob is set.</summary>
    public bool Tuning => !_alpha.Overridden;

    protected override Replay CreateStore(StoreSpec spec) => new(spec, new ReplayOptions
    {
        Capacity = Config.Capacity,
        StepsPerUpdate = Config.StepsPerUpdate,
        WarmupSteps = Config.WarmupSteps,
        MinimumRows = Math.Min(Config.BatchSize, Config.Capacity),
        SaveContents = Config.SaveReplay,
    });

    protected override void Update(Replay data, UpdateContext ctx)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(ctx);
        foreach (var batch in ctx.Batches(data, _sampler))
        {
            var logProb = batch.Get(SampledLogProb);
            batch.Pin(CurrentAlpha);
            if (Tuning) ctx.Step(_alphaGroup.Sum(batch, ctx), _alphaOptimizer);
            ctx.Step(_criticGroup.Sum(batch, ctx), _criticOptimizer);
            ctx.Step(_actorGroup.Sum(batch, ctx), _actorOptimizer);
            _critics.UpdateTargets();
            ctx.Record(Std.Metrics.Entropy, -logProb.Detach().Mean().Item());
        }
    }

    /// <summary>
    /// <c>y = r + γ · (1 − terminated) · (min_i Q̄_i(s′, a′) − α · log π(a′|s′))</c>, <c>a′ ~ π(·|s′)</c> from the actor now,
    /// <c>Q̄</c> the target critics; without gradient. A truncated step bootstraps from its final observation.
    /// </summary>
    protected virtual Tensor SoftTdTarget(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        using var _ = Autograd.NoGrad();
        var next = b.Get(Std.Columns.NextObservation).Reshape(b.Rows, _policy.Observations.TotalSize);
        var parameters = _policy.Forward(new PolicyInput(next), ForwardContext.Updating())[Std.Heads.Policy];
        var inputs = new HeadInputs(null, b.Get(Std.Settings.Temperature.Column));
        if (_nextDistribution is null) _nextDistribution = new ActionDistribution(_layout, parameters, inputs);
        else _nextDistribution.Reset(parameters, inputs);
        var (nextActions, nextLogProb) = _nextDistribution.RSample(_rng);
        var nextQ = _critics.Target.Min(next, nextActions) - nextLogProb * b.Get(CurrentAlpha);
        return (b.Get(Std.Columns.Reward) + b.Get(LossValues.Continues) * nextQ * Config.Gamma).Detach();
    }

    /// <summary>
    /// The batch's one reparameterized sample (the batch keeps <see cref="SampledAction"/>, so it is drawn once), its
    /// log-probability kept for <see cref="SampledLogProb"/>: the α and actor losses share it.
    /// </summary>
    Tensor Sample(LossBatch b)
    {
        var (value, logProb) = b.Distribution.RSample(_rng);
        _sampledLogProb = logProb;
        return value;
    }

    Tensor FixedAlpha()
    {
        var alpha = Tensor.Zeros(1);
        using var write = alpha.OpenWrite();
        write.Values[0] = _alpha.Value;
        return alpha;
    }

    /// <summary>Everything the critics do not own: the actor's branch and any shared torso.</summary>
    static Tensor[] ActorParameters(PolicyModel policy, CriticSet critics)
    {
        var critic = new HashSet<Tensor>(critics.Parameters, ReferenceEqualityComparer.Instance);
        var actor = new List<Tensor>();
        foreach (var parameter in policy.Parameters())
            if (!critic.Contains(parameter)) actor.Add(parameter);
        return actor.ToArray();
    }
}
