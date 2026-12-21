# 9. Training on more cores

Training collects experience by playing your game, and playing your game takes time. If your game is heavy, most of
a training run is spent waiting for the game. In this chapter you spread a run over the cores of your machine: you add
one node, let GodotRL measure how to use the cores, start the run, and read how every part of it is doing.

## What you'll build

You train the coin chase from [Getting started](01-getting-started.md) on more cores. The game scene is the coin chase
with one extra node, `GameLoad`, that does some work every physics tick. It stands in for a real game's physics and
scripts: the plain coin chase is so light that one process trains it in seconds and more cores cannot help.

For a game whose weight is real physics, see the `crate_push_3d` sample in the GodotRL repository: a pusher shoves a crate
onto a pad between 40 loose props, and its training scene runs on **Auto** workers with an evaluation and a stop reward.

```text
HeavyCoinChase (the coin chase)   Training (RLAcademy)
├── Field, Coin, Player           ├── Arenas (RLArenaCopies)
│   └── Agent (RLAgent2D)         ├── Camera (Camera2D)
└── GameLoad (Node)               ├── StopAtReward (RLStopAtReward)
                                  ├── MultiProcess (RLMultiProcess)
                                  ├── Evaluation (RLEvaluation)
                                  └── WorkerLog (Node)
```

The numbers in this chapter come from a machine with 28 cores, rounded. Yours will differ.

## Before you start

You need the coin chase and its training scene from [Getting started](01-getting-started.md), and the Academy and
**RLArenaCopies** from [Training](06-training.md). The charts and the **Runs** page are in
[Watching training](08-watching-training.md).

## Steps

### 1. Find out whether more cores help

A **process** is one running copy of Godot. A normal run is one process. A run with more cores uses a **learner**, the
process that learns and shows the game, and **workers**, headless processes that only run the game and send what happened
to the learner. The learner then improves the policy and sends it back. Each round of that is one **update**.

More cores help when the game itself is what takes the time: physics, scripts, many bodies. Every worker runs its own
copy of the game on its own core, so a heavy game runs several times at once. They do not help when:

- The game is light. One process already trains the plain coin chase to its goal in about 3 seconds, and measuring the
  best layout takes longer than that.
- The machine has few cores. The learner needs one, so a machine with four cores gains little.
- A sensor reads rendered pixels. Workers have no window, so the run stays in one process
  ([`multiprocess.needs_rendering`](12-troubleshooting.md#multiprocess)).

The example's game does extra work every tick:

<!-- snippet: more_cores.game_load -->
```gdscript
@export var work_per_tick := 12000

var _sink := 0.0


func _physics_process(_delta: float) -> void:
	for i in work_per_tick:
		_sink += sqrt(float(i))
```
<!-- /snippet -->

With 16 copies of this game, one process trains the example to its goal in about 25 seconds, at about 1,000 steps per
second. A step is what happens between two decisions of an agent.

**Check scene** tells you when to try more cores. It times its steps, and when most of each step is spent in the game
and cores sit idle, it adds an info line:

```text
100% of each step is spent in the game and 26 of 28 cores are idle; training with workers could be faster. [multiprocess.suggest_workers]
```

The check only advises. It never switches anything on, and it stays quiet when the scene already has the node of the
next step.

### 2. Add the RLMultiProcess node

1. Select the **Training** node (the Academy), and choose **Add Child Node**.
2. Pick **RLMultiProcess** and name it `MultiProcess`.

The node sits next to **StopAtReward**: it is one of the Academy's modules. Without it a run is one process, as before.
Its settings, as the Inspector shows them (the Inspector may cut the long labels):

![The Inspector of the RLMultiProcess node: Workers, Copies Per Worker, Sync, Restarts, Preview During Update and Allow Larger Updates, with the Layout block below (after a measured run)](images/09-inspector-workers.png)

| Inspector label | Default | What it does |
| --- | --- | --- |
| **Workers** | Auto | **Auto**: measuring picks how many workers (step 3). **Fixed**: you set the number. |
| **Worker Count** | 4 | The number of workers of a **Fixed** run. 1 or more. Shown only when **Workers** is **Fixed**. |
| **Copies Per Worker** | Auto | **Auto**: measuring picks how many copies of the game each worker runs. **Fixed**: you set it. Ignored without an **RLArenaCopies**. |
| **Copy Count** | 1 | The copies of each worker of a **Fixed** run. It replaces the **Copies** of the **RLArenaCopies** in the workers. Shown only when **Copies Per Worker** is **Fixed**. |
| **Sync** | empty | How the learner takes the workers' steps. Empty chooses for you: rounds that every worker finishes before the update (PPO, A2C), or a stream of steps (SAC). Step 7 uses it. |
| **Restarts** | 3 | How often a worker that stops is started again before it is given up (step 8). |
| **Preview During Update** | Keep Running | What the learner's window does while an update runs (step 5). |
| **Allow Larger Updates** | off | Lets **Auto** pick a layout that makes each update bigger than **Steps Per Update** (step 5). |

Under **Advanced**, **Transport** and **Launcher** say how the learner and the workers talk and how workers start. The
defaults use this machine only. Like every Academy module, the node also has a **Behaviors** list: empty means all
behaviors.

A run with workers trains one behavior. If the scene trains two or more, the run stops at once with
`multiprocess.several_behaviors`: train that scene in one process, without the node.

The **Layout** block under the settings says what the last measurement picked. Before any run it says "Auto workers × Auto
copies" and that **Auto** is measured by the first run. After a run it says what was measured, for example "16 workers × 2
copies. Measured today 17:36 · 13.5× one process." It forgets that layout when you change **Steps Per Update**, a
**Fixed** or **Off** step floor, **Allow Larger Updates** or the plugin version. It does not see every change: after you
change the agents, their sensors or their network, or the **Gamma** or **Lambda** behind an **Auto** step floor, it still
shows the old layout while the next run measures again.

The **WorkerLog** node of the example has a short script that prints a line when the node reports a worker. It is the
only code of this chapter:

<!-- snippet: more_cores.worker_log -->
```gdscript
@export var multi_process: RLMultiProcess


func _ready() -> void:
	multi_process.WorkerJoined.connect(func(id: int) -> void: print("worker %d is in" % id))
	multi_process.WorkerLost.connect(func(id: int, reason: String) -> void: print("worker %d was lost: %s" % [id, reason]))
```
<!-- /snippet -->

Its **Multi Process** property is the node to listen to: pick the `MultiProcess` node there in the Inspector.
`WorkerJoined` fires when a worker connects or is started again, and `WorkerLost` when one is lost, with the reason.
Step 8 shows when that happens. The script is optional: the node works without it.

### 3. Let Auto choose, or fix the layout

The **layout** is how many workers there are and how many copies of the game each runs. With **Workers** and **Copies Per
Worker** on **Auto**, GodotRL measures it. This is called **calibration**.

1. The first training run of the scene starts short trial runs: one worker with one copy, then more workers, then more
   copies, then fewer workers with more copies each. Each trial measures for about a second and reports its steps per second.
2. The layout with the most steps per second wins. The trials never go past one worker fewer than the machine has cores.
3. Training starts with that layout.

Before it measures a layout with several copies, GodotRL plays scripted actions in one copy and checks that the other
copies do not react. When copies affect each other, **Auto** never picks that layout. A healthy run says "Copies checked:
they do not affect each other." on the **Workers** tab of the run.

Calibration takes about 20 to 30 seconds on the 28-core machine. In the example, the first run took about 30 seconds in
all: about 25 for measuring and 5 to train. The **Layout** card of the **Workers** tab shows the trials while they run, and the last column says
how much faster than one process each layout is:

The result is kept in `user://godot_rl/layouts.json` for this scene on this machine, so the next run starts at once. In
the example the second run took about 8 seconds, at about 9,000 steps per second, against 1,000 for one process. The
layout is measured again when:

- the agents, their sensors or their network changed,
- the machine has another number of cores, or GodotRL is another version,
- **Steps Per Update**, the step floor or **Allow Larger Updates** changed (step 5), or
- you ask for it: turn on **Recalibrate** under the **Layout** block (it shows while a number is **Auto**), on the **Workers** tab, or in the **Train** menu
  (step 4). It measures again at the next run, and the switch goes back off.

Two runs of the same scene can pick different layouts when two layouts are close in speed. In the example one run chose
27 workers with 1 copy and another 16 workers with 2 copies. To repeat a run, fix the layout it measured (below).

To hold a number yourself, set **Workers** to **Fixed** and **Worker Count** to the number, and the same for copies. A
number you fix is held; calibration measures only the rest, and when you fix both it does not run at all. The **Workers**
tab then says "Fixed" instead of "Auto". Use a fixed layout when you want runs that repeat exactly (step 7), or when you
know your machine. The example with 4 workers of 4 copies took about 10 seconds. To keep the layout **Auto** chose, press
**Fix this layout** under the **Layout** block or on the **Workers** tab: it sets both numbers
to **Fixed** with that layout. **Undo** puts the earlier settings back.

### 4. Train with workers

With the node in the scene, **Train** and **Train headless** both use workers.

- **Train headless** runs the learner without a window. It is the fastest.
- **Train** opens a window for the learner. The game in the window is a **preview only**: its agents play with the newest
  policy, and nothing they do is trained. The steps that train come from the workers.

The **Train** menu has a **Workers** entry while the scene has the node. It picks the layout for the next launch only,
and the node keeps its own setting:

![The Train menu with its Workers submenu: Auto, One process, 2, 4 and 8 workers, 27 workers (cores minus 1), and Recalibrate before the next run](images/09-train-menu-workers.png)

- **Auto** uses the node's own layout. After a measured run its detail shows it, for example "16 × 2 · calibrated 17:36".
- **One process** trains as if the scene had no node. Use it to compare.
- **2 workers**, **4 workers**, **8 workers** and the last one, which is one less than the machine's cores (the menu says
  "cores − 1"): a fixed number of workers. **Copies Per Worker** still follows the node. The counts that do not fit the
  machine are left out.
- **Recalibrate before the next run** measures the layout again first.

From a terminal the command of [Training](06-training.md#5-start-check-and-stop-a-run) trains with workers too, because
the node is in the scene. The workers start themselves.

While a run goes, the chip next to the **Train** menu names the workers. It shows the trial while the layout is measured
("Calibrating · coin_chaser · 4 / 15"), then the speed and the workers:

![The run bar chip while training with workers: 6.1k sps, 5 percent, 16 workers](images/09-run-bar-chip.png)

It reads "5/6 workers" while one of six is out of the run.

**Check scene** runs in one process even with the node. It does not measure, so it stays quick.

### 5. Read the Workers tab

Open the **Runs** page and the run that trains. A run with workers has a **Workers** tab beside **Charts** and
**Overview**. It has three cards: **Layout**, **Steps per second by worker** (a stacked chart of how fast each worker
goes) and **Workers**, a table with a row for every worker. The tab shows while the run trains and its game reports workers.

![The Workers tab of a run that trains with 27 workers: the Layout card with Recalibrate and Fix this layout, the stacked Steps per second by worker chart, and the Workers table](images/09-workers-tab.png)

The **Layout** card and the **Workers** card hold:

- **The layout**: "16 workers × 2 copies · 32 agents". In the example, every copy of the game holds one agent. **Recalibrate** is the
  same switch as in the Inspector, for the next run. The run that goes now keeps its layout.
- **The origin**: "Auto · calibrated today 17:36 · synchronous". **Auto**, **Partly auto** (one number was fixed) or
  **Fixed**, when the layout was measured, and **synchronous** or **streaming** for the **Sync** setting.
- **The update line**, only while the learner updates: "Updating to v26 · 2 s".
- **The step floor note**, when it shows (below).
- **One row per worker**: its number, its copies, its state, its steps per second and its **Policy**. The policy is a
  version: it grows by one with every update, so `v26` means the worker plays the policy after 26 updates. **Restarts**
  counts how often the worker was started again. The states are **Starting**, **Collecting**, **Sent · waiting** (it
  finished its share and waits for the learner), **Waiting for v26** (the same, while the learner updates to that
  version), **Streaming**, **Evaluating** (step 6), **Restarting**, **Gave up** and
  **Stopped**. After eight rows it says "… 8 more".
- **The round**: "Round 10: 3 of 8 fragments in · learner idle" while workers send their shares (a **fragment** is one
  worker's share of a round). While the learner updates, the update line above replaces it.
- **Notes**: the copy check sentence of step 3, and what went wrong in a run that has trouble (step 8). **Show Output**
  appears with the trouble.

The workers wait for each other: a round ends when every worker has sent its share. A run is as fast as its slowest worker
and its learner.

#### The step floor

The **Setup** card of the **Overview** tab shows **Steps per update**, the budget of one update. PPO and A2C also want every agent to
give an update at least a few steps, because an agent's steps run in a line and a very short line teaches little. That
minimum is the **step floor**: 51 steps per agent for PPO in the example, shown as "Steps per agent: 51 · floor 51
(auto)". The algorithm's **Step Floor** setting is **Auto**, **Off** or **Fixed**
([Training](06-training.md#3-tune-the-main-numbers)).

Agents times the floor must fit in **Steps per update**. In the example that is 2,048 ÷ 51: at most 40 agents. More agents
make each update bigger than you set. When that happens the **Setup** card adds a row **Used per update** and a
note:

```text
96 agents × floor 51 = 4,896 steps per update, more than Steps per update (2,048). Raise Steps per update to make this your own number, or use fewer copies.
```

Calibration keeps to the budget, so **Auto** stops short of a layout that would break it, and the **Workers** section says
so: "Auto stopped at 16 × 2. More agents would make each update bigger than Steps per update: 2,048 ÷ floor 51 = 40
agents at most. 16 × 4 would run 1.1× faster." When you see this note:

- Raise **Steps per update** of the algorithm to make the update size your own number. A bigger update is slower to
  learn from, but it lets **Auto** use more agents.
- Or turn on **Allow Larger Updates** on the **RLMultiProcess** node. The button **Allow larger updates** next to the note
  selects the node for you. **Auto** then picks the fastest layout, and each update grows with it.
- Or use fewer copies, with **Copies Per Worker** or the **Copies** of the **RLArenaCopies**, so the update stays as set.

#### Preview During Update

While the learner updates, its game window has nothing new to show. **Preview During Update** says what the window does:

- **Keep Running** (the default): the preview goes on playing with the policy from before the update.
- **Pause**: the window freezes while the update runs, and the round line says "preview paused".

It does nothing without a window (**Train headless**).

### 6. Add an evaluation

Training episodes are played while the agent still explores, so their reward is a noisy picture of how good the policy is.
An **evaluation** plays a few episodes with the newest policy, frozen and without exploring, and records nothing. Their mean
reward becomes the run's progress: it picks the best model, and **StopAtReward** reads it. Add an **RLEvaluation** node
under the Academy and name it `Evaluation`:

| Inspector label | Default | In the example | What it does |
| --- | --- | --- | --- |
| **Every** | 10 updates | 5 | How many updates lie between two evaluations. |
| **Episodes** | 10 | 20 | How many episodes each evaluation plays, over all processes. |
| **Max Episode Steps** | 0 | 200 | Ends an episode that has lasted this many decisions. 0 is no cap. |
| **Time Limit** | 0 | 0 | The seconds one process may spend on its share. 0 is no limit. |

With workers the episodes are split among them, and the **Workers** section shows **Evaluating** while they play.

An evaluation costs time. It happens between two updates, but it first waits for the training episodes that are running
to end, and every worker waits for it. Each evaluation therefore costs about two episodes of time. A larger **Every**
keeps the cost down: in the `crate_push_3d` sample, evaluating every 10 updates took 35 to 40 percent of the run's time,
and every 20 updates keeps it small.

An evaluation waits for its episodes to end. An agent that can play forever, for example a policy that stands still with no
**Max Steps**, would stall it: set **Max Episode Steps** then. The coin chase ends every episode after 100 decisions, so
the cap never fires here. A **Time Limit** also ends the wait, but it makes the result depend on how fast the machine is
(step 7).

The evaluation's reward is measured another way than the training reward, so a goal can sit nearer or further away.
After the first evaluation the update line in the Output adds "eval 1.26" after the training reward, the **Reward**
the **Runs** page shows the **Evaluation reward** as a tile, the chip shows "eval 1.26", and the **Episode reward** chart
draws it as a dotted line beside the training reward.
In the example the training episodes showed about 1.45 while the evaluations stayed near 1.26 at best, so the example's
**StopAtReward** is 1.2 and not the 1.3 of chapter 1.

### 7. Get the same run again

A run with workers can repeat exactly. The same **Seed**, a **Fixed** layout and synchronous rounds give the same model,
byte for byte. In the example, two runs with **Seed** 1234 and 4 workers of 4 copies wrote identical `model.rlmodel`
files.

A run does not repeat when:

- **Workers** or **Copies Per Worker** is **Auto**, because another calibration can pick another layout. Press **Fix this
  layout** after one measured run (step 3).
- the evaluation has a **Time Limit**, because it ends at a time that depends on the machine.
- **Sync** is a stream (**RLStreamSteps**), because the order in which steps arrive decides the result.
- a worker was lost during the run (step 8). The run is marked not reproducible, and the **Workers** tab says so.

Synchronous rounds are what an empty **Sync** gives PPO and A2C. **RLSyncRollouts** with **Policy Lag** 1 lets the
workers collect the next round while the learner updates, so the two overlap; that still repeats.

### 8. When a worker stops

A worker can stop, for example when its process crashes or stops answering. The learner
notices, drops the steps that worker had not yet sent, and starts it again. The **Workers** section says:

```text
Worker 4 stopped answering and is restarting (1 of 3). Its steps from that round were dropped.
```

The run goes on with the other workers, marked not reproducible. After **Restarts** failed restarts the worker **gave
up**: its row says **Gave up**, and a note says:

```text
Worker 4 gave up after 3 restarts
Its last output is in the Output panel under "worker 4"; Show Output opens it. Training goes on with 15 workers.
```

When every worker has given up, the run stops and is marked as failed, but it still writes the model and a checkpoint
with what it learned so far.

A worker prints its lines through the learner, with the prefix `worker 4:`. In the editor they are in the **Output**
panel, and **Show Output** opens it. In a terminal they are in the same terminal. Read them for the error: a worker is the
same game as the one that trains, headless. The **WorkerLost** signal of step 2 gives the reason as a text.

Two more messages come from the workers. [`multiprocess.worker_refused`](12-troubleshooting.md#multiprocess) means a
worker runs other code than the learner: build the project again. `multiprocess.learner_lost` appears in a worker's own
output when the learner went away; a worker never trains alone.

## What you see

- The scene check suggests workers for the weighty game, and stays quiet when the scene has the node.
- The **MultiProcess** node's **Layout** block says what was measured, and **Recalibrate** measures again.
- The first run measures for about 25 seconds, and the next ones start at once.
- The run's **Workers** tab has the layout, a row for each worker, the round, and a note when the step
  floor held **Auto** back.
- The run with workers reaches the goal in a fraction of the time of one process. A fixed layout and a seed give the same
  model again.

## Next

- [Change the network](10-change-the-network.md): pick a bigger network, or write your own in GDScript.
- [Shipping a model](11-shipping-a-model.md): put the trained model in your game.
- [Troubleshooting](12-troubleshooting.md): every `multiprocess` and `evaluation` message and how to fix it.
- [Watching training](08-watching-training.md): the rest of the **Runs** page.
- [Multiple processes](../research/07-multiple-processes.md) in the research guide: how a run is split, modules on
  workers, your own sync strategy and worker launcher, and driving a learner and its workers from C#.
