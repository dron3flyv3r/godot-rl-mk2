using System;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.Optim;
using GodotRL.Teams;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// One update of a team algorithm, whatever its critic: advantages from the critic, then a <see cref="ClippedPolicyUpdate"/>
/// whose minibatches step the policy and, with an optimizer of its own, the critic. The critic's scaling and weights are
/// saved with the run; they stay where the updates happen, so no worker is ever sent them.
/// </summary>
public sealed class TeamPolicyUpdate
{
    public static readonly Metric CriticGradNorm = new("train/team_critic_grad_norm", MetricGroup.Learning, label: "Team critic gradient norm");
    public static readonly OptimizerSlot CriticOptimizerSlot = new("critic_optimizer", CriticGradNorm);

    readonly TeamRecord _team;
    readonly TeamReader _reader;
    readonly TeamAdvantages _advantages;
    readonly ClippedPolicyUpdate _policy;
    readonly LossGroup _criticLoss;
    readonly Optimizer _criticOptimizer;
    readonly Action<LossBatch, UpdateContext> _step;

    /// <param name="critic">Builds the critic for the teams the behavior plays in.</param>
    public TeamPolicyUpdate(TeamAlgorithmConfig config, AlgorithmSetup setup, Func<TeamSpec, TeamCritic> critic)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(critic);
        _team = setup.Team();
        _reader = setup.State.Add("team_scaling", new TeamReader(_team.Spec, config.NormalizeObservations));
        Critic = setup.State.Add("critic", critic(_team.Spec));
        Critic.Initialize(InitScheme.Orthogonal(1f), setup.Rng);
        _advantages = new TeamAdvantages(setup, _team, _reader, Critic, config.Gamma, config.Lambda);
        _policy = new ClippedPolicyUpdate(config, setup);
        _criticOptimizer = setup.Optimizer(CriticOptimizerSlot, config.CriticOptimizer, Critic.Parameters());
        _criticLoss = setup.LossGroup(LossGroupKey.Value, new TeamValueLoss(_team, _reader, Critic, _advantages));
        _step = Step;
    }

    public TeamCritic Critic { get; }

    public void Run(Rollout data, UpdateContext ctx)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(ctx);
        _reader.Observe(_team.Frames);
        _advantages.Compute(data.Steps);
        ctx.Record(Std.Metrics.ExplainedVariance, ExplainedVariance.Of(_advantages.Values, data.Steps.Column(Std.Columns.Return)));
        _policy.Run(data, ctx, _step);
    }

    void Step(LossBatch batch, UpdateContext ctx)
    {
        ctx.Step(_policy.Loss.Sum(batch, ctx), _policy.Optimizer);
        ctx.Step(_criticLoss.Sum(batch, ctx), _criticOptimizer);
    }
}
