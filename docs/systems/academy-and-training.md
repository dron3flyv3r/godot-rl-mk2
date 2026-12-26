# Academy and training

`RLAcademy` trains the agents in its scene and saves the result as a **model** (the trained part of the agent, in a file).

```text
Training (RLAcademy)               trains the agents in the scene
├── Arenas (RLArenaCopies)         makes many copies of your game
└── StopAtReward (RLStopAtReward)  ends training when the agent is good enough
```

That is a whole training scene: your game scene, copied under the academy, and a goal that ends training.

**On this page you will learn how to:**

- **Basic:** [make a training scene](#make-a-training-scene) · [copy your game](#copy-your-game) · [start a run](#start-a-run) · [stop training](#stop-training) · [resume a run](#resume-a-run) · [repeat a run](#repeat-a-run) · [test the agent while it trains](#test-the-agent-while-it-trains) · [act on training from a script](#act-on-training-from-a-script)
- **Advanced:** [write a stop rule](#write-a-stop-rule) · [combine stop conditions](#combine-stop-conditions) · [write a stop condition in C#](#write-a-stop-condition-in-c)
- **Fix a problem:** [nothing trains](#nothing-trains-and-the-run-waits) · [no algorithm](#behavior--trains-but-has-no-algorithm) · [the goal never stops the run](#the-reward-goal-never-stops-the-run) · [the same random place](#the-random-place-is-always-the-same) · [the game runs too fast](#the-game-runs-too-fast-when-i-play-it)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Make a training scene

Make a new scene next to your game, with an `RLAcademy` as its root:

```text
Training (RLAcademy)               Default Algorithm: RLPpoConfig
├── Arenas (RLArenaCopies)         Scene: coin_chase.tscn
├── StopAtReward (RLStopAtReward)  Reward: 1.3
└── Camera2D
```

The **Default Algorithm** is the method that turns rewards into a better agent. Start with `RLPpoConfig`; see
[Algorithms](algorithms.md). Your game scene stays as it is.

> [!NOTE]
> A training scene is only for training. Don't ship it, and don't put an academy in the scene you play.

Select the academy to see what it found: the Inspector has an **In this scene** box (agents, behaviors, whether **Check
scene** passed) and a **Modules** box (stop conditions and other nodes under it).

<details>
<summary><b>Read more:</b> what the academy does when the scene runs</summary>

It finds every agent below it and beside it, and groups them by [behavior](behaviors-and-models.md) (what all agents of one
kind share). Each behavior that is in **Train** mode gets its own training session, with its own model and charts. When a
session ends, its agents play the model it wrote.

Training runs in C#, so you need the .NET build of Godot. A game that only plays a finished model needs no academy.

</details>

## Copy your game

Add an `RLArenaCopies` under the academy and tell it what to copy:

<!-- snippet: academy_and_training.arenas -->
```gdscript
func coin_arenas() -> RLArenaCopies:
	var arenas := RLArenaCopies.new()
	arenas.name = "Arenas"
	arenas.scene = GAME
	arenas.copies = 16
	arenas.spacing = 450.0
	return arenas
```
<!-- /snippet -->

It fills the scene with a grid of copies, and all their agents learn as one. More copies let training learn faster.
Every behavior in your game scene trains. To train only some of them, list those in **Play Behaviors**; the others keep
playing as their **Mode** says.

Use `RLArenaCopies3D` for a 3D game.

The copies always train, whatever **Mode** the behavior has, so your game scene can stay in **Heuristic** or **Inference**.
Nothing places a camera for you: add one that shows the whole grid.

> [!WARNING]
> Make **Spacing** larger than your game, or the copies overlap and agents touch each other's things.

> [!NOTE]
> Name the nodes you make in code, as above. The run tells you which node stopped it, and `RL.rng_for()` uses the names.

## Start a run

Open the training scene and choose **Train** in the menu at the top right of the editor:

![The Train menu: Train, Train headless, Resume last run, Resume from checkpoint, Preview model, Check scene and Training scene](images/academy-and-training-train-menu.png)

**Train** opens a game window so you can watch. **Train headless** has no window and is faster. Run **Check scene** first:
it plays your scene for a moment with random actions and reports problems before you wait for a run. A scene with a
[camera sensor](sensors.md#train-with-a-camera) needs the window, so **Train headless** is greyed out for it.

- **Resume last run** and **Resume from checkpoint…** [go on with an earlier run](#resume-a-run).
- **Preview model** plays a model in this scene and writes nothing.
- **Training scene** picks which scene to train.

While a game runs, the entries are greyed out, and **Stop** next to the menu ends it. What the game prints shows in Godot's
**Output** panel.

Training also runs from a terminal:

```sh
godot --headless --fixed-fps 60 --path . res://scenes/train_coin_chase.tscn
```

`--fixed-fps 60` lets the game run as fast as the machine can. **F6** on a training scene trains it too.

<details>
<summary><b>Read more:</b> training on a build server or a fresh clone</summary>

A project the editor never opened needs its C# built and its files imported once:

```sh
godot --headless --path . --build-solutions --quit
```

```sh
godot --headless --path . --import
```

The game quits when training ends if **Quit When Done** allows it: **Headless** (the default) quits a run without a window,
**Always** quits any run, **Never** keeps it open. It only quits when the academy's scene is the main scene, as in the
command above.

</details>

Every run gets a folder of its own, under `user://runs` (**Runs Folder**):

```text
user://runs/20261222_134539/
├── checkpoints/          run_state.rlckpt, the state of the run as a whole
│   └── long_term/        a folder for each long-term checkpoint, named by the seconds trained
└── coin_chaser/          one folder per behavior
    ├── run.json          what was trained, with which settings, and how it ended
    ├── model.rlmodel     the latest model
    ├── best.rlmodel      the model with the highest mean reward so far
    ├── metrics.bin       the numbers of the charts
    └── checkpoints/      snapshots that training can go on from, the last 5
```

The **Runs** page of the **GodotRL** tab lists the runs and draws their charts. See
[Editor and debugging](editor-and-debugging.md), and [Behaviors and models](behaviors-and-models.md) to use a model in
your game.

**Project > Open User Data Folder** opens `user://`. A run ends as **Finished**, **Stopped** or **Failed**, or **Goal
reached** when a stop condition ended it. One that died without saying so shows as **Interrupted** after two minutes of
silence.

## Stop training

Training ends after **Total Steps** (one step is one decision of one agent). Behaviors that play in the same environment
[end together](matches-and-teams.md#train-several-roles). Raise it to train longer:

<!-- snippet: academy_and_training.total_steps -->
```gdscript
func train_longer(academy: RLAcademy) -> void:
	academy.total_steps = 2_000_000
```
<!-- /snippet -->

Add a stop condition under the academy to end the run as soon as the agent is good enough:

<!-- snippet: academy_and_training.reward_goal -->
```gdscript
func reward_goal() -> RLStopAtReward:
	var goal := RLStopAtReward.new()
	goal.name = "StopAtReward"
	goal.Reward = 1.3
	return goal
```
<!-- /snippet -->

`RLStopAtReward` ends the run when the average reward of the last **Progress Episodes** episodes (one episode is one
attempt) reaches **Reward**. `RLStopAfterTime` ends it after a number of **Minutes**. With several, the first one met wins.
The **Runs** page says which node ended a run and why: `stopped by StopAtReward: reached reward 1.31 (target 1.3)`.

For agents that play against each other, stop at a [rating](self-play.md#stop-when-it-is-good-enough) instead.

To stop by hand, press **Stop** next to the **Train** menu (not Godot's own stop button), or call:

<!-- snippet: academy_and_training.stop -->
```gdscript
func _on_stop_pressed() -> void:
	academy.stop_training()
```
<!-- /snippet -->

A stopped run keeps its model and a checkpoint, so you can resume it.

> [!NOTE]
> Every stop condition has **Enabled**, to switch it off without removing it, and **Behaviors**, to apply it to some
> behaviors only (none ticked means all).

## Resume a run

Choose **Resume last run** or **Resume from checkpoint…** in the **Train** menu. The run goes on in the same folder, with
its step count and its seed.

**Resume from checkpoint…** also lists each run's long-term checkpoints, with how long the run had trained. Pick one to go back to that
point: the button then says **Start New Run**, and the old run stays as it is. The **Models** card of a run has the same buttons.

Steps already trained count towards **Total Steps**. To train a finished run longer, raise **Total Steps** first, and switch
off a reward goal it has already met.

> [!WARNING]
> Keep the observations, actions, algorithm and network as they were. A checkpoint only fits the agent it came from.
> To teach a trained agent something new, [start a new run from its model](start-from-a-model.md).

<details>
<summary><b>Read more:</b> when checkpoints are written</summary>

A checkpoint is written every 10 minutes, and when a run ends or is stopped. The newest 5 are kept. Change the time in
**Checkpoint Every** on the academy, and how many in **Keep Checkpoints**; a time of 0 leaves only the one at the end.

Every 90 minutes of training, a run also saves a **long-term** checkpoint. It is never deleted, so you can go back to an earlier
point of the run. Change the time in **Long Term Every**; 0 saves none. [Going on from one](#resume-a-run) starts a new run, whose charts begin at that
point.

`model.rlmodel` is rewritten after every policy update, but a model is not enough to resume from.

A SAC run with **Save Replay** on writes its whole replay buffer into each checkpoint, which can be a large file. Raise
**Checkpoint Every** if that takes too long. Long-term checkpoints leave the buffer out; it fills up again.

</details>

## Repeat a run

Set the **Seed** to get the same run again:

<!-- snippet: academy_and_training.seed -->
```gdscript
func repeat_the_run(academy: RLAcademy) -> void:
	academy.seed = 7
```
<!-- /snippet -->

> [!NOTE]
> A run with workers also needs a fixed number of workers and copies. See
> [repeat a run with workers](multi-process.md#repeat-a-run-with-workers).

`-1`, the default, picks a new seed every time. The **Runs** page shows the seed each run used.

**Time Scale** makes the game run that many times faster. Each physics tick stays the same length, so the game behaves the
same. It counts only while something trains; otherwise the scene plays at normal speed:

<!-- snippet: academy_and_training.time_scale -->
```gdscript
func train_faster(academy: RLAcademy) -> void:
	academy.time_scale = 16.0
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> what a seed covers</summary>

The same seed gives the same model on the same machine, as long as your game is repeatable too. Take your random numbers
from `RL.rng_for(self)`, not from `randf()`. A time limit in an evaluation depends on the machine's speed, and so breaks
this.

Two runs with different seeds never learn in quite the same way. Try a few seeds before you decide that a changed setting
helped.

</details>

## Test the agent while it trains

Add an `RLEvaluation` under the academy:

<!-- snippet: academy_and_training.evaluation -->
```gdscript
func evaluation() -> RLEvaluation:
	var exam := RLEvaluation.new()
	exam.Every = 2
	exam.Episodes = 20
	return exam
```
<!-- /snippet -->

After every 2nd time the agent is improved (an update), it plays 20 episodes without any random trying. Their mean reward is then what
`RLStopAtReward` and `best.rlmodel` go by.
With [workers](multi-process.md), the episodes are split among them. The run shows the result as **Evaluation reward**, the chip
and the printed update line as `eval 1.26`.

> [!WARNING]
> An evaluation waits for its episodes to end. If your agent can play forever, set **Max Decisions** on the agent or **Max
> Episode Steps** on the evaluation.

<details>
<summary><b>Read more:</b> why evaluate?</summary>

While training, the agent tries random actions to find better ones, so the reward of training episodes is lower and noisier
than what the finished model does. An evaluation measures the model as it will play. It costs time, so don't run it after
every update.

An evaluation first waits for the training episodes that are running to end, so each one costs about two episodes of time.
A larger **Every** keeps that small. A **Time Limit** also ends the wait, but then the result depends on the machine's
speed.

The two rewards are measured differently, so check your reward goal again after adding an evaluation.

</details>

## Act on training from a script

Give the academy a script that extends `RLAcademy`, and connect its signals:

<!-- snippet: training.connect -->
```gdscript
func _ready() -> void:
	update_finished.connect(_checkpoint_after_update)
	training_finished.connect(_say_where_the_model_is)
```
<!-- /snippet -->

**Checkpoint Every** saves by the clock. To compare two runs at the same update, save by updates instead. First say how
often:

<!-- snippet: training.checkpoint_setting -->
```gdscript
@export var checkpoint_every_updates := 20
```
<!-- /snippet -->

Then ask after that many updates:

<!-- snippet: training.checkpoint_after_update -->
```gdscript
func _checkpoint_after_update(_behavior: RLBehavior, update: int, _reward: float) -> void:
	if update % checkpoint_every_updates == 0:
		request_checkpoint()
```
<!-- /snippet -->

> [!NOTE]
> A short run never reaches update 20. Set **Checkpoint Every Updates** to 2 in the Inspector to try it.

Say where the model went when a behavior is done:

<!-- snippet: training.say_where_the_model_is -->
```gdscript
func _say_where_the_model_is(behavior: RLBehavior, run_folder: String) -> void:
	print("%s trained. Its model is %s" % [behavior.get_display_name(), run_folder.path_join("model.rlmodel")])
```
<!-- /snippet -->

With **Print Progress** on, the academy also prints one line per update:

```text
"coin_chaser" update 49: 100,459 of 100,000 steps (100.0%), reward 1.436 over 100 episodes, 34,434 steps/s
```

You can change the speed while training, to watch for a while:

<!-- snippet: academy_and_training.watch -->
```gdscript
func _on_watch_toggled(watching: bool) -> void:
	academy.set_time_scale(1.0 if watching else 16.0)
```
<!-- /snippet -->

---

# Advanced

## Write a stop rule

Extend `RLStopRule`, and return why training should end, or `""` to go on:

<!-- snippet: training.success_goal -->
```gdscript
class_name SuccessGoal
extends RLStopRule
## Stops training once nearly every recent episode is a success.

@export_range(0.0, 1.0) var success_rate := 0.95
@export var min_episodes := 50


func _stop_reason(progress: RLTrainingProgress) -> String:
	if progress.episodes < min_episodes or progress.success_rate < success_rate:
		return ""
	return "%d%% of the last %d episodes were a success" % [roundi(progress.success_rate * 100.0), progress.episodes]
```
<!-- /snippet -->

Add an `RLStopByRule` under the academy and set its **Rule** to a new `SuccessGoal`. Training asks the rule after every
policy update and about once a second.

<details>
<summary><b>Read more:</b> variables in a rule</summary>

Each training session works on its own copy of the rule, so a variable you keep in it starts fresh. It is not saved in a
checkpoint: a resumed run starts it fresh too. The numbers in `progress` are restored.

</details>

## Combine stop conditions

Put conditions under an `RLStopWhenAll` to require all of them at once:

<!-- snippet: academy_and_training.both -->
```gdscript
func good_and_practised() -> RLStopWhenAll:
	var both := RLStopWhenAll.new()
	var practised := RLStopAfterTime.new()
	practised.Minutes = 5.0
	both.add_child(reward_goal())
	both.add_child(practised)
	return both
```
<!-- /snippet -->

This run ends once the reward goal is met and 5 minutes have passed. `RLStopWhenAny` needs only one of its children, which
is useful as one part of an `RLStopWhenAll`. Only the group's own **Behaviors** count, and a condition that is switched off
is left out of its group.

## Write a stop condition in C#

To add a stop condition, add two files: the condition, and the node that creates it. `RewardReached` and `RLStopAtReward`
are the smallest built-in pair. A condition answers with the reason to stop, or `null`:

<!-- snippet: academy_and_training.condition -->
```csharp
/// <summary>Met once enough of the recent episodes ended in success.</summary>
public sealed class CoinSuccessReached(float rate, int minEpisodes) : StopCondition
{
    public override string? Check(TrainingContext ctx) =>
        ctx.Episodes.Count >= minEpisodes && ctx.Episodes.Rate(EpisodeResult.Success) >= rate
            ? $"{ctx.Episodes.Rate(EpisodeResult.Success):P0} of the last {ctx.Episodes.Count} episodes were a success"
            : null;
}
```
<!-- /snippet -->

The node holds the settings:

<!-- snippet: academy_and_training.condition_node -->
```csharp
[GlobalClass]
public partial class CoinStopAtSuccess : RLStopCondition
{
    [Export] public float Rate { get; set; } = 0.95f;
    [Export] public int MinEpisodes { get; set; } = 50;

    protected internal override StopCondition? CreateCondition() => new CoinSuccessReached(Rate, MinEpisodes);
}
```
<!-- /snippet -->

`StopCondition` and `TrainingContext` are in `GodotRL.Training.Stopping` and `GodotRL.Training`. The node works like any
built-in one, also inside a group. To check your settings before a run, override `ConfigureCondition`.

For callbacks and other parts that hook into training, see [Training loop and modules](training-loop-and-modules.md).

---

# Fix a problem

## Nothing trains and the run waits

The warning `academy.no_training_agents` names the agents. No agent has a behavior in **Train** mode. With
`RLArenaCopies`, **Play Behaviors** must be empty or name the behaviors your game's agents use. Without it, set the
behavior's **Mode** to **Train**.

## `Behavior '…' trains but has no algorithm`

See [this fix on the algorithms page](algorithms.md#behavior-trains-but-has-no-algorithm).

## The reward goal never stops the run

There is no average until **Progress Episodes** episodes have ended (100 by default). With a
[curriculum](curriculum.md), only the last lesson counts unless **Any Lesson** is on. Check also that **Enabled** is on.

## The random place is always the same

Every call of `RL.rng_for()` starts the same numbers again. Make the generator once and keep it.

❌ **Wrong**

<!-- snippet: academy_and_training.spot_wrong -->
```gdscript
func random_spot() -> Vector2:
	var rng := RL.rng_for(self)
	return Vector2(rng.randf(), rng.randf()) * 400.0
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: academy_and_training.spot_right -->
```gdscript
@onready var rng := RL.rng_for(self)


func random_spot() -> Vector2:
	return Vector2(rng.randf(), rng.randf()) * 400.0
```
<!-- /snippet -->

## The game runs too fast when I play it

A behavior in the scene still trains, so the academy's **Time Scale** applies. Set the behavior's **Mode** to **Inference**
to play its model at normal speed.

---

# Reference

## RLAcademy

<!-- api: RLAcademy -->
**Settings in the Inspector**

- **Total Steps** (`total_steps`, default `1_000_000`): How many steps each behavior trains for. A step is one decision of one agent.
- **Time Scale** (`time_scale`, default `1.0`): How many times faster than real time the game runs while a behavior trains. Each physics tick stays the same length, so the game behaves the same. A scene in which nothing trains plays at normal speed.
- **Seed** (`seed`, default `-1`): The number all randomness of the run comes from, `RL.rng_for()` too. -1 picks a new one for every run; set the seed a run showed on the Runs page to repeat it. A resumed run keeps the seed it started with.
- **Default Algorithm** (`default_algorithm`): The algorithm every training behavior uses, unless the behavior or the arena copies override it: an `RLPpoConfig`, `RLA2cConfig` or `RLSacConfig`.
- **Runs Folder** (`runs_folder`, default `"user://runs"`): Where run folders are written.
- **Checkpoint Every** (`checkpoint_every`, default `10.0`): Saves a checkpoint this often, so a run can go on after a crash. 0 saves one only when the run ends.
- **Keep Checkpoints** (`keep_checkpoints`, default `5`): How many of the newest checkpoints a run keeps. Long-term ones do not count.
- **Long Term Every** (`long_term_every`, default `90.0`): Saves a checkpoint this often that is never deleted, so you can go back to an earlier point of the run. 0 saves none.
- **Progress Episodes** (`progress_episodes`, default `100`): How many recent episodes the mean reward is taken over: for `RLStopAtReward`, the best model and `update_finished`. There is no mean reward until that many episodes have ended.
- **Print Progress** (`print_progress`, default `true`): Print one line in the Output panel or terminal for every policy update.
- **Quit When Done** (`quit_when_done`, default `HEADLESS`): Whether the game quits when training ends (see QuitWhen).

**Functions you call**

- `stop_training()`: Ends training now. Each behavior writes its model and a checkpoint, so the run can be resumed.
- `request_checkpoint()`: Saves a checkpoint after each behavior's next policy update, to resume from if the game crashes later.
- `set_time_scale(scale: float)`: Changes `time_scale`. While a behavior trains, the game changes speed at once.

**Signals**

- `update_finished(behavior: RLBehavior, update: int, reward: float)`: A behavior finished policy update `update`. `reward` is the mean reward of its recent episodes.
- `training_finished(behavior: RLBehavior, run_folder: String)`: A behavior finished training. `run_folder` holds its `model.rlmodel`, checkpoints and charts.
- `lesson_changed(behavior: RLBehavior, lesson: int)`: A curriculum moved a behavior to lesson `lesson`, counted from 0.

**Enums**

- `QuitWhen`: When the game quits after training ended: NEVER, HEADLESS (only without a window) or ALWAYS. It quits only when the Academy is part of the main scene.
  - `NEVER`
  - `HEADLESS`
  - `ALWAYS`
<!-- /api -->

## RLArenaCopies

<!-- api: RLArenaCopies -->
**Settings in the Inspector**

- **Scene** (`scene`): Your game scene, the one to copy.
- **Copies** (`copies`, default `16`): How many copies to make. More give more experience per physics tick, and each tick costs more.
- **Spacing** (`spacing`, default `1000.0`): The distance between two neighboring copies, in both directions of the grid. Make it larger than your game, so the copies do not touch.
- **Play Behaviors** (`play_behaviors`): The behaviors of your game scene that train in the copies, whatever their Mode says. Empty: all of them. The game scene and the behavior files stay as they are.
- **Override Algorithm** (`override_algorithm`, default `false`): Train the copies with `algorithm` below, not with the behavior's or the Academy's.
- **Algorithm** (`algorithm`): The algorithm the copies train with while `override_algorithm` is on: an `RLPpoConfig`, `RLA2cConfig` or `RLSacConfig`.

**Properties**

- `training_behaviors`: The behaviors the agents in the copies train with, one per behavior that trains, made when the scene starts.

**Functions you call**

- `copy_at(index: int) -> Node`: The root node of copy `index` (named Arena&lt;index>), counted from 0. Null before the copies exist, or past the last.
- `training_behavior_of(play: RLBehavior) -> RLBehavior`: The training copy the agents of `play` share in the copies. Null before the scene starts, or when `play` does not train here.
- `trained_behaviors() -> Array[RLBehavior]`: The behaviors that train in the copies: `play_behaviors`, or every behavior in `scene` while the list is empty.
<!-- /api -->

## RLArenaCopies3D

The same for a 3D game: the grid lies on the floor, and **Spacing** starts at 100.

<details>
<summary>All members</summary>

<!-- api: RLArenaCopies3D -->
**Settings in the Inspector**

- **Scene** (`scene`): Your game scene, the one to copy.
- **Copies** (`copies`, default `16`): How many copies to make. More give more experience per physics tick, and each tick costs more.
- **Spacing** (`spacing`, default `100.0`): The distance between two neighboring copies, in both directions of the grid. Make it larger than your game, so the copies do not touch.
- **Play Behaviors** (`play_behaviors`): The behaviors of your game scene that train in the copies, whatever their Mode says. Empty: all of them. The game scene and the behavior files stay as they are.
- **Override Algorithm** (`override_algorithm`, default `false`): Train the copies with `algorithm` below, not with the behavior's or the Academy's.
- **Algorithm** (`algorithm`): The algorithm the copies train with while `override_algorithm` is on: an `RLPpoConfig`, `RLA2cConfig` or `RLSacConfig`.

**Properties**

- `training_behaviors`: The behaviors the agents in the copies train with, one per behavior that trains, made when the scene starts.

**Functions you call**

- `copy_at(index: int) -> Node`: The root node of copy `index` (named Arena&lt;index>), counted from 0. Null before the copies exist, or past the last.
- `training_behavior_of(play: RLBehavior) -> RLBehavior`: The training copy the agents of `play` share in the copies. Null before the scene starts, or when `play` does not train here.
- `trained_behaviors() -> Array[RLBehavior]`: The behaviors that train in the copies: `play_behaviors`, or every behavior in `scene` while the list is empty.
<!-- /api -->

</details>

## Stop conditions

### RLStopCondition

The base of all stop conditions, so every one has these:

<!-- api: RLStopCondition -->
**Settings in the Inspector**

- **Enabled** (`Enabled`, default `true`): Untick to keep the node in the scene without using it, for example to train past a goal.

**Functions you override**

- `ConfigureCondition(RunSetup setup)`: Check your settings here before a run, and report what cannot work in `setup.Diagnostics`.
- `CreateCondition() -> StopCondition?` (required): Return a new condition that says when to stop. Null when the settings are unusable.
<!-- /api -->

### RLStopAtReward

<!-- api: RLStopAtReward -->
**Settings in the Inspector**

- **Reward** (`Reward`, default `1`): Training ends once the mean reward is at least this.
- **Any Lesson** (`AnyLesson`, default `false`): With a curriculum, also stop in an earlier lesson. Off: only the last lesson counts.
<!-- /api -->

### RLStopAfterTime

<!-- api: RLStopAfterTime -->
**Settings in the Inspector**

- **Minutes** (`Minutes`, default `60`): Minutes of real time to train for at most, counting the time before a resume.
<!-- /api -->

### RLStopByRule

<!-- api: RLStopByRule -->
**Settings in the Inspector**

- **Rule** (`Rule`): Your rule: a resource whose script extends `RLStopRule`.
<!-- /api -->

### RLStopConditionGroup

The base of the two groups. Override this to combine conditions in your own way:

<!-- api: RLStopConditionGroup -->
**Functions you override**

- `Combine(StopCondition[] members) -> StopCondition` (required): Return one condition that combines the children's conditions, given in child order.
<!-- /api -->

### RLStopWhenAll and RLStopWhenAny

They have no settings of their own.

<!-- api: RLStopWhenAll RLStopWhenAny -->
Everything it has comes from `RLStopConditionGroup`.
<!-- /api -->

## RLStopRule

<!-- api: RLStopRule -->
**Functions you override**

- `_stop_reason(progress: RLTrainingProgress) -> String` (required): Return why training should end now ("collected every coin"), or "" to go on.
<!-- /api -->

## RLTrainingProgress

What `_stop_reason` gets:

<!-- api: RLTrainingProgress -->
**Properties**

- `behavior`: The name of the behavior being trained.
- `steps`: Steps trained so far.
- `total_steps`: The step budget (the Academy's Total Steps); 0 without one.
- `updates`: Policy updates so far.
- `elapsed_seconds`: Seconds of real time trained, counting the time before a resume.
- `has_reward`: False until the first progress reading; reward and `best_reward` are 0 until then.
- `reward`: The mean reward of the recent episodes (the Academy's Progress Episodes), or of the last evaluation.
- `best_reward`: The mean reward of the best model so far; 0 before one was kept.
- `from_evaluation`: True when `reward` came from an evaluation (`RLEvaluation`), not from training episodes.
- `episodes`: How many recent episodes are counted, at most the Academy's Progress Episodes.
- `success_rate`: Share of the recent episodes that ended with RL.EpisodeResult.SUCCESS.
- `lesson`: The curriculum's current lesson, from 0; -1 without a curriculum.
- `lesson_count`: How many lessons the curriculum has; 0 without one.
- `in_final_lesson`: True in the curriculum's last lesson, and always without a curriculum.
- `preflight`: True during a scene check (Check scene), which trains nothing.
<!-- /api -->

## RLEvaluation

It also has **Behaviors**, like the stop conditions.

<!-- api: RLEvaluation -->
**Settings in the Inspector**

- **Every** (`Every`, default `10`): How many policy updates lie between two evaluations.
- **Episodes** (`Episodes`, default `10`): How many episodes each evaluation plays, counted over all processes.
- **Max Episode Steps** (`MaxEpisodeSteps`): The most decisions an evaluation episode may take before it is cut off. 0: no cap. Set it when an agent can play forever, or the evaluation never finishes.
- **Time Limit** (`TimeLimit`): The most seconds of real time an evaluation may take. 0: no limit. A limit makes the result depend on the machine's speed, so the run does not repeat exactly.
<!-- /api -->

## RL

<!-- api: RL: rng_for -->
**Functions you call**

- `rng_for(node: Node) -> RandomNumberGenerator`: A random number generator for the node: in training it follows the Academy's Seed, so a run repeats. Without an Academy it is random. Call it once and keep what it returns: every call starts the same numbers again.
<!-- /api -->

## The complete example

<details>
<summary>The training scene in code</summary>

<!-- snippet: academy_and_training.whole_setup -->
```gdscript
class_name CoinTrainingSetup
extends Node
## Builds the training scene of the coin game in code: the same nodes you can add by hand.

const GAME := preload("res://tests/godot/guide/getting_started/coin_chase.tscn")
const PPO := preload("res://tests/godot/guide/training/coin_ppo.tres")


func build_training() -> RLAcademy:
	var academy := RLAcademy.new()
	academy.name = "Training"
	academy.default_algorithm = PPO
	academy.add_child(coin_arenas())
	academy.add_child(reward_goal())
	return academy


func coin_arenas() -> RLArenaCopies:
	var arenas := RLArenaCopies.new()
	arenas.name = "Arenas"
	arenas.scene = GAME
	arenas.copies = 16
	arenas.spacing = 450.0
	return arenas


func reward_goal() -> RLStopAtReward:
	var goal := RLStopAtReward.new()
	goal.name = "StopAtReward"
	goal.Reward = 1.3
	return goal


func good_and_practised() -> RLStopWhenAll:
	var both := RLStopWhenAll.new()
	var practised := RLStopAfterTime.new()
	practised.Minutes = 5.0
	both.add_child(reward_goal())
	both.add_child(practised)
	return both


func repeat_the_run(academy: RLAcademy) -> void:
	academy.seed = 7


func train_faster(academy: RLAcademy) -> void:
	academy.time_scale = 16.0


func train_longer(academy: RLAcademy) -> void:
	academy.total_steps = 2_000_000


func evaluation() -> RLEvaluation:
	var exam := RLEvaluation.new()
	exam.Every = 2
	exam.Episodes = 20
	return exam
```
<!-- /snippet -->

</details>

<details>
<summary>The script on the academy</summary>

<!-- snippet: training.whole_script -->
```gdscript
class_name CoinAcademy
extends RLAcademy

@export var checkpoint_every_updates := 20


func _ready() -> void:
	update_finished.connect(_checkpoint_after_update)
	training_finished.connect(_say_where_the_model_is)


func _checkpoint_after_update(_behavior: RLBehavior, update: int, _reward: float) -> void:
	if update % checkpoint_every_updates == 0:
		request_checkpoint()


func _say_where_the_model_is(behavior: RLBehavior, run_folder: String) -> void:
	print("%s trained. Its model is %s" % [behavior.get_display_name(), run_folder.path_join("model.rlmodel")])
```
<!-- /snippet -->

</details>

<details>
<summary>The buttons to stop or watch a run</summary>

<!-- snippet: academy_and_training.whole_panel -->
```gdscript
class_name CoinRunPanel
extends Node
## Buttons beside a training run: watch it at normal speed, or stop it. A child of the Academy's scene.

@export var academy: RLAcademy


func _on_stop_pressed() -> void:
	academy.stop_training()


func _on_watch_toggled(watching: bool) -> void:
	academy.set_time_scale(1.0 if watching else 16.0)
```
<!-- /snippet -->

</details>

---

**Next:** [Algorithms](algorithms.md) · [Curriculum](curriculum.md) · [Multi-process training](multi-process.md)
