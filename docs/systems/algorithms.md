# Choose an algorithm

The **algorithm** is the method that turns the rewards your agents collect into a better **policy** (the part that picks
actions).

<!-- snippet: algorithms.pick -->
```gdscript
extends RLAcademy


func _enter_tree() -> void:
	var ppo := RLPpoConfig.new()
	default_algorithm = ppo
	super()
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [pick the algorithm](#pick-the-algorithm) · [PPO, A2C or SAC](#choose-between-ppo-a2c-and-sac) · [one per behavior](#give-one-behavior-its-own-algorithm) · [use SAC](#use-sac) · [learning rate](#change-the-learning-rate) · [exploring](#keep-the-agent-trying-new-things) · [planning ahead](#make-the-agent-plan-further-ahead) · [steps per update](#learn-from-more-steps-at-once)
- **Advanced:** [schedules](#change-a-setting-while-training) · [steps with many agents](#know-how-many-steps-an-update-uses) · [add a loss term](#add-a-loss-term) · [write your own algorithm](#write-your-own-algorithm)
- **Fix a problem:** [no algorithm](#behavior-trains-but-has-no-algorithm) · [SAC and choices](#sac-cannot-train-discrete-actions) · [own algorithm not used](#a-behaviors-own-algorithm-is-not-used) · [`Optimizer` does not compile](#cannot-find-member-learningrate-in-base-null)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Pick the algorithm

In the Inspector of the `RLAcademy`, set **Default Algorithm** to **New RLPpoConfig**. Every behavior that trains uses it.
Click the new resource to open its settings. **Save As** in the same menu makes it a file that several scenes can share.

To do the same from code, extend `RLAcademy` and set it before `super()`:

<!-- snippet: algorithms.pick -->
```gdscript
extends RLAcademy


func _enter_tree() -> void:
	var ppo := RLPpoConfig.new()
	default_algorithm = ppo
	super()
```
<!-- /snippet -->

> [!WARNING]
> The Academy reads its settings inside `super()`. A value you set after it, or in `_ready()`, is ignored.

## Choose between PPO, A2C and SAC

Start with PPO. Change only when you have a reason:

- **PPO** (`RLPpoConfig`) works for choices, on/off actions and ranges. It learns from each batch several times and limits
  how far one update may move the policy, so odd settings do less harm.
- **A2C** (`RLA2cConfig`) takes the same actions. It learns from each small batch once, so updates are cheap and frequent.
  It is less steady than PPO, and its learning rate matters more. It suits small tasks with many agents.
- **SAC** (`RLSacConfig`) takes ranges only. It keeps old experience and learns from it many times, so it usually needs
  fewer game steps and more computing. Try it when your game is slow to run.

## Give one behavior its own algorithm

Turn on the behavior's own algorithm and set it:

<!-- snippet: algorithms.behavior -->
```gdscript
static func use_a2c(behavior: RLBehavior) -> void:
	behavior.override_algorithm = true
	behavior.algorithm = RLA2cConfig.new()
```
<!-- /snippet -->

In the Inspector, tick **Override Algorithm** on the behavior and set **Algorithm**. The other behaviors keep the
Academy's.
While **Override Algorithm** is off, the **Algorithm** row is greyed and reads `<Academy default: PPO>`. **Check scene**
names the algorithm that won: `coin_chaser: A2C, 2 observations, 1 action branch (5)`.

> [!NOTE]
> `RLArenaCopies` has the same two settings. They win over the behavior's, and the behavior's win over the Academy's.

## Use SAC

Every action of the agent must be a range, such as a `Vector2`:

<!-- snippet: algorithms.range_actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := Vector2.ZERO    # two numbers, each -1 to 1
```
<!-- /snippet -->

Then give the behavior an `RLSacConfig`:

<!-- snippet: algorithms.sac -->
```gdscript
static func use_sac(behavior: RLBehavior) -> void:
	var sac := RLSacConfig.new()
	sac.WarmupSteps = 2000
	behavior.override_algorithm = true
	behavior.algorithm = sac
```
<!-- /snippet -->

Give SAC a choice and the scene check fails:

```text
coin_chaser.actions.move: SAC cannot train discrete actions. [algorithm.unsupported_actions]
```

SAC's default network is two layers of 256, larger than PPO's two of 64. It first collects **Warmup Steps** (1000 unless you change it) with the untrained policy, then starts learning.

## Change the learning rate

The **learning rate** is how big each learning step is. It belongs to the optimizer:

<!-- snippet: algorithms.learning_rate -->
```gdscript
static func learn_faster(ppo: Resource) -> void:
	ppo.Optimizer.LearningRate = 0.001
```
<!-- /snippet -->

PPO starts at 0.0003, A2C at 0.0007. SAC has three optimizers, each at 0.0003.

Too high and the reward swings or collapses. Too low and it barely moves. Change this first when training misbehaves.

The optimizer is an `RLAdamConfig`, the only kind built in. **Max Grad Norm** (on, 0.5) caps one learning step, so a single
odd batch cannot wreck the agent.

> [!NOTE]
> Type the variable as `Resource` here, not `RLPpoConfig`: see
> [the compile error](#cannot-find-member-learningrate-in-base-null).

## Keep the agent trying new things

Raise `EntropyCoef` to make the agent try more:

<!-- snippet: algorithms.entropy -->
```gdscript
static func explore_more(ppo: RLPpoConfig) -> void:
	ppo.EntropyCoef = 0.01
```
<!-- /snippet -->

**Entropy Coef** pays the agent a little for staying random. It starts at 0. Raise it when the agent settles on one habit
early and stops improving.

## Make the agent plan further ahead

Raise `Gamma` to make later rewards count more:

<!-- snippet: algorithms.gamma -->
```gdscript
static func plan_further_ahead(ppo: RLPpoConfig) -> void:
	ppo.Gamma = 0.999
```
<!-- /snippet -->

**Gamma** (0.99) is how much a later reward counts. Raise it when the reward comes long after the action that earned it.

<details>
<summary><b>Read more:</b> what the number means</summary>

A reward that comes 100 decisions later counts 0.99 to the power 100, about 0.37 of its size. With 0.999 it counts about
0.9. A higher value lets the agent see further, and also makes it harder to tell which action earned the reward.

The time between decisions matters too: with a longer **Decision Period**, the same number of decisions covers more game
time.

</details>

## Learn from more steps at once

Raise `StepsPerUpdate`, and `BatchSize` with it:

<!-- snippet: algorithms.rollout -->
```gdscript
static func learn_from_more_steps(ppo: RLPpoConfig) -> void:
	ppo.StepsPerUpdate = 4096
	ppo.BatchSize = 128
```
<!-- /snippet -->

**Steps Per Update** is how many steps all agents together collect before PPO learns. **Batch Size** is how many of them
one learning pass reads. More steps give a steadier update, and fewer updates.

**Epochs** (10) is how many times PPO reads the same steps. Lower it if training is unsteady.

Fewer steps can be faster too. On the coin chase of [Your first agent](../guides/first-agent.md), 1024 steps per update
reached the reward goal in about 9,000 steps, and 2048 in about 12,000. Change one setting at a time, and compare the
charts.

---

# Advanced

## Change a setting while training

PPO lowers its learning rate to zero over the Academy's **Total Steps**. To keep it constant, remove the schedule:

<!-- snippet: algorithms.constant_rate -->
```gdscript
static func keep_the_learning_rate(ppo: Resource) -> void:
	ppo.Optimizer.LearningRateSchedule = null
```
<!-- /snippet -->

To lower another setting the same way, give it an `RLLinearSchedule`:

<!-- snippet: algorithms.fade -->
```gdscript
static func explore_less_over_time(ppo: RLPpoConfig) -> void:
	var fade := RLLinearSchedule.new()
	fade.EndFactor = 0.1
	ppo.EntropyCoef = 0.02
	ppo.EntropyCoefSchedule = fade
```
<!-- /snippet -->

The value starts at `EntropyCoef` and ends at that value times **End Factor**.
PPO's own learning rate shows on the run's **Setup** card as `0.0003 → 0`. A2C's learning rate has no schedule.

A schedule fits the learning rate of every optimizer, PPO's **Clip Range** and **Entropy Coef**, and A2C's
**Entropy Coef**. In the Inspector they are the settings that end in **Schedule**.

<details>
<summary><b>Read more:</b> runs that stop early</summary>

A schedule follows **Total Steps**, not your goal. A run that stops at a reward goal halfway ends with the value only
halfway down.

</details>

## Know how many steps an update uses

An update uses the larger of **Steps Per Update** and the number of agents times the **step floor**, the fewest steps
each agent gives to one update. So with many agents, PPO and A2C make the update bigger. To change the floor, set
**Step Floor** in the Inspector to **Off**, or to **Fixed** with your own **Min Steps Per Agent**. **Auto** is the default.

<details>
<summary><b>Read more:</b> the numbers</summary>

**Auto** is `ceil(3 / (1 − Gamma × Lambda))` for PPO, kept between 8 and 256: 51 at the defaults. For A2C it is 5.

**Lambda** says how far back a reward is credited to the actions that led to it. PPO's is 0.95. A2C's is 1, so a reward is
credited to every action before it.

At PPO's defaults, 96 agents give 4,896 steps, not 2,048. GodotRL reports `training.floor_raises_update` when this
happens. SAC has no floor.

The run's **Setup** card shows **Steps per update** (your number) and **Steps per agent** (`85 · floor 51 (auto)`). While
the floor makes the update bigger, it adds **Used per update** with a note. To keep your number, raise **Steps Per
Update**, use fewer copies, or set **Step Floor** to **Off** or **Fixed**.

A short piece of one agent's play ends in a guess of the reward still to come. The floor keeps most of each advantage
made of real rewards.

</details>

## Add a loss term

The smallest extension in C# changes what a built-in algorithm optimizes. Subclass `LossTerm` (namespace
`GodotRL.Algorithms`) and compute one number from the minibatch:

<!-- snippet: algorithms.compute -->
```csharp
public override Tensor Compute(LossBatch b)
{
    ArgumentNullException.ThrowIfNull(b);
    return (b.Get(LossValues.Ratio) - 1f).Square().Mean();
}
```
<!-- /snippet -->

Then add it to the config:

<!-- snippet: algorithms.extra_term -->
```csharp
var config = new PpoConfig
{
    StepsPerUpdate = 256,
    BatchSize = 64,
    Epochs = 4,
    LossTerms = [new RatioSpread()],
};
```
<!-- /snippet -->

The term joins the policy loss, and its value is charted under its own `Metric`.

<details>
<summary><b>Read more:</b> the whole term</summary>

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

## Write your own algorithm

To add an algorithm, add these files. No plugin file changes, and nothing is registered:

```text
PenaltyPpoConfig.cs      the settings, a record
PenaltyPpo.cs            the algorithm
PenaltySurrogate.cs      its loss terms (with KlPenalty.cs)
```

The example is PPO that punishes a policy for moving too far, where PPO clips it. The smallest built-in to read beside it
is `A2c`. Types come from the `GodotRL.Algorithms`, `GodotRL.Config` and `GodotRL.Keys` namespaces.

### Declare a setting

A config is a record that derives from `AlgorithmConfig`. Each `[Hyper]` property shows in the Inspector, is saved with
the run and is checked before training:

<!-- snippet: algorithms.setting -->
```csharp
[Hyper(Group = "Loss", Min = 0, SoftMax = 10, Summary = true, Help = "How hard the update is pulled back toward the policy that collected the data.")]
public Schedule PenaltyCoef { get; init; } = 1.0;
```
<!-- /snippet -->

A `Schedule` can change over the run. Give your ids an owner, such as `guide.`: the built-in ids have none.

### Say what it can train

<!-- snippet: algorithms.traits -->
```csharp
public static readonly AlgorithmTraits Traits = new("guide.penalty_ppo", "PPO with a KL penalty",
    [Std.Heads.Policy, Std.Heads.Value], [LossGroupKey.Policy, LossGroupKey.Value], ActionKinds.Both, Memory: true);
```
<!-- /snippet -->

A **trait** is a fact GodotRL reads without building the algorithm: its id, its label, the network outputs (heads) it
needs, its loss groups, and the actions it takes.

### Build the parts

An algorithm derives from `Algorithm<TConfig, TStore>`. Its store keeps the experience: `Rollout` empties after each
update, `Replay` keeps old steps.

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

The constructor gets an `AlgorithmSetup`. `GaeAdvantages` computes the advantages. A **knob** is a
setting that follows a schedule and is charted as `knob/<name>`:

<!-- snippet: algorithms.knobs -->
```csharp
_gae = new GaeAdvantages(setup, config.Gamma, config.Lambda);
setup.Knob(PenaltyCoef, config.PenaltyCoef);
setup.Knob(Std.Knobs.EntropyCoef, config.EntropyCoef);
```
<!-- /snippet -->

A **loss group** is a set of loss terms that one optimizer step reduces:

<!-- snippet: algorithms.losses -->
```csharp
_optimizer = setup.Optimizer(OptimizerSlot.Main, config.Optimizer, setup.Policy.Parameters());
_policyLoss = setup.LossGroup(LossGroupKey.Policy, new PenaltySurrogate(), new KlPenalty(), new EntropyBonus());
_valueLoss = setup.LossGroup(LossGroupKey.Value, new ValueLoss(config.ValueCoef));
_minibatches = setup.Minibatches(config.BatchSize, config.SequenceLength);
```
<!-- /snippet -->

`setup.Minibatches` also handles networks with memory.

### Update

`Update` runs when the store holds enough steps:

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

### Train it from code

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

`TrainingLoop.Run` needs no scene: it takes an environment written in C#, here the example's `LitArmEnv`.

### Use it in the editor

Run **Project > Tools > GodotRL: Generate code**. It writes `RLPenaltyPpoConfig` into `godot_rl_generated/configs/`, and
you pick it as **Default Algorithm** like any other. Commit the file, and run the action again when a `[Hyper]` property
changes.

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

To add what the Inspector cannot say, such as a network of your own, subclass the generated resource:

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

---

# Fix a problem

## "Behavior trains but has no algorithm"

Set **Default Algorithm** on the `RLAcademy`, or tick **Override Algorithm** on the behavior (or the `RLArenaCopies`) and set
**Algorithm**. If you
set it from code, set it before `super()` in `_enter_tree()`.

## "SAC cannot train discrete actions"

A choice or an on/off action is discrete.

❌ **Wrong**

<!-- snippet: getting_started.actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: algorithms.range_actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := Vector2.ZERO    # two numbers, each -1 to 1
```
<!-- /snippet -->

Or keep your actions and use PPO or A2C.

## A behavior's own algorithm is not used

**Override Algorithm** is off. Set both:

<!-- snippet: algorithms.behavior -->
```gdscript
static func use_a2c(behavior: RLBehavior) -> void:
	behavior.override_algorithm = true
	behavior.algorithm = RLA2cConfig.new()
```
<!-- /snippet -->

If it is on, look at your `RLArenaCopies`: its own **Algorithm** wins.

## "Cannot find member `LearningRate` in base `null`"

GDScript cannot reach a setting of `Optimizer` through a variable typed `RLPpoConfig` or `RLA2cConfig`: the Inspector
group and the setting share the name. Type the variable as `Resource`:

<!-- snippet: algorithms.learning_rate -->
```gdscript
static func learn_faster(ppo: Resource) -> void:
	ppo.Optimizer.LearningRate = 0.001
```
<!-- /snippet -->

---

# Reference

## Algorithms

### RLAlgorithmConfig

<!-- api: RLAlgorithmConfig -->
**Functions you override**

- `CreateCore(DiagnosticList diagnostics) -> AlgorithmConfig` (required): Builds the C# config from the settings. Override it in a subclass of a kind to add what the Inspector cannot say, such as a network made in code.

**Functions you call**

- `ToCore(DiagnosticList diagnostics) -> AlgorithmConfig`: The C# config with the Inspector's values, checked. Problems are added to `diagnostics`.
<!-- /api -->

### RLPpoConfig

<!-- api: RLPpoConfig -->
**Settings in the Inspector**

- **Normalize Observations** (`NormalizeObservations`, default `true`): Scale observations by their running mean and standard deviation (stored in the model).
- **Observation Clip** (`ObservationClip`, default `10`): Normalized observations are clipped to ± this.
- **Steps Per Update** (`StepsPerUpdate`, default `2048`): Environment steps collected per update, over all agents. With many agents an update may use more: see Step Floor.
- **Step Floor** (`StepFloor`): The fewest steps each agent gives an update. Auto: the algorithm's own (PPO from Gamma and Lambda, A2C 5). Off: Steps per update only. Fixed: Min Steps Per Agent.
- **Min Steps Per Agent** (`MinStepsPerAgent`, default `64`): The fewest steps each agent gives an update when Step Floor is Fixed.
- **Batch Size** (`BatchSize`, default `64`): Rows per minibatch.
- **Epochs** (`Epochs`, default `10`): Passes over the rollout per update.
- **Gamma** (`Gamma`, default `0.99`): Discount.
- **Lambda** (`Lambda`, default `0.95`): GAE lambda.
- **Clip Range** (`ClipRange`, default `0.2`): Ratio clip.
- **Value Coef** (`ValueCoef`, default `0.5`): Value loss weight.
- **Entropy Coef** (`EntropyCoef`, default `0.0`): Entropy bonus.
- **Use Target Kl** (`UseTargetKl`, default `false`): Turns Target Kl on; off leaves it unset.
- **Target Kl** (`TargetKl`, default `0`): Stop the update's epochs at 1.5 × this KL.
- **Sequence Length** (`SequenceLength`, default `16`): Networks with memory train on chunks of this many consecutive steps of one agent.
- **Optimizer** (`Optimizer`): How the network is trained: the kind of optimizer, its learning rate and gradient clipping.
- **Clip Range Schedule** (`ClipRangeSchedule`): How Clip Range changes over the run; empty keeps it constant.
- **Entropy Coef Schedule** (`EntropyCoefSchedule`): How Entropy Coef changes over the run; empty keeps it constant.
<!-- /api -->

### RLA2cConfig

<!-- api: RLA2cConfig -->
**Settings in the Inspector**

- **Normalize Observations** (`NormalizeObservations`, default `true`): Scale observations by their running mean and standard deviation (stored in the model).
- **Observation Clip** (`ObservationClip`, default `10`): Normalized observations are clipped to ± this.
- **Gamma** (`Gamma`, default `0.99`): Discount.
- **Lambda** (`Lambda`, default `1`): GAE lambda; 1 gives n-step returns.
- **Value Coef** (`ValueCoef`, default `0.5`): Value loss weight.
- **Entropy Coef** (`EntropyCoef`, default `0.0`): Entropy bonus.
- **Normalize Advantages** (`NormalizeAdvantages`, default `false`): Standardize the rollout's advantages before the policy loss.
- **Steps Per Update** (`StepsPerUpdate`, default `80`): Environment steps collected per update, over all agents. With many agents an update may use more: see Step Floor.
- **Step Floor** (`StepFloor`): The fewest steps each agent gives an update. Auto: the algorithm's own (PPO from Gamma and Lambda, A2C 5). Off: Steps per update only. Fixed: Min Steps Per Agent.
- **Min Steps Per Agent** (`MinStepsPerAgent`, default `64`): The fewest steps each agent gives an update when Step Floor is Fixed.
- **Sequence Length** (`SequenceLength`, default `16`): Networks with memory train on chunks of this many consecutive steps of one agent.
- **Optimizer** (`Optimizer`): How the network is trained: the kind of optimizer, its learning rate and gradient clipping.
- **Entropy Coef Schedule** (`EntropyCoefSchedule`): How Entropy Coef changes over the run; empty keeps it constant.
<!-- /api -->

### RLSacConfig

<!-- api: RLSacConfig -->
**Settings in the Inspector**

- **Normalize Observations** (`NormalizeObservations`, default `false`): Scale observations by their running mean and standard deviation (stored in the model).
- **Observation Clip** (`ObservationClip`, default `10`): Normalized observations are clipped to ± this.
- **Batch Size** (`BatchSize`, default `256`): Steps in each gradient step's batch.
- **Steps Per Update** (`StepsPerUpdate`, default `64`): New steps (all agents) between updates.
- **Gradient Steps** (`GradientSteps`, default `64`): Gradient steps in each update.
- **Gamma** (`Gamma`, default `0.99`): Discount.
- **Tau** (`Tau`, default `0.005`): How fast the target critics follow the critics (Polyak averaging, per gradient step).
- **Initial Alpha** (`InitialAlpha`, default `1`): The entropy temperature α at the start; it is then tuned toward the target entropy.
- **Use Target Entropy** (`UseTargetEntropy`, default `false`): Turns Target Entropy on; off leaves it unset.
- **Target Entropy** (`TargetEntropy`, default `0`): The policy entropy α is tuned toward.
- **Capacity** (`Capacity`, default `1000000`): Steps the replay buffer holds; the oldest are overwritten.
- **Warmup Steps** (`WarmupSteps`, default `1000`): Steps stored before the first update; the agents act with the untrained policy meanwhile.
- **Save Replay** (`SaveReplay`, default `false`): Save the replay buffer in checkpoints, so a resumed run continues exactly (large files). Off: a resumed run refills it, without a second warm-up.
- **Actor Optimizer** (`ActorOptimizer`): Trains the policy. Its learning rate is the live learning-rate knob.
- **Critic Optimizer** (`CriticOptimizer`): Trains the twin Q critics.
- **Temperature Optimizer** (`TemperatureOptimizer`): Tunes the entropy temperature α.
<!-- /api -->

## Optimizer

### RLOptimizerConfig

<!-- api: RLOptimizerConfig -->
**Functions you override**

- `CreateCore(DiagnosticList diagnostics) -> OptimizerConfig` (required): Builds the C# config from the settings. Each kind has one, made by the code generator.

**Functions you call**

- `ToCore(DiagnosticList diagnostics) -> OptimizerConfig`: The C# config with the Inspector's values. The algorithm checks them, not this call.
<!-- /api -->

### RLAdamConfig

The defaults below are the resource's own. An algorithm may start it differently: PPO and A2C use an **Epsilon** of 1e-5,
PPO adds a schedule to zero, A2C uses a learning rate of 0.0007, and SAC does not clip the gradient.

<!-- api: RLAdamConfig -->
**Settings in the Inspector**

- **Learning Rate** (`LearningRate`, default `0.0003`): Step size. Lower is slower but steadier; a schedule may decay it to 0.
- **Use Max Grad Norm** (`UseMaxGradNorm`, default `true`): Turns Max grad norm on; off leaves it unset.
- **Max Grad Norm** (`MaxGradNorm`, default `0.5`): Gradient clipping (global norm).
- **Beta1** (`Beta1`, default `0.9`): Decay of the gradient's running mean; below 1.
- **Beta2** (`Beta2`, default `0.999`): Decay of the squared gradient's running mean; below 1.
- **Epsilon** (`Epsilon`, default `1E-08`): Added to the square root of the second moment; keeps steps finite.
- **Learning Rate Schedule** (`LearningRateSchedule`): How Learning Rate changes over the run; empty keeps it constant.
<!-- /api -->

## Schedules

### RLSchedule

<!-- api: RLSchedule -->
**Functions you override**

- `ToCore(double start) -> Schedule` (required): The C# schedule for a setting that begins at `start`. Override it to make a schedule of your own.
<!-- /api -->

### RLLinearSchedule

<!-- api: RLLinearSchedule -->
**Settings in the Inspector**

- **End Factor** (`EndFactor`): The value at the last step, as a share of the start value. 0 falls to zero, 1 stays the same.
<!-- /api -->

## The complete example

<details>
<summary>The Academy that picks its algorithm</summary>

<!-- snippet: algorithms.whole_academy -->
```gdscript
## An Academy that picks its algorithm in code.
class_name TunedAcademy
extends RLAcademy


func _enter_tree() -> void:
	var ppo := RLPpoConfig.new()
	default_algorithm = ppo
	super()
```
<!-- /snippet -->

</details>

<details>
<summary>Every change on this page</summary>

<!-- snippet: algorithms.whole_choices -->
```gdscript
class_name AlgorithmChoices
extends RefCounted
## The algorithm changes of the guide, one per function.


static func use_a2c(behavior: RLBehavior) -> void:
	behavior.override_algorithm = true
	behavior.algorithm = RLA2cConfig.new()


static func use_sac(behavior: RLBehavior) -> void:
	var sac := RLSacConfig.new()
	sac.WarmupSteps = 2000
	behavior.override_algorithm = true
	behavior.algorithm = sac


static func learn_faster(ppo: Resource) -> void:
	ppo.Optimizer.LearningRate = 0.001


static func explore_more(ppo: RLPpoConfig) -> void:
	ppo.EntropyCoef = 0.01


static func plan_further_ahead(ppo: RLPpoConfig) -> void:
	ppo.Gamma = 0.999


static func learn_from_more_steps(ppo: RLPpoConfig) -> void:
	ppo.StepsPerUpdate = 4096
	ppo.BatchSize = 128


static func keep_the_learning_rate(ppo: Resource) -> void:
	ppo.Optimizer.LearningRateSchedule = null


static func explore_less_over_time(ppo: RLPpoConfig) -> void:
	var fade := RLLinearSchedule.new()
	fade.EndFactor = 0.1
	ppo.EntropyCoef = 0.02
	ppo.EntropyCoefSchedule = fade
```
<!-- /snippet -->

</details>

<details>
<summary>The settings of your own algorithm</summary>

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

</details>

<details>
<summary>Your own algorithm</summary>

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
<summary>Its two loss terms</summary>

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

---

**Next:** [Academy and training](academy-and-training.md) · [Networks and layers](networks-and-layers.md) ·
[The training loop and modules](training-loop-and-modules.md)
