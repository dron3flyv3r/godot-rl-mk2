# 6. Training

Training is the part where the agents play your game many times and slowly get better at it. In GodotRL, one node
runs it: the **RLAcademy**. This chapter covers what the Academy does, which learning method (the *algorithm*) it
uses, the settings that steer it, and how to start, check and stop a run.

An **algorithm** is the recipe that turns what the agents did into a better policy. A **policy** is the part of an
agent that picks its actions. A **hyperparameter** is a setting of the recipe, such as how fast to learn. You set them
in the Inspector. You never write the recipe yourself.

## What you'll build

You tune the coin chase from [Getting started](01-getting-started.md) without changing the game:

- A training scene with its own settings file for the algorithm, and a variant that trains with another algorithm.
- A short script on the Academy that saves a checkpoint every few updates and prints where the model went.
- A run that you start from the **Train** menu, check first, stop, resume, and start again from a terminal.

## Before you start

You need the coin chase from chapter 1: `coin_chase.tscn`, `coin_chaser.tres` and a training scene with an
**RLAcademy** root and an **RLArenaCopies** node. This chapter changes the training scene only.

## Steps

### 1. Know what the Academy does

The Academy is the root node of a training scene. When the scene runs, it finds every agent, groups the agents by
behavior, trains one policy per behavior, writes a run folder, and stops when the budget or the goal is reached. A
training scene needs one Academy. It does not belong in the game scene that you ship.

Its settings, as the Inspector shows them:

| Inspector label | Default | What it does |
| --- | --- | --- |
| **Total Steps** | 1000000 | The training budget, in agent steps. A step is one decision of one agent. |
| **Time Scale** | 1 | How much faster than real time the game runs while the Academy is in the scene. 1 to 100. |
| **Seed** | -1 | -1 picks a new random seed for every run. Any other number gives the same run on the same machine every time. |
| **Default Algorithm** | empty | The algorithm every behavior trains with, unless it names its own (step 2). |
| **Runs Folder** | `user://runs` | Where run folders are written (step 7). |
| **Progress Episodes** | 100 | How many recent episodes the mean reward, the best model and **RLStopAtReward** are measured over. 1 to 10000. |
| **Print Progress** | on | Prints one line per update. |
| **Quit When Done** | Headless | **Never**, **Headless** or **Always**: whether the game quits when training ends. It quits only when the Academy's scene is the main scene (step 5). |

![The Inspector of an RLAcademy: Total Steps, Time Scale, Seed, Default Algorithm, Runs Folder](images/01-inspector-academy.png)

Every run writes the seed it used in its run folder, and the **Runs** page shows it. To repeat a run, put that number in
**Seed**. Two runs with different seeds never learn in quite the same way, so train with a few seeds before you decide that
a changed setting helped.

The **mean reward** is the average reward the agents earned per episode ([episodes](05-rewards-and-episodes.md)).

Under the settings, the Inspector shows what the scene holds and whether it passed a check:

![The Academy's Inspector below its settings: the Modules box with RLStopAtReward covering all behaviors, and the In this scene box with 16 agents, 1 behavior and Scene check passed (shown for a sample scene)](images/06-academy-in-this-scene.png)

**Time Scale** speeds up every scene that has an Academy, also when you only play it. Keep the Academy in training
scenes and out of the scenes you play.

#### Copies of the game

One game trains slowly. A training scene therefore holds an **RLArenaCopies** under the Academy (**RLArenaCopies3D** for
a 3D game). When the scene runs, it fills itself with copies of your game scene, named `Arena0`, `Arena1` and so on,
on a grid. Every agent in the copies that plays the **Play Behavior** trains with one shared training copy of that
behavior, in **Train** mode and under the same name. Your game scene and its behavior file stay as they are.

| Inspector label | Default | What it does |
| --- | --- | --- |
| **Scene** | empty | The game scene to copy. |
| **Copies** | 16 | How many copies, 1 to 256. More copies give more experience per tick, and each tick costs more. |
| **Spacing** | 1000 in 2D, 100 in 3D | The distance between two neighboring copies, along both axes of the grid. Make it larger than your game, so the copies do not touch. |
| **Play Behavior** | empty | The behavior the game scene's agents use. Its training copy replaces it in every copy. |
| **Override Algorithm**, **Algorithm** | off, empty | Train the copies with this algorithm (step 2). |

Nothing places a camera for the grid. Add a **Camera2D** (or **Camera3D**) that shows every copy, as in
[Getting started](01-getting-started.md#5-make-the-training-scene).

#### Stop conditions

Training runs until **Total Steps**. To stop it sooner, add a stop condition node as a child of the Academy
(**Add Child Node**, then type `RLStop`):

| Node | Inspector labels | Stops training when |
| --- | --- | --- |
| **RLStopAtReward** | **Reward**, **Any Lesson** | The mean reward of the last **Progress Episodes** episodes reaches **Reward**. With a curriculum ([chapter 7](07-curriculum.md)), only the last lesson counts, unless **Any Lesson** is on. |
| **RLStopAfterTime** | **Minutes** | The run has trained for this many minutes. |
| **RLStopWhenAll** | | Every stop condition among its children is met at the same time. |
| **RLStopWhenAny** | | Any stop condition among its children is met. Put one inside an **RLStopWhenAll** for an "either" part. |
| **RLStopByRule** | **Rule** | Your own rule says so (below). |

![The Inspector of an RLStopAtReward: Reward 1.3, Any Lesson off, Enabled on, and Behaviors with none ticked, so it covers all behaviors (shown for a sample scene)](images/06-stop-at-reward.png)

With several stop conditions under the Academy, the first one met ends the run. Each one also has **Enabled**, on by
default: untick it to keep the node in the scene without using it, for example to train one run past the goal. A
stop condition inside a group that is off is left out of the group. Each one has **Behaviors** too: empty means every
behavior, otherwise only the behaviors you tick. The **Runs** page shows which node stopped a run and why,
for example `stopped by StopAtReward: reached reward 1.31 (target 1.3)`.

For a rule of your own, write a script that extends **RLStopRule**, and set it as the **Rule** of an **RLStopByRule**
(**Rule**, then **New** and your class). Training calls `_stop_reason` after every update. Return why training should
stop, or `""` to go on. The `progress` it gets holds the run's `steps`, `updates`, `elapsed_seconds`, `reward`,
`episodes`, `success_rate`, `lesson` and more. This rule stops once nearly every recent episode is a success:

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

### 2. Choose the algorithm

Set **Default Algorithm** on the Academy: click the box, choose **New RLPpoConfig**, and click the new resource to open
its settings. Save it as a file (the resource menu, **Save As**) so that several scenes can share it. The example
scene uses a saved `coin_ppo.tres` with **Steps Per Update** set to 1024.

A behavior can train with another algorithm than the default. In the Inspector of a behavior file such as
`coin_chaser.tres`, tick **Override Algorithm** and set **Algorithm**. The **Algorithm** row is greyed and reads
`<Academy default: PPO>` while the override is off:

![The Inspector of a behavior: Behavior Name, Mode, Model, Deterministic, Decision Period, Repeat Actions, Override Algorithm and Algorithm (shown for a sample behavior)](images/06-behavior-override.png)

When a training scene uses **RLArenaCopies**, the copies train with one shared copy of the play behavior. The first of
these that names an algorithm wins:

1. **Override Algorithm** and **Algorithm** on the **RLArenaCopies** node.
2. **Override Algorithm** and **Algorithm** on the play behavior file.
3. **Default Algorithm** on the Academy.

The example `train_coin_chase_a2c.tscn` sets the override on its `Arenas` node and leaves everything else as it was.
**Check scene** (step 5) names the algorithm that won: `coin_chaser: A2C, 2 observations, 1 action branch (5)`.

If no algorithm is set anywhere, the Inspector says: "No algorithm to train with: set the Default Algorithm or override
it on the behavior."

**PPO** (Proximal Policy Optimization) is the default and the one to start with. It collects a batch of steps from all
agents, learns from the batch several times, and limits how far one update may change the policy. It handles choices
and ranges, forgives odd settings, and works for most games.

**A2C** (Advantage Actor-Critic) learns from each batch once and then throws it away. Each update is small and cheap,
so it suits small tasks with many agents. It is less steady than PPO, and its learning rate matters more. Try it when
PPO's updates feel too slow for your game.

**SAC** (Soft Actor-Critic) keeps past experience in a *replay buffer* and learns from random samples of it many times.
It usually needs fewer game steps than PPO, but each update costs more computing. It trains **ranges only**: an agent
with a choice or an on/off action cannot use it. Pick it when your game is slow to play and your agent steers with
ranges, such as a throttle or a joystick.

SAC on the coin game does not start, because `move` is a choice. The scene check fails and says why:

```text
failed: the trainer could not be built: actions.move: SAC cannot train discrete actions. [algorithm.unsupported_actions]
```

Give the coin game PPO or A2C. [Troubleshooting](11-troubleshooting.md#training) lists this and the other messages of a
run that cannot start.

### 3. Tune the main numbers

Open the **RLPpoConfig** resource. Its settings come in groups. The defaults work for most games. Change one setting at
a time, train again and compare the charts ([Watching training](08-watching-training.md)).

**Rollout** is how the agents gather experience for one update.

| Inspector label | Default | What it does |
| --- | --- | --- |
| **Steps Per Update** | 2048 | How many steps all the agents together collect before one learning update. With 16 copies, 2048 steps are 128 per agent. A smaller number updates more often, from less data each time. |
| **Step Floor** | Auto | The fewest steps every agent gives one update: **Auto**, **Off** or **Fixed** (below). |
| **Min Steps Per Agent** | 64 | The floor of a **Fixed** step floor. Shown only when **Step Floor** is **Fixed**. |
| **Batch Size** | 64 | How many steps one small learning pass reads. |
| **Epochs** | 10 | How many times one update reads the same collected steps. More squeezes more out of the data, but can fit it too tightly. |

**Loss** is what the update tries to improve.

| Inspector label | Default | What it does |
| --- | --- | --- |
| **Gamma** | 0.99 | How much later rewards count. Near 1, the agent plans far ahead. Lower, it chases rewards that come soon. |
| **Lambda** | 0.95 | How far back a reward is credited to the actions that led to it. Leave it unless the reward comes long after the action. |
| **Clip Range** | 0.2 | How far one update may move the policy. A smaller number is slower and safer. |
| **Value Coef** | 0.5 | The weight of learning to predict the reward still to come, next to learning to act. Leave it. |
| **Entropy Coef** | 0 | A bonus for staying random. A little (0.01) keeps an agent trying new things when it settles on one behavior too early. |

**Optional > Use Target Kl** ends an update early when the policy changes too fast. **Memory > Sequence Length** is
used only by networks with memory.

Two settings sit above the groups. **Normalize Observations** (on) rescales each observation by what it has seen so
far, and the model remembers the scaling. **Observation Clip** (10) caps the rescaled values.

**The step floor.** One agent's steps run in a line, and a very short line teaches little: its end is judged by a guess of
the reward still to come, not by real rewards. With few agents this never matters, because each gives many steps. With
many agents each would give only a few, so PPO and A2C also ask for a minimum per agent, the **step floor**:

- **Auto** (the default) takes the algorithm's own floor. For PPO it is `ceil(3 / (1 − Gamma × Lambda))`, kept between
  8 and 256: 51 steps at the defaults, about three times how far one advantage looks ahead. A2C's is 5.
- **Off** has no floor: **Steps Per Update** is always the size of an update.
- **Fixed** uses **Min Steps Per Agent**.

An update uses the larger of **Steps Per Update** and the number of agents times the floor. At the defaults that is 2,048
steps up to 40 agents (2,048 ÷ 51); 96 agents give 4,896. The **Setup** card of a run's **Overview** tab shows it: **Steps
per update** is your number, **Steps per agent** is what each agent gave (`85 · floor 51 (auto)`), and **Used per update**
appears only while the floor made the update bigger, with a note that says how. To keep your own number, raise **Steps Per
Update**, use fewer copies, or set **Step Floor** to **Off** or **Fixed**. SAC has no floor. The same note is the
`training.floor_raises_update` message of [Troubleshooting](11-troubleshooting.md#training), and
[Training on more cores](09-training-on-more-cores.md#the-step-floor) shows what the floor does to the layouts it can pick.

On the coin chase, 1024 steps per update reached the reward goal in about 9,000 steps. The 2048 of chapter 1 needed
about 12,000. Your game will differ.

A2C has fewer settings. Its **Steps Per Update** is 80, it learns once per batch, and its **Lambda** is 1, so a reward
is credited to every action before it. It adds **Normalize Advantages** (off). SAC has **Batch Size** 256, **Steps Per
Update** 64, **Gradient Steps** 64 (learning passes per update), **Tau** 0.005 (how slowly its target networks follow),
**Initial Alpha** 1 (the starting amount of randomness, which SAC tunes by itself), and a **Replay** group with
**Capacity** (1,000,000), **Warmup Steps** (1000 random steps before it learns) and **Save Replay**.

### 4. Set the optimizer

The **Optimizer** group is how the network learns from an update. The only kind today is **RLAdamConfig**. Click its
row to open its settings:

| Inspector label | Default (PPO) | What it does |
| --- | --- | --- |
| **Learning Rate** | 0.0003 | How big each learning step is. Too high and training swings or breaks. Too low and it crawls. |
| **Use Max Grad Norm**, **Max Grad Norm** | on, 0.5 | Caps the size of one learning step, so a single odd batch cannot wreck the policy. |
| **Beta 1**, **Beta 2**, **Epsilon** | 0.9, 0.999, 0.00001 | Adam's inner workings. Leave them. |
| **Learning Rate Schedule** | **RLLinearSchedule**, **End Factor** 0 | Lowers the learning rate in a straight line, down to **End Factor** times its value at **Total Steps**. Empty keeps it constant. |

![The Optimizer group of an RLPpoConfig: the RLAdamConfig row is open and shows its settings, and the Learning Rate Schedule row is open inside it (shown for a sample scene)](images/06-algorithm-inspector.png)

The **Setup** card shows the rate as `0.0003 → 0`. A schedule runs over **Total Steps**, so a run that stops early at its
reward goal ends with the rate not fully lowered. PPO's **Clip Range Schedule** and **Entropy Coef Schedule** work the
same way. A2C's learning rate is 0.0007 with no schedule. SAC trains with three optimizers (**Actor Optimizer**,
**Critic Optimizer**, **Temperature Optimizer**), each 0.0003.

### 5. Start, check and stop a run

Open the training scene and use the **Train** menu at the top right of the editor:

![The Train menu: Train, Train headless, Resume, Preview model, Check scene and Training scene](images/01-train-menu.png)

| Entry | What it does |
| --- | --- |
| **Train** | Trains this scene in a game window, in a process of its own. The play button next to the menu does the same. |
| **Train headless** | The same without a window. The fastest. |
| **Resume last run** | Continues the newest run of this scene from its checkpoint. It shows the run and its update. |
| **Resume from checkpoint…** | Lets you pick a run to continue. |
| **Preview model** | Plays a model in this scene. Nothing is written. |
| **Check scene** | Runs the scene for a moment with random actions, writes nothing, and reports what it found. |
| **Training scene** | Picks another scene to train: the open scene, or one of the project's scenes with an Academy. |

While a game runs, the entries are greyed out and a **Stop** button ends the run. Stop saves the model and a checkpoint,
so you can resume the run.

**Check scene** is the habit to keep. It catches a missing algorithm, an action the algorithm cannot train, and agents
that report nothing, before you wait for a run that cannot learn. A good scene shows green ticks:

![A passed scene check: the agents, the behavior with its algorithm, observations and actions, and the ticks that ran (shown for a sample scene)](images/01-check-scene.png)

A problem shows `From:` (where it comes from), `Fix:` and a button that selects the agent or node. The dialog has
**Close** and **Train**, or **Train anyway** when it found problems.

Training also runs from a terminal, with no editor. On a project the editor has never opened (a fresh clone, a build
server), run two commands first, in your project folder. Build the C# once, and again after every C# change:

```sh
godot --headless --path . --build-solutions --quit
```

Import once, so Godot knows your classes (`class_name` scripts such as your agent):

```sh
godot --headless --path . --import
```

Then start the training, with your own scene's path:

```sh
godot --headless --fixed-fps 60 --path . res://scenes/train_coin_chase.tscn
```

Use the .NET build of Godot. `--fixed-fps 60` makes the game step as fast as it can instead of waiting for the clock.
When the run ends, the game quits, because the Academy's scene is the main scene and **Quit When Done** is **Headless**.
F5 and F6 on a training scene also train it, in the editor's own game.

### 6. Act on training from a script

The Academy sends two signals you can connect to. `update_finished(behavior, update, reward)` comes after every
update. `training_finished(behavior, run_folder)` comes when a behavior's run ends. `run_folder` is the folder that
holds its `model.rlmodel`. The Academy also has `request_checkpoint()`, `stop_training()` and `set_time_scale(scale)`.

A **checkpoint** is a snapshot of the training that can be resumed. GodotRL writes one when a run ends or is stopped,
and at no other time. A crash in the middle of a run loses the run, so a long run should ask for checkpoints of its
own. To do so, give the Academy a script. Make `coin_academy.gd`, extend **RLAcademy**, and give it a setting for how
often:

<!-- snippet: training.checkpoint_setting -->
```gdscript
@export var checkpoint_every_updates := 20
```
<!-- /snippet -->

Connect the signals when the node is ready:

<!-- snippet: training.connect -->
```gdscript
func _ready() -> void:
	update_finished.connect(_checkpoint_after_update)
	training_finished.connect(_say_where_the_model_is)
```
<!-- /snippet -->

Ask for a checkpoint after every 20th update:

<!-- snippet: training.checkpoint_after_update -->
```gdscript
func _checkpoint_after_update(_behavior: RLBehavior, update: int, _reward: float) -> void:
	if update % checkpoint_every_updates == 0:
		request_checkpoint()
```
<!-- /snippet -->

And print where the model went:

<!-- snippet: training.say_where_the_model_is -->
```gdscript
func _say_where_the_model_is(behavior: RLBehavior, run_folder: String) -> void:
	print("%s trained. Its model is %s" % [behavior.get_display_name(), run_folder.path_join("model.rlmodel")])
```
<!-- /snippet -->

The whole script:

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

Put the script on the Academy root node. **Checkpoint Every Updates** appears in the Inspector. A short run like the coin
chase never reaches update 20, so set it to 2 to try it.

### 7. Find the run

Every run writes a folder named for the time it started, under the **Runs Folder**. In a project, `user://` is the
project's user data folder. **Project > Open User Data Folder** opens it.

```text
user://runs/20261217_134539/
├── checkpoints/
│   └── run_state.rlckpt
└── coin_chaser/                one folder per behavior
    ├── run.json                what was trained, with which settings, and how it ended
    ├── model.rlmodel           the latest model, rewritten after every update
    ├── best.rlmodel            the model with the highest mean reward so far
    ├── metrics.bin             the numbers of every chart
    └── checkpoints/
        └── update_9.rlckpt     the last 5 checkpoints are kept
```

A run that uses a curriculum also holds a model per lesson ([Curriculum](07-curriculum.md)). The **Runs** page of the
**GodotRL** tab lists every run and opens its charts ([Watching training](08-watching-training.md)). To use a model in
your game, see [Shipping a model](10-shipping-a-model.md).

A run ends as **finished** (the budget or the goal was reached), **stopped** (you stopped it) or **failed**. A run that
still says **running** but has written nothing for two minutes is shown as interrupted.

## What you see

- With **Print Progress** on, one line per update, for example:
  `"coin_chaser" update 49: 100,459 of 100,000 steps (100.0%), reward 1.436 over 100 episodes, 34,434 steps/s`.
- The chip next to the **Train** menu shows the run, and the **Runs** page charts it.
- When the goal is reached, the run folder holds `model.rlmodel`, `best.rlmodel` and a checkpoint.
- **Resume last run** continues a stopped run in the same folder, with its step count going on and the seed it started with.

## Next

- [Curriculum](07-curriculum.md): teach a hard task in easy lessons first.
- [Watching training](08-watching-training.md): read the charts and debug an agent while it plays.
- [Training on more cores](09-training-on-more-cores.md): when your game is heavy, train with worker processes.
- [Shipping a model](10-shipping-a-model.md): put the trained model in your game.
- [The training loop](../research/05-training-loop.md) in the research guide: drive training from C# code instead of a
  scene.
