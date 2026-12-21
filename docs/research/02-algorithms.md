# 2. Writing an algorithm

In this chapter you write a new training algorithm as new files only, and train with it from code, from GDScript and
from the editor. You start with the least you can write (one extra loss term on a built-in algorithm) and end with a
whole algorithm that appears in the Inspector next to PPO.

The
[game-dev guide](../gamedev/01-getting-started.md) uses the built-in algorithms through their Inspector resources. This
chapter shows the C# underneath those resources and how the two levels work together.

## What you'll build

**PPO with a KL penalty** (`PenaltyPpo`): PPO is the default algorithm, and it keeps each update small by clipping a
ratio. Your version keeps the update small with a penalty instead. The ratio is the new policy's chance of an action
divided by the old policy's chance of the same action. The KL divergence measures how far the new policy moved from the
old one, and the penalty grows with it. This is a real, small variant, and it uses every seam an algorithm has.

To add an algorithm, add these files. Nothing else changes: no list, no registry.

| File | What it is | Reference |
|---|---|---|
| `PenaltyPpoConfig.cs` | The settings: a record with `[Hyper]` properties. | `PpoConfig`, `A2cConfig` |
| `PenaltyPpo.cs` | The algorithm: its constructor, its store and its `Update`. | `A2c` (the simplest), `Ppo`, `Sac` |
| `PenaltySurrogate.cs`, `KlPenalty.cs` | The loss terms it sums. | `A2cPolicyLoss`, `PpoPolicyLoss` |
| `RLPenaltyPpoConfig.cs` | The Inspector resource. A tool generates it. | `RLPpoConfig` |

The code is in `tests/godot/guide/research/algorithms/` in the GodotRL repository, with a test that runs it.

## Before you start

- Read [Getting started](../gamedev/01-getting-started.md). It trains the coin chase with the default algorithm.
- Your project builds the C# core as a library of its own (the `.csproj` lines of that chapter). The catalog finds an
  algorithm in your game assembly the same way it finds the built-in ones.
- Give every id you add an owner: a dotted name such as `guide.penalty_ppo`. The built-in ids (`ppo`, `a2c`, `sac`) have
  none. The catalog refuses an outside algorithm id without a dot, and a knob or metric key without an owner reports
  `key.missing_owner`.

## Steps

### 1. Read the built-in algorithms

The catalog lists every algorithm it finds, with no registration. Its built-in ones:

<!-- snippet: research_algorithms.catalog -->
```csharp
var ids = Catalog<AlgorithmKind>.All.Where(kind => kind.IsBuiltin).Select(kind => kind.Id);
```
<!-- /snippet -->

Each algorithm declares its static facts in a `Traits` record. The catalog reads them without building the algorithm:

<!-- snippet: research_algorithms.traits -->
```csharp
var ppo = Catalog<AlgorithmKind>.Get("ppo").Traits;
var sac = Catalog<AlgorithmKind>.Get("sac").Traits;
```
<!-- /snippet -->

| Id | Label | Actions | Memory | Heads it needs | Loss groups | Store |
|---|---|---|---|---|---|---|
| `ppo` | PPO | discrete and continuous | yes | policy, value | policy, value | `Rollout` |
| `a2c` | A2C | discrete and continuous | yes | policy, value | policy, value | `Rollout` |
| `sac` | SAC | continuous only | no | policy, q, q2 | policy, critic, alpha | `Replay` |

A head is one output of the network. A loss group is a set of loss terms summed into one number that one optimizer step
reduces. A store keeps the experience until an update uses it: `Rollout` holds the steps of the last collection and then
empties, `Replay` keeps old steps and samples from them.

Read the algorithms in this order:

1. **A2C** (`A2c/A2c.cs`): one gradient step on the whole rollout. It has every part of an algorithm and is the shortest.
2. **PPO** (`Ppo/Ppo.cs`): A2C plus a clipped ratio, several epochs and minibatches. Your algorithm starts here.
3. **SAC** (`Sac/Sac.cs`): learns from a replay buffer, trains twin critics (two value networks, to avoid over-estimating
   rewards) and tunes its own entropy temperature. Read it to see three optimizers, a target network and a knob whose
   value the algorithm learns.

A config finds its algorithm through the algorithm's base class, so the pair needs no list:

<!-- snippet: research_algorithms.kind_for -->
```csharp
var kind = AlgorithmKind.For(new A2cConfig());
```
<!-- /snippet -->

### 2. Add a loss term to a built-in algorithm

The smallest extension changes what an update optimizes and nothing else. A `LossTerm` is one term of a loss. Every
`AlgorithmConfig` has a code-only `LossTerms` list. The algorithm adds each term to the loss group the term names, after
its own terms.

<!-- snippet: research_algorithms.loss_term -->
```csharp
public sealed class RatioSpread : LossTerm
{
    public static readonly Metric Spread = new("guide.ratio_spread", MetricGroup.Learning, label: "Ratio spread");

    public override Metric Metric => Spread;
    public override float Coefficient(LossBatch b) => 0.5f;

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        return (b.Get(LossValues.Ratio) - 1f).Square().Mean();
    }
}
```
<!-- /snippet -->

`Metric` is where the unweighted value is recorded, `Coefficient` weights it, and `Compute` returns one tensor. A
`LossBatch` gives the term the numbers of the minibatch: `LossValues.Ratio`, `LossValues.LogRatio`,
`LossValues.StandardizedAdvantage`, `LossValues.LogProb`, any step column or any head. A term states what it needs
(`Reads` for columns, `Requires` for heads), and the group refuses a term whose needs the algorithm does not meet.

<!-- snippet: research_algorithms.extra_term -->
```csharp
var config = new PpoConfig
{
    StepsPerUpdate = 256,
    BatchSize = 64,
    Epochs = 4,
    LossTerms = [new RatioSpread()],
};
var result = TrainingLoop.Run(new LitArmEnv(count: 8), config, totalSteps: 8_192, seed: 3);
```
<!-- /snippet -->

The run reports the term's metric next to the built-in ones. `RLPpoConfig` has no field for a code-only list: to use the
term from the editor, subclass the resource (step 7).

### 3. Write the config

A config is a record. Each `[Hyper]` property is a setting: it shows in the Inspector, is saved in `run.json`, and is
checked before training.

<!-- snippet: research_algorithms.config -->
```csharp
public sealed record PenaltyPpoConfig : AlgorithmConfig
{
    [Hyper(Group = "Rollout", Min = 1, SoftMax = 65536, Summary = true, Help = "Environment steps collected per update (all agents).")]
    public int StepsPerUpdate { get; init; } = 2048;

    [Hyper(Group = "Rollout", Min = 1, SoftMax = 8192, Help = "Rows per minibatch.")]
    public int BatchSize { get; init; } = 64;

    [Hyper(Group = "Rollout", Min = 1, SoftMax = 50, Summary = true, Help = "Passes over the rollout per update.")]
    public int Epochs { get; init; } = 10;

    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "Discount.")]
    public float Gamma { get; init; } = 0.99f;

    [Hyper(Group = "Loss", Min = 0, Max = 1, Help = "GAE lambda.")]
    public float Lambda { get; init; } = 0.95f;

    [Hyper(Group = "Loss", Min = 0, SoftMax = 10, Summary = true, Help = "How hard the update is pulled back toward the policy that collected the data.")]
    public Schedule PenaltyCoef { get; init; } = 1.0;

    [Hyper(Group = "Loss", Min = 0, Help = "Value loss weight.")]
    public float ValueCoef { get; init; } = 0.5f;

    [Hyper(Group = "Loss", Min = 0, Help = "Entropy bonus.")]
    public Schedule EntropyCoef { get; init; } = 0.0;

    [Hyper(Min = 1, SoftMax = 256, Group = "Memory", Help = "Networks with memory train on chunks of this many consecutive steps of one agent.")]
    public int SequenceLength { get; init; } = 16;

    [Hyper(Group = "Optimizer", Summary = true, Help = "How the network is trained: the kind of optimizer, its learning rate and gradient clipping.")]
    public OptimizerConfig Optimizer { get; init; } = new AdamConfig { LearningRate = 3e-4, Epsilon = 1e-5f };

    public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);

    protected override void CheckRules(DiagnosticList diagnostics)
    {
        if (BatchSize > StepsPerUpdate)
            diagnostics.Error(ConfigCodes.CrossField, nameof(BatchSize),
                $"A minibatch of {BatchSize} rows is larger than the {StepsPerUpdate} rows one update collects.");
    }
}
```
<!-- /snippet -->

What the attribute says:

- `Min` and `Max` are hard limits. `SoftMax` is the end of the slider; a bigger value is allowed.
- `Group` becomes an Inspector group and `Help` the tooltip.
- `Summary = true` puts the setting in the run's summary: mark the few settings that tell runs apart.
- A `Schedule` property is a number that changes over the run. `Schedule.Constant(1.0)` and `Schedule.Linear(1.0, 0.1)`
  are the two built in; a plain number converts to a constant. The run's length reaches the schedule through a
  `TrainingClock`, so it is not a config value.
- An `OptimizerConfig` property is a slot: it holds one of the optimizer kinds (`AdamConfig`) and shows a picker.
- A property marked `[CodeOnly]`, such as `Policy`, `Transforms` and `LossTerms` on the base record, has no Inspector field.

A hyperparameter that only the pair of two fields can judge goes into `CheckRules`. The declared limits run first, then
your rules, and a mistake is a diagnostic that names its property. It never throws:

<!-- snippet: research_algorithms.check -->
```csharp
var diagnostics = new DiagnosticList();
new PenaltyPpoConfig { StepsPerUpdate = 128, BatchSize = 256, Epochs = 0 }.Check(diagnostics);
```
<!-- /snippet -->

The result lists `config.cross_field BatchSize` (your rule) and `config.out_of_range Epochs` (the limit of `[Hyper]`).
Every reader of the settings uses the same `ConfigSchema`, built once from the attributes:

<!-- snippet: research_algorithms.schema -->
```csharp
var schema = ConfigSchema.Of<PpoConfig>();
var batchSize = schema.Find(nameof(PpoConfig.BatchSize))!;
```
<!-- /snippet -->

### 4. Write the loss terms

The new surrogate is the policy-gradient loss without the clip:

<!-- snippet: research_algorithms.surrogate -->
```csharp
public sealed class PenaltySurrogate : LossTerm
{
    public override Metric Metric => Std.Metrics.PolicyLoss;
    public override IReadOnlyList<StepColumn> Reads => [Std.Columns.Advantage];

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        return -(b.Get(LossValues.Ratio) * b.Get(LossValues.StandardizedAdvantage)).Mean();
    }
}
```
<!-- /snippet -->

The penalty term takes its weight from a **knob**. A knob is a hyperparameter that has a typed key, follows a schedule
and can be read while training. A callback can change it during a run (`TryKnob`,
[The training loop](05-training-loop.md#4-write-a-callback)). The term reads it through `LossBatch.Value`:

<!-- snippet: research_algorithms.penalty -->
```csharp
public sealed class KlPenalty : LossTerm
{
    public override Metric Metric => PenaltyPpo.ApproxKl;
    public override float Coefficient(LossBatch b) => b.Value(PenaltyPpo.PenaltyCoef);

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        return (b.Get(LossValues.Ratio) - 1f - b.Get(LossValues.LogRatio)).Mean();
    }
}
```
<!-- /snippet -->

### 5. Write the algorithm

An algorithm is a class with static `Traits`, a constructor that takes the config and an `AlgorithmSetup`, a store and
an `Update`. Everything the session needs from it is declared in the constructor:

<!-- snippet: research_algorithms.algorithm -->
```csharp
public sealed class PenaltyPpo : Algorithm<PenaltyPpoConfig, Rollout>
{
    public static readonly AlgorithmTraits Traits = new("guide.penalty_ppo", "PPO with a KL penalty",
        [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);

    public static readonly Knob<float> PenaltyCoef = new("guide.penalty_coef", min: 0f, max: 1000f, label: "KL penalty");
    public static readonly Metric ApproxKl = new("guide.penalty_ppo/approx_kl", MetricGroup.Learning, label: "Approximate KL");

    readonly GaeAdvantages _gae;
    readonly Optimizer _optimizer;
    readonly LossGroup _policyLoss;
    readonly LossGroup _valueLoss;
    readonly ISampler<ExperienceStore> _minibatches;

    public PenaltyPpo(PenaltyPpoConfig config, AlgorithmSetup setup) : base(config)
    {
        _gae = new GaeAdvantages(setup, config.Gamma, config.Lambda);
        setup.Knob(PenaltyCoef, config.PenaltyCoef);
        setup.Knob(Std.Knobs.EntropyCoef, config.EntropyCoef);
        _optimizer = setup.Optimizer(OptimizerSlot.Main, config.Optimizer, setup.Policy.Parameters());
        _policyLoss = setup.LossGroup(LossGroupKey.Policy, new PenaltySurrogate(), new KlPenalty(), new EntropyBonus());
        _valueLoss = setup.LossGroup(LossGroupKey.Value, new ValueLoss(config.ValueCoef));
        _minibatches = setup.Minibatches(config.BatchSize, config.SequenceLength);
    }

    protected override Rollout CreateStore(StoreSpec spec) => new(spec, Config.StepsPerUpdate);
    protected override void OnTruncated(in TruncatedSteps steps) => _gae.OnTruncated(steps);
    protected override void Prepare(StepLog log) => _gae.Prepare(log);

    protected override void Update(Rollout data, UpdateContext ctx)
    {
        for (int epoch = 0; epoch < Config.Epochs; epoch++)
            foreach (var batch in ctx.Batches(data, _minibatches))
            {
                if (batch.Rows < 2 && data.Count >= 2) continue;
                ctx.Step(_policyLoss.Sum(batch, ctx) + _valueLoss.Sum(batch, ctx), _optimizer);
            }
        ctx.Record(Std.Metrics.ExplainedVariance, _gae.ExplainedVariance(data.Steps));
    }
}
```
<!-- /snippet -->

The trainer builds the pieces in this order. `AlgorithmSetup` is valid only inside your constructor:

1. The policy: the network from the config's `Policy`, else from the behavior, else `DefaultNetwork` (an MLP of 64 and 64).
2. The transforms: the observation normalizer, then the config's `Transforms`.
3. Your constructor. The setup offers:
   - `Knob(key, schedule)`: a live hyperparameter. `Knob<float>` keys have a name, a range and a label. The trainer
     records each knob as the metric `knob/<name>`, so `knob/guide.penalty_coef` charts the penalty over the run.
   - `Optimizer(slot, config, parameters)`: an optimizer over the parameters you choose. `OptimizerSlot.Main` is the
     only optimizer of PPO and A2C. It names the state the optimizer is saved under, the metric of its gradient norm
     and the learning-rate knob. An algorithm with several optimizers declares one slot for each: SAC has the actor,
     critic and temperature slots, each with its own metric.
   - `LossGroup(key, terms…)`: the default terms of a group, then the terms of `config.LossTerms` for that group.
   - `Minibatches(size, sequenceLength)`: a shuffling sampler, or a sequence sampler when the network has memory, so one
     algorithm trains both kinds.
   - `PolicyCopy(name)`: a target network. `Provide(value, compute)`: a loss value of your own for other terms to read.
4. Each transform declares its step columns, and the step spec freezes.
5. `CreateStore(spec)`: `new Rollout(spec, Config.StepsPerUpdate)` is ready when that many steps are in. Then the
   transforms get `Setup`.

Then training repeats two things. Every decision the policy acts and the log records the step. When the store is ready,
`Prepare(log)` runs, the log is cut into the store, and your `Update(data, ctx)` runs once. The update context offers:

- `ctx.Batches(store, sampler)`: the minibatches, as `LossBatch` objects.
- `ctx.Step(loss, optimizer)`: backward, clip the gradient to the optimizer config's norm, step, and record the norm.
- `ctx.Record(metric, value)`: add a value to the run's metrics.
- `ctx.Value(knob)`: the knob's current value. `ctx.Stop(metric)`: end the update early, as PPO does when the KL passes its target.

Counters, checkpoints, resume and the experience log belong to the trainer, not to your algorithm.

### 6. Train from code

`TrainingLoop.Run` is the primitive under the Academy ([The training loop](05-training-loop.md) covers it in depth). It
needs an `IVectorEnv` (a batch of environments stepped
together, with no Godot in it), a config, a step budget and a seed. `LitArmEnv`, in the example folder, is a bandit with
four arms: one arm is lit, pulling it pays 1, and the lit arm changes every step.

<!-- snippet: research_algorithms.headless -->
```csharp
var config = new PenaltyPpoConfig
{
    StepsPerUpdate = 256,
    BatchSize = 64,
    Epochs = 4,
    PenaltyCoef = Schedule.Linear(1.0, 0.1),
};
var result = TrainingLoop.Run(new LitArmEnv(count: 8), config, totalSteps: 16_384, seed: 3);
```
<!-- /snippet -->

The result holds the trained policy, the reason the run finished, the steps taken and the final metrics. Export the
policy, load it the way a game does ([Models and inference](08-models-and-inference.md)), and score it:

<!-- snippet: research_algorithms.evaluate -->
```csharp
var model = _result!.Policy.Export();
var policy = Policy.From(model, new DiagnosticList())!;
var score = TrainingLoop.Evaluate(new LitArmEnv(count: 8), new PolicyDecider(policy), episodes: 200, SeedSequence.Root(99));
```
<!-- /snippet -->

With seed 3 the policy pulls the lit arm in at least 90 of 100 episodes (chance is 25). The final metrics include
`guide.penalty_ppo/approx_kl` and `knob/guide.penalty_coef`, which a linear schedule moves from 1.0 toward 0.1.

### 7. Give it an Inspector resource

The Inspector resource of a config is generated, not written. Run **Project > Tools > GodotRL: Generate code**. It reads
every `[Hyper]` property and writes `RLPenaltyPpoConfig` into `godot_rl_generated/configs/`. Commit the file, and run the
action again after you change a `[Hyper]` property. The editor warns when the file is out of date, and the example's test
fails.

The fields the Inspector shows, in order:

- **Normalize Observations** and **Observation Clip**, from the base record.
- Group **Rollout**: **Steps Per Update**, **Batch Size**, **Epochs**.
- Group **Loss**: **Gamma**, **Lambda**, **Penalty Coef**, **Value Coef**, **Entropy Coef**.
- Group **Memory**: **Sequence Length**.
- Group **Optimizer**: **Optimizer**, a picker for the optimizer kind.
- Group **Schedules**: **Penalty Coef Schedule** and **Entropy Coef Schedule**. Each takes an `RLLinearSchedule`, which
  decays the value from its start to its start times **End Factor**.

The resource builds the record and checks it. It does not stop you from adding the parts the Inspector cannot say. Make a
subclass of the leaf and override `CreateCore`. This is how a game gives the algorithm a network of its own, or the loss
term of step 2, and keeps every field in the Inspector:

<!-- snippet: research_algorithms.leaf_subclass -->
```csharp
[GlobalClass]
public partial class RLSmallNetPenaltyPpoConfig : RLPenaltyPpoConfig
{
    protected override PenaltyPpoConfig CreateCore(DiagnosticList diagnostics) =>
        base.CreateCore(diagnostics) with { Policy = new MlpNetwork([16], Ops.Tanh) };
}
```
<!-- /snippet -->

In GDScript the resource is an ordinary one:

<!-- snippet: research_algorithms.gd_config -->
```gdscript
var config := RLPenaltyPpoConfig.new()
config.StepsPerUpdate = 1024
config.PenaltyCoef = 0.5
var decay := RLLinearSchedule.new()
decay.EndFactor = 0.2
config.PenaltyCoefSchedule = decay
academy.default_algorithm = config
```
<!-- /snippet -->

Set it as **Default Algorithm** on an `RLAcademy`, as the game-dev guide does with `RLPpoConfig`. The test scene
`train_coin_chase_penalty.tscn` is the coin chase of [Getting started](../gamedev/01-getting-started.md) with this
resource as its algorithm. Its run folder has `run.json` with `algorithm` set to `guide.penalty_ppo`, the label **PPO
with a KL penalty**, the settings by name, and a `metrics.bin` that holds `knob/guide.penalty_coef`.

## What you see

- The Academy's **Default Algorithm** picker offers `RLPenaltyPpoConfig` next to `RLPpoConfig`, with no change to the
  plugin.
- The Overview tab of a run shows **Algorithm** with the label **PPO with a KL penalty** and the settings you marked
  with `Summary`.
- The charts include your metrics (`guide.penalty_ppo/approx_kl`, `knob/guide.penalty_coef`) under the group you gave them.

Your algorithm also trains on worker processes with no change: its store's learning mode picks how the workers' steps
reach it, and an algorithm that implements `IStepFloor` sets the fewest steps each agent adds to an update
([Multiple processes](07-multiple-processes.md)).

## Next

- [Networks and layers](03-networks-and-layers.md): write a layer that your algorithm's network can use.
- [Observations and values](04-observations-and-values.md): add a kind of value an agent can observe.
- [Getting started](../gamedev/01-getting-started.md): the game-dev view of the same training.
