# 8. Watching training

A run takes minutes or hours. You do not have to wait blind. GodotRL shows a run while it happens, keeps every run
afterwards, and lets you look inside one agent while the game plays.

Two things show it. The **GodotRL** tab at the top of the editor has three pages: **Runs**, **Models** and **Live**. The
**Agent** dock sits next to the Inspector and shows one agent. Most of what you see is a **metric**: a number that the
run records over time, drawn as a chart.

## What you'll build

You add one chart of your own to the coin chase, "Missed by": how far the player was from the coin when an episode
ended. Then you:

- Watch a run in the run bar chip and on the **Live** page, pause it, and stop it.
- Compare runs on the **Runs** page.
- Debug one agent in the **Agent** dock while the game plays: what it sees, what it is paid for, and what it does.

## Before you start

You need the coin chase from [Getting started](01-getting-started.md) and its training scene. The agent used here is the
chapter 1 agent with the extra metric of step 3. The screenshots show the `reach_target` sample in the GodotRL repository, not
the coin chase. The pages look the same for every game.

## Steps

### 1. Read the chip

While a run goes, a chip left of the **Train** menu shows the behavior, the speed and how far the run is:

![The run bar chip while training: the behavior, 3.1k sps (steps per second) and 3 percent (shown for a sample game)](images/08-chip-training.png)

Its text changes with the run:

- While training: the behavior, `4.2k sps · 41 %`, and `lesson 2/4` when a curriculum runs.
- **Paused · coin_chaser**: the game is paused.
- After the run: **Goal reached**, or **Finished · best 1.31**, or **Stopped**. The tooltip says the model was saved.
- After **Check scene**: **Scene check passed**, or **Scene check found 2 problems**.

![The chip while paused](images/08-chip-paused.png)

Click the chip to open the run on the **Runs** page. When nothing runs and nothing was checked, the chip is hidden.

### 2. Read the Live page

Open the **GodotRL** tab and choose **Live**. It follows the run that trains now. When nothing trains, it says "Nothing
is training." and offers a **Train** button. It also follows a game that nobody launched from the menu, such as a
training scene you started with F5 or F6.

![The Live page of a paused run: tiles, the episode reward chart, smaller charts, and the reward and algorithm figures (shown for a sample game)](images/08-live-paused.png)

From top to bottom:

- **The header** names the behavior and its state: **Training**, **Paused** or **Finished**. **Pause** freezes the game
  and becomes **Continue**. **Stop** ends the run and saves its model and a checkpoint. **Show in Runs** opens the run
  on the **Runs** page. The **Training now** list on the left lists every behavior that trains.
- **The tiles** show **Steps** (done of **Total Steps**), **Done** (the share), **Speed**, **Updates**, **Elapsed** and
  **Time left**. A paused run shows **Paused** instead of a speed.
- **Episode reward** is the big chart. It is the mean reward per episode, smoothed. It should rise. **Steps** or **Time**
  picks the horizontal axis. The **Smoothing** slider (0.60) trades a calm line for a quick one. Drag on a chart to zoom
  and double-click to reset. A dashed line marks each lesson change.
- **The small charts** show one metric each. The ones every run has:

| Chart | What it tells you |
| --- | --- |
| **Success rate**, **Failure rate** | The share of episodes that ended in success or in failure ([Rewards and episodes](05-rewards-and-episodes.md)). |
| **Length** | How many steps an episode lasts. For a game that is won by being quick, it falls as the agent learns. |
| **Buffer size** | How many steps the algorithm holds for its next update. |
| **Entropy** | How random the policy still is. It falls as the agent becomes sure. |
| **Explained variance** | How well the network predicts the reward still to come. 1 is perfect, 0 or less is a guess. It should rise. |
| **Policy loss**, **Value loss**, **Gradient norm** | The size of the two things the update improves, and of its learning step. Large jumps mean unstable training. |

- **The right column** gives **Reward** (**Mean reward**, **Best reward** and where it came from, **Episodes**),
  **Algorithm** (the settings in force, for example `Learning rate 0.0003 → 0`), **Curriculum** when there is one, and
  **Diagnostics**: the warnings the run raised.

A healthy run shows a rising **Episode reward** and **Success rate**, and a **Failure rate** that falls. When the reward
stays flat for a long time, see [Troubleshooting](11-troubleshooting.md).

### 3. Add a chart of your own

The charts above are the same for every game. To watch something only your game knows, record it. A **game metric** is
a number your agent records, once per episode or at any step. In the coin chase, the interesting number is how far the
player was from the coin when an episode ended: 0 means it was picked up.

Declare the metric once as a typed key, like an observation key:

<!-- snippet: watching_training.metric -->
```gdscript
static var MISSED_BY := RLMetric.game(&"missed_by")
```
<!-- /snippet -->

Record it when an episode ends. The agent has a function that runs then, `_on_episode_ended`:

<!-- snippet: watching_training.record -->
```gdscript
func _on_episode_ended(_summary: RLEpisodeSummary) -> void:
	record(MISSED_BY, player.position.distance_to(coin.position) / FIELD_SIZE)
```
<!-- /snippet -->

The agent extends the chapter 1 `CoinAgent` here, so only the new lines show. `RLMetric.game(&"missed_by")` makes a
chart called **Missed by** under the name `game/missed_by`. By default it shows the mean of the numbers recorded.
`RLMetric.game` also takes a format (`NUMBER`, `PERCENT`, `DURATION` or `COUNT`), a way to combine numbers (`MEAN`,
`SUM`, `LAST`, `MIN` or `MAX`) and a label.

Select the agent: the **What the agents send** box in the Inspector now lists `metrics: game/missed_by`. Train the scene.
The **Live** and **Runs** pages draw a **Missed by** chart next to the others, and it falls as the player learns to
reach the coin.

### 4. Compare runs on the Runs page

The **Runs** page keeps every run that is in the **Runs Folder**. Its list groups the runs by scene and behavior, and
shows each run's start, its steps and how it ended. Each run has a colour square. Click a square to show or hide the
run's line in the charts, so you can lay two runs over each other. **Filter runs…** narrows the list.

![The Runs page: the list of runs, the charts of the chosen run, and its details with Export, Use Model and Resume (shown for a sample game)](images/08-runs-page.png)

The right column describes the chosen run: its **Steps**, **Duration**, **Final reward**, **Best reward** and where it
was reached, **Episodes**, the **Algorithm** with the settings that were used, the **Network** (`50 → 64 → 64 → 5`: its
size from the observations to the actions), the **Seed** the run used (also when the Academy picked it), its models, its
checkpoints and where the model is used.
Hover over a chart to read its values.

Its buttons:

- **Export…** copies a model into your project ([Shipping a model](10-shipping-a-model.md)).
- **Use Model…** does the same and sets a behavior to play it.
- **Resume** continues the run from its checkpoint. It needs a checkpoint and no other game running.
- The **…** menu has **Show in file manager** and **Delete run…**.

The **Models** page lists the models of your project and of your runs. [Shipping a model](10-shipping-a-model.md)
covers it.

### 5. Debug one agent in the Agent dock

When a run does not learn, the cause is often in one agent: it cannot see what it needs, it is paid for the wrong thing,
or it cannot do what you think. The **Agent** dock shows one agent while the game plays. Its tab sits in the dock on
the right, with **Inspector** and **Groups**.

1. Play the scene: F6 for the open scene, or F5 for the main scene. A training scene works too.
2. Click the **Agent** tab. Choose an agent in the drop-down at the top, or select its node in the scene tree. While the
   game plays, the **Remote** tree works as well. The button next to the drop-down refreshes the list.

![The Agent dock: the picker, Episode, Reward, Observations, Actions and the control buttons (shown for a sample game)](images/08-agent-dock.png)

From top to bottom, the dock shows:

- **The agent's mode and behavior**, and its lesson when there is a curriculum.
- **Episode**: the episode number `#`, the **Step** out of **Max Steps** (`19 / 60`) and the **Time**.
- **Reward**: a row for each reward source, with the reward of the last step and of the episode, a **Total**, and a graph
  of the reward per step. The toggle at the end of a row pauses the game after a step that the source paid.
- **Observations**: each value as a number and a bar over its declared range. A value outside the range turns the warning
  colour, and a note says which: the policy sees it cut off at the range.
- **Actions**: what the agent chose. A choice with forbidden options reads `UP (LEFT masked)`, and a forbidden option
  that was taken is marked.

Below that, the buttons steer the game:

| Button | What it does |
| --- | --- |
| **Continue** | Runs a paused game on. |
| **Step once** | Runs one physics tick and pauses again. |
| **End episode** | Ends this agent's episode at its next step. |

A source gets a row after it pays for the first time. Two recipes:

- **"What is the agent paid for, step by step?"** Turn on the pause toggle of the `closer` row. The game pauses after
  each step in which the player moved toward or away from the coin. Press **Step once** to go one tick at a time, and
  watch the numbers in **Reward** and **Actions**. Turn the toggle off and press **Continue** to run on.
- **"Does the agent see what I think it sees?"** Set the behavior to Heuristic and move the player with the arrow keys.
  `to_coin.x` and `to_coin.y` should follow the coin, and stay inside their bars. After the first pickup, a
  `coin` row joins the list.

The dock works for any game the editor plays or launches: your game with a trained model, a heuristic game, or a run.

## What you see

- The chip, **Live** and **Runs** show the same run in three sizes. Stop on the **Live** page ends it and saves it.
- A **Missed by** chart appears for every game metric your agents record, in a run's charts.
- The **Agent** dock shows the observations, rewards and actions of the agent you picked, and **Step once** moves the
  game one tick.

## Next

- [Training on more cores](09-training-on-more-cores.md): the **Workers** section of the **Live** page.
- [Shipping a model](10-shipping-a-model.md): export a model from the **Runs** page.
- [Curriculum](07-curriculum.md): the dashed lines on the charts are lesson changes.
- [Troubleshooting](11-troubleshooting.md): what a flat or noisy chart means.
