# Write an algorithm

Build PPO with a KL penalty as new files only, train it, and pick it in the Inspector.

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

**Steps:** [read the built-ins](#1-read-the-built-in-algorithms) · [add a loss term](#2-add-one-loss-term) ·
[settings](#3-write-the-settings) · [loss terms](#4-write-the-loss-terms) · [declare](#5-declare-the-algorithm) ·
[parts](#6-build-the-parts) · [update](#7-write-the-update) · [train](#8-train-it-from-code) ·
[editor](#9-use-it-in-the-editor)

## What you'll build

PPO keeps each update small by clipping a **ratio**: the new policy's chance of an action divided by the old policy's.
Your version adds a penalty instead, which grows with the **KL divergence** (how far the new policy moved from the old
one). These are the files:

```text
PenaltyPpoConfig.cs      the settings
PenaltyPpo.cs            the algorithm
PenaltySurrogate.cs      its policy loss
KlPenalty.cs             the penalty
RLPenaltyPpoConfig.cs    the Inspector resource, generated
```

The last step trains a small game with it, where a player collects a coin, in this scene:

```text
Training (RLAcademy)         ← Default Algorithm: New RLPenaltyPpoConfig
├── Arenas (RLArenaCopies)   ← Scene: collect.tscn
└── Camera (Camera2D)
```

You need a project with the coin game of [Basic setup](../start/basic-setup.md) that builds the core as a library of its
own ([Install](../../README.md#install)). What the settings of the built-in algorithms do is on
[Choose an algorithm](../systems/algorithms.md).

## 1. Read the built-in algorithms

A **catalog** is the list GodotRL makes by scanning your code and its own. The built-in algorithms in it are these;
`Catalog<AlgorithmKind>.All` holds yours too:

<!-- snippet: research_algorithms.catalog -->
```csharp
var ids = Catalog<AlgorithmKind>.All.Where(kind => kind.IsBuiltin).Select(kind => kind.Id);
```
<!-- /snippet -->

Each algorithm has **traits**: facts the catalog reads without building it.

<!-- snippet: research_algorithms.traits -->
```csharp
var ppo = Catalog<AlgorithmKind>.Get("ppo").Traits;
var sac = Catalog<AlgorithmKind>.Get("sac").Traits;
```
<!-- /snippet -->

A config finds its algorithm through the algorithm's base class:

<!-- snippet: research_algorithms.kind_for -->
```csharp
var kind = AlgorithmKind.For(new A2cConfig());
```
<!-- /snippet -->

Read them in this order, in `core/Algorithms/` of the plugin:

- **A2C** (`A2c/A2c.cs`): one gradient step on the whole rollout. It has every part and is the shortest.
- **PPO** (`Ppo/Ppo.cs`): A2C plus a clipped ratio, epochs and minibatches. Yours starts here.
- **SAC** (`Sac/Sac.cs`): a replay buffer, twin critics, three optimizers, a target network and a learned temperature.
- **MA-POCA** (`Poca/Poca.cs`): PPO's update with a critic that sees the whole team. MAPPO (`Mappo/Mappo.cs`) is the same
  with a simpler critic.

<details>
<summary><b>Read more:</b> what each built-in can train</summary>

A **head** is one output of the network. A **loss group** is a set of loss terms that one optimizer step reduces. A
**store** keeps the experience: `Rollout` empties after each update, `Replay` keeps old steps and samples from them.

- `ppo`: discrete and continuous actions, memory, heads `policy` and `value`, groups `policy` and `value`, `Rollout`.
- `a2c`: the same as `ppo`.
- `poca` and `mappo`: discrete and continuous actions, no memory, head `policy`, groups `policy` and `value`, `Rollout`.
- `sac`: continuous actions only, no memory, heads `policy`, `q` and `q2`, groups `policy`, `critic` and `alpha`,
  `Replay`.

</details>

## 2. Add one loss term

Start with the smallest extension, [a loss term](../systems/algorithms.md#add-a-loss-term): it adds one number to the loss
of a built-in algorithm. It names the metric its value is charted under, and its weight:

<!-- snippet: research_algorithms.term_record -->
```csharp
public sealed class RatioSpread : LossTerm
{
    public static readonly Metric Spread = new("guide.ratio_spread", MetricGroup.Learning, label: "Ratio spread");

    public override Metric Metric => Spread;
    public override float Coefficient(LossBatch b) => 0.5f;
```
<!-- /snippet -->

`Compute` gives the number, from one minibatch:

<!-- snippet: algorithms.compute -->
```csharp
public override Tensor Compute(LossBatch b)
{
    ArgumentNullException.ThrowIfNull(b);
    return (b.Get(LossValues.Ratio) - 1f).Square().Mean();
}
```
<!-- /snippet -->

Add it to any config through `LossTerms`:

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

The algorithm adds each term to the loss group the term names, after its own terms.

<details>
<summary><b>Read more:</b> what a term can read</summary>

A `LossBatch` is one minibatch. `b.Get(...)` gives `LossValues.Ratio`, `LossValues.LogRatio`,
`LossValues.StandardizedAdvantage`, `LossValues.LogProb`, any step column or any head. A term says what it needs, `Reads`
for columns and `Requires` for heads, and a loss group refuses a term the algorithm cannot feed.

`RLPpoConfig` has no field for this list. To use a term from the editor, add it in a subclass of the resource, as in
[step 9](#9-use-it-in-the-editor).

</details>

## 3. Write the settings

A config is a record that derives from `AlgorithmConfig`. `PpoConfig` and `A2cConfig` derive from `OnPolicyConfig`, which
adds **Steps Per Update** and a [step floor](../systems/algorithms.md#know-how-many-steps-an-update-uses) to it. Yours
declares its own `StepsPerUpdate` and has no floor.

For the `using` lines, the types of this guide are in `GodotRL.` followed by `Actions`, `Algorithms`, `Algorithms.A2c`,
`Algorithms.Ppo`, `Config`, `Data`, `Diagnostics`, `Discovery`, `Inference`, `Keys`, `NN.Networks`, `Observations`,
`Optim`, `Seeding`, `Tensors` and `Training`. The generated `RLPenaltyPpoConfig` of step 9 is in `GodotRL` itself. `Span`
and `Math` are in `System`, `IReadOnlyList` is in `System.Collections.Generic`, and `Where` and `Select` are in
`System.Linq`. `[GlobalClass]` is in `Godot`.

Each `[Hyper]` property is one setting:

<!-- snippet: algorithms.setting -->
```csharp
[Hyper(Group = "Loss", Min = 0, SoftMax = 10, Summary = true, Help = "How hard the update is pulled back toward the policy that collected the data.")]
public Schedule PenaltyCoef { get; init; } = 1.0;
```
<!-- /snippet -->

Tell it which trainer runs it. `AlgorithmTrainer` runs every algorithm:

<!-- snippet: research_algorithms.create -->
```csharp
public override ITrainer Create(TrainerContext context) => new AlgorithmTrainer(this, context);
```
<!-- /snippet -->

A rule between two settings goes in `CheckRules`:

<!-- snippet: research_algorithms.check_rules -->
```csharp
protected override void CheckRules(DiagnosticList diagnostics)
{
    if (BatchSize > StepsPerUpdate)
        diagnostics.Error(ConfigCodes.CrossField, nameof(BatchSize),
            $"A minibatch of {BatchSize} rows is larger than the {StepsPerUpdate} rows one update collects.");
}
```
<!-- /snippet -->

Checking never throws. It lists each mistake with its property:

<!-- snippet: research_algorithms.check -->
```csharp
var diagnostics = new DiagnosticList();
new PenaltyPpoConfig { StepsPerUpdate = 128, BatchSize = 256, Epochs = 0 }.Check(diagnostics);
```
<!-- /snippet -->

This gives `config.cross_field BatchSize` (your rule) and `config.out_of_range Epochs` (the `Min` of its `[Hyper]`).

<details>
<summary><b>Read more:</b> what <code>[Hyper]</code> says</summary>

- `Min` and `Max` are hard limits. `SoftMax` ends the slider, and a bigger value is allowed.
- `Group` becomes an Inspector group and `Help` the tooltip.
- `Summary = true` puts the setting on the run's page. Mark the few that tell runs apart.
- A `Schedule` is a number that changes over the run. `Schedule.Constant` and `Schedule.Linear` are built in, and a plain
  number becomes a constant. The length of the run is not a setting: training hands it to the schedule.
- An `OptimizerConfig` property holds one of the optimizer kinds, such as `AdamConfig`, and shows a picker.
- A property marked `[CodeOnly]` has no Inspector field. The base record has `Policy` (the network), `Transforms` and
  `LossTerms`. A settable property with neither mark is an error.

Every reader of the settings uses one schema, built from the attributes:

<!-- snippet: research_algorithms.schema -->
```csharp
var schema = ConfigSchema.Of<PpoConfig>();
var batchSize = schema.Find(nameof(PpoConfig.BatchSize))!;
```
<!-- /snippet -->

</details>

## 4. Write the loss terms

The built-in `A2cPolicyLoss` and `ClippedPolicyLoss` are the ones to read beside these.

The new policy loss is PPO's without the clip. It reads the advantages:

<!-- snippet: research_algorithms.surrogate_declare -->
```csharp
public sealed class PenaltySurrogate : LossTerm
{
    public override Metric Metric => Std.Metrics.PolicyLoss;
    public override IReadOnlyList<StepColumn> Reads => [Std.Columns.Advantage];
```
<!-- /snippet -->

<!-- snippet: research_algorithms.surrogate_compute -->
```csharp
public override Tensor Compute(LossBatch b)
{
    ArgumentNullException.ThrowIfNull(b);
    return -(b.Get(LossValues.Ratio) * b.Get(LossValues.StandardizedAdvantage)).Mean();
}
```
<!-- /snippet -->

The second term is the penalty. Its weight comes from a **knob**, a setting with a typed key that can be read while
training:

<!-- snippet: research_algorithms.penalty_weight -->
```csharp
public sealed class KlPenalty : LossTerm
{
    public override Metric Metric => PenaltyPpo.ApproxKl;
    public override float Coefficient(LossBatch b) => b.Value(PenaltyPpo.PenaltyCoef);
```
<!-- /snippet -->

It computes the approximate KL divergence:

<!-- snippet: research_algorithms.penalty_compute -->
```csharp
public override Tensor Compute(LossBatch b)
{
    ArgumentNullException.ThrowIfNull(b);
    return (b.Get(LossValues.Ratio) - 1f - b.Get(LossValues.LogRatio)).Mean();
}
```
<!-- /snippet -->

## 5. Declare the algorithm

An algorithm derives from `Algorithm<TConfig, TStore>`. Its constructor takes the config and an `AlgorithmSetup`:

<!-- snippet: algorithms.class -->
```csharp
public sealed class PenaltyPpo : Algorithm<PenaltyPpoConfig, Rollout>
{
    readonly GaeAdvantages _gae;
    readonly Optimizer _optimizer;
    readonly LossGroup _policyLoss;
    readonly LossGroup _valueLoss;
    readonly ISampler<ExperienceStore> _minibatches;

    public PenaltyPpo(PenaltyPpoConfig config, AlgorithmSetup setup) : base(config)
```
<!-- /snippet -->

Add its traits:

<!-- snippet: algorithms.traits -->
```csharp
public static readonly AlgorithmTraits Traits = new("guide.penalty_ppo", "PPO with a KL penalty",
    [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);
```
<!-- /snippet -->

And its own keys:

<!-- snippet: research_algorithms.keys -->
```csharp
public static readonly Knob<float> PenaltyCoef = new("guide.penalty_coef", min: 0f, max: 1000f, label: "KL penalty");
public static readonly Metric ApproxKl = new("guide.penalty_ppo/approx_kl", MetricGroup.Learning, label: "Approximate KL");
```
<!-- /snippet -->

> [!WARNING]
> Give every id an owner, such as `guide.`. The catalog refuses an algorithm id without a dot, and a knob or metric
> without an owner gets the warning `key.missing_owner`. The built-in ids have none.

## 6. Build the parts

In the constructor, ask the setup for everything the algorithm uses. First the advantages and the knobs:

<!-- snippet: algorithms.knobs -->
```csharp
_gae = new GaeAdvantages(setup, config.Gamma, config.Lambda);
setup.Knob(PenaltyCoef, config.PenaltyCoef);
setup.Knob(Std.Knobs.EntropyCoef, config.EntropyCoef);
```
<!-- /snippet -->

Then the optimizer, the loss groups and the minibatches:

<!-- snippet: algorithms.losses -->
```csharp
_optimizer = setup.Optimizer(OptimizerSlot.Main, config.Optimizer, setup.Policy.Parameters());
_policyLoss = setup.LossGroup(LossGroupKey.Policy, new PenaltySurrogate(), new KlPenalty(), new EntropyBonus());
_valueLoss = setup.LossGroup(LossGroupKey.Value, new ValueLoss(config.ValueCoef));
_minibatches = setup.Minibatches(config.BatchSize, config.SequenceLength);
```
<!-- /snippet -->

Last, say where the experience goes and how the advantages are filled in:

<!-- snippet: research_algorithms.store -->
```csharp
protected override Rollout CreateStore(StoreSpec spec) => new(spec, Config.StepsPerUpdate);
protected override void OnTruncated(in TruncatedSteps steps) => _gae.OnTruncated(steps);
protected override void Prepare(StepLog log) => _gae.Prepare(log);
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> everything the setup gives</summary>

`AlgorithmSetup` works only inside your constructor.

- `Knob(key, schedule)`: a live setting, charted as `knob/<name>`.
- `Optimizer(slot, config, parameters)`: an optimizer over the parameters you choose. The slot names its saved state, its
  gradient-norm metric and its learning-rate knob. PPO and A2C use `OptimizerSlot.Main`. With several optimizers, declare
  one slot each, as SAC does.
- `LossGroup(key, terms...)`: your terms, then the config's `LossTerms` for that group.
- `Minibatches(size, sequenceLength)`: shuffled rows, or runs of consecutive steps when the network has memory. So one
  algorithm trains both kinds.
- `PolicyCopy(name)`: a target network.
- `Team()`: what the agent's whole team saw, did and was paid, as MA-POCA and MAPPO read it.
- `Provide(value, compute)`: a loss value of your own for other terms to read.

GodotRL builds in this order: the network (from the config's `Policy`, else the behavior's, else `DefaultNetwork`, two
layers of 64), your constructor, the step columns (observation normalizer, then the config's `Transforms`), the store.

</details>

<details>
<summary><b>Read more:</b> a store of your own</summary>

Derive from `ExperienceStore` (`GodotRL.Data`) and keep the steps in a `StepTable.Stored`. This one keeps the newest steps of
several updates:

<!-- snippet: research_stores.steps -->
```csharp
public sealed class NewestSteps(StoreSpec spec, int capacity, int stepsPerUpdate) : ExperienceStore(spec)
{
    StepTable? _steps;

    public override StepTable Steps => _steps ??= StepTable.Stored(base.Spec, capacity + stepsPerUpdate);
```
<!-- /snippet -->

A stored table keeps [images](../systems/observations.md#give-it-a-picture) as bytes, a quarter of the memory. `new
StepTable(...)` works too, but keeps them as floats. `Append` and `CopyRows` move rows between both kinds:

<!-- snippet: research_stores.add -->
```csharp
public override void Add(StepTable closedSteps)
{
    Steps.Append(closedSteps);
    int tooMany = Steps.Count - capacity;
    if (tooMany <= 0) return;
    Steps.CopyRows(Steps, Rows(from: tooMany), Rows(from: 0));
    Steps.Count = capacity;
}

int[] Rows(int from) => Enumerable.Range(from, capacity).ToArray();
```
<!-- /snippet -->

Bytes cannot be read in place as floats: `Row`, `Column` and `At` on such a column stop with `steps.images_as_bytes`. Copy the
values out:

<!-- snippet: research_stores.read_picture -->
```csharp
var picture = new float[store.Spec.WidthOf(Std.Columns.Observation)];
store.Steps.ReadRow(Std.Columns.Observation, row, picture);
```
<!-- /snippet -->

`ReadRows` copies several rows, `Tensor(column)` the whole column, and `Gather` puts the rows you name into a live table,
made with `new StepTable(spec, capacity)`. The batches of `ctx.Batches` are already floats, so a loss term needs none of
this.

<details>
<summary>The whole store</summary>

<!-- snippet: research_stores.whole_store -->
```csharp
/// <summary>Keeps the newest steps of the last updates, so each step is learned from more than once.</summary>
public sealed class NewestSteps(StoreSpec spec, int capacity, int stepsPerUpdate) : ExperienceStore(spec)
{
    StepTable? _steps;

    public override StepTable Steps => _steps ??= StepTable.Stored(base.Spec, capacity + stepsPerUpdate);

    public override LearningMode Learning => LearningMode.OffPolicy;
    public override long Count => Steps.Count;
    public override int StepsPerUpdate => stepsPerUpdate;

    public override void Add(StepTable closedSteps)
    {
        Steps.Append(closedSteps);
        int tooMany = Steps.Count - capacity;
        if (tooMany <= 0) return;
        Steps.CopyRows(Steps, Rows(from: tooMany), Rows(from: 0));
        Steps.Count = capacity;
    }

    int[] Rows(int from) => Enumerable.Range(from, capacity).ToArray();

    public override bool Ready(in StorageStatus status) => status.NewSteps >= stepsPerUpdate;
    public override void Save(StateWriter w) => Steps.Write(w.Child("steps"));

    public override void Load(StateReader r)
    {
        Steps.Clear();
        Steps.Append(StepTable.Read(r.Child("steps")));
    }
}
```
<!-- /snippet -->

</details>

</details>

## 7. Write the update

`Update` runs each time the store holds enough steps:

<!-- snippet: algorithms.update -->
```csharp
for (int epoch = 0; epoch < Config.Epochs; epoch++)
    foreach (var batch in ctx.Batches(data, _minibatches))
    {
        if (batch.Rows < 2 && data.Count >= 2) continue;
        ctx.Step(_policyLoss.Sum(batch, ctx) + _valueLoss.Sum(batch, ctx), _optimizer);
    }
```
<!-- /snippet -->

`ctx.Step` runs the backward pass, clips the gradient, steps the optimizer and records the gradient norm. A last minibatch
of one row is skipped.

<details>
<summary><b>Read more:</b> the rest of the update context</summary>

- `ctx.Batches(store, sampler)`: the minibatches.
- `ctx.Record(metric, value)`: adds a value to the run's metrics.
- `ctx.Value(knob)`: the knob's value in this update.
- `ctx.Stop(metric)`: ends the update early, as PPO does when the KL passes its target.

Counters, resume and the log of steps are GodotRL's work, not the algorithm's.

</details>

## 8. Train it from code

`TrainingLoop.Run` needs no scene. It takes an environment written in C#, a config, a number of steps and a seed. Copy
`LitArmEnv` from [the complete example](#the-complete-example): four arms, and pulling the lit one pays 1.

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

Score the trained policy the way a game would play it:

<!-- snippet: research_algorithms.evaluate -->
```csharp
var model = result.Policy.Export();
var policy = Policy.From(model, new DiagnosticList())!;
var score = TrainingLoop.Evaluate(new LitArmEnv(count: 8), new PolicyDecider(policy), episodes: 200, SeedSequence.Root(99));
```
<!-- /snippet -->

See [train without Godot](../systems/training-loop-and-modules.md#train-without-godot) for the loop.

## 9. Use it in the editor

Press **Build**, run **Project > Tools > GodotRL: Generate code**, then press **Build** again. The action reads your
built code and writes `RLPenaltyPpoConfig` into `godot_rl_generated/configs/`. Commit the file. Do the same after you
change a `[Hyper]` property; the editor warns when the file is out of date.

Set the resource as **Default Algorithm** on an `RLAcademy`, or do it in code:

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

To add what the Inspector cannot say, such as a network of your own or a loss term, subclass the resource:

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

<details>
<summary><b>Read more:</b> the fields the Inspector shows</summary>

- **Normalize Observations** and **Observation Clip**, from the base record.
- **Rollout**: **Steps Per Update**, **Batch Size**, **Epochs**.
- **Loss**: **Gamma**, **Lambda**, **Penalty Coef**, **Value Coef**, **Entropy Coef**.
- **Memory**: **Sequence Length**.
- **Optimization**: **Optimizer**.
- **Schedules**: **Penalty Coef Schedule** and **Entropy Coef Schedule**. An `RLLinearSchedule` here lowers the value
  from where it starts to that value times **End Factor**.

</details>

Now make the training scene. It is the one of
[Basic setup](../start/basic-setup.md#7-make-the-training-scene) with your algorithm and without `StopAtReward`:

- `RLAcademy` (the root): **Default Algorithm**: **New RLPenaltyPpoConfig**, **Time Scale**: 16, **Total Steps**: 8192.
- In that resource: **Steps Per Update**: 1024, **Epochs**: 4, **Penalty Coef**: 0.5, and no schedule.
- `RLArenaCopies`: **Scene**: `collect.tscn`, **Copies**: 16, **Spacing**: 400.
- `Camera2D`: **Position**: 600, 600 and **Zoom**: 0.4.

Then click **Train**. 8,192 steps is a short run that shows your algorithm working in a scene, not a finished agent.

## What you see

- With seed 3, the policy of step 8 pulls the lit arm in at least 90 of 100 episodes. Guessing gets 25.
- In step 8 the penalty falls from 1.0 toward 0.1. In the scene of step 9 it stays at 0.5. Both chart it as
  `knob/guide.penalty_coef`, next to `guide.penalty_ppo/approx_kl`.
- **Default Algorithm** offers `RLPenaltyPpoConfig` beside `RLPpoConfig`.
- The run's **Setup** card shows **PPO with a KL penalty** and the settings marked `Summary`. Its `run.json` names the
  algorithm `guide.penalty_ppo`.

It also trains on [worker processes](../systems/multi-process.md) with no change. The store decides how the workers'
steps reach it.

A [step floor](../systems/algorithms.md#know-how-many-steps-an-update-uses) is the fewest steps each agent adds to an
update. To give yours one, derive the config from `OnPolicyConfig` (`GodotRL.Algorithms`) in place of `AlgorithmConfig`,
and remove your `StepsPerUpdate`, which it brings. Then implement `IStepFloor` (`GodotRL.Data`) on the algorithm:
**Step Floor** on **Auto** uses its number. Without the `OnPolicyConfig`, `IStepFloor` does nothing.

## The complete example

<details>
<summary><code>PenaltyPpoConfig.cs</code></summary>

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

    [Hyper(Group = "Optimization", Summary = true, Help = "How the network is trained: the kind of optimizer, its learning rate and gradient clipping.")]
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

</details>

<details>
<summary><code>PenaltyPpo.cs</code></summary>

<!-- snippet: research_algorithms.algorithm -->
```csharp
public sealed class PenaltyPpo : Algorithm<PenaltyPpoConfig, Rollout>
{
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

    public static readonly AlgorithmTraits Traits = new("guide.penalty_ppo", "PPO with a KL penalty",
        [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);

    public static readonly Knob<float> PenaltyCoef = new("guide.penalty_coef", min: 0f, max: 1000f, label: "KL penalty");
    public static readonly Metric ApproxKl = new("guide.penalty_ppo/approx_kl", MetricGroup.Learning, label: "Approximate KL");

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

</details>

<details>
<summary><code>PenaltySurrogate.cs</code> and <code>KlPenalty.cs</code></summary>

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

</details>

<details>
<summary><code>RatioSpread.cs</code>, the term of step 2</summary>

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

</details>

<details>
<summary><code>LitArmEnv.cs</code>, the environment</summary>

<!-- snippet: research_algorithms.lit_arm_env -->
```csharp
public sealed class LitArmEnv(int count) : IVectorEnv
{
    public const int Arms = 4;

    readonly int[] _lit = new int[count];
    Rng _rng = new(0);

    public int Count => count;
    public ObservationSpec Observation { get; } = ObservationSpec.Vector(Arms, ["arm_0", "arm_1", "arm_2", "arm_3"]);
    public ActionSpec Actions { get; } = new(ActionBranch.Discrete("pull", Arms));

    public void Reset(long seed, Span<float> observations)
    {
        _rng = new Rng((ulong)seed);
        for (int i = 0; i < count; i++) Light(i, observations);
    }

    public void Step(ReadOnlySpan<float> actions, Span<float> observations, Span<float> rewards,
                     Span<StepOutcome> outcomes, Span<float> finalObservations)
    {
        for (int i = 0; i < count; i++)
        {
            rewards[i] = (int)actions[i] == _lit[i] ? 1f : 0f;
            outcomes[i] = StepOutcome.Terminated;
            observations.Slice(i * Arms, Arms).CopyTo(finalObservations.Slice(i * Arms, Arms));
            Light(i, observations);
        }
    }

    void Light(int env, Span<float> observations)
    {
        _lit[env] = Math.Min((int)(_rng.NextFloat() * Arms), Arms - 1);
        var row = observations.Slice(env * Arms, Arms);
        row.Clear();
        row[_lit[env]] = 1f;
    }
}
```
<!-- /snippet -->

</details>

---

**Next:** [Write a layer](write-a-layer.md) for the network your algorithm trains ·
[Networks and layers](../systems/networks-and-layers.md) · [Write a value kind](write-a-value-kind.md)
