# Rewards

A **reward** is a number that says how well things went: your agent learns to collect as much of it as it can.

<!-- snippet: rewards.first -->
```gdscript
static var GOAL := RLRewardSource.named(&"goal")

func _on_actions() -> void:
	player.velocity = act.move * SPEED
	player.move_and_slide()
	if touches_goal():
		add_reward(1.0, GOAL)
		end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [pay a reward](#pay-a-reward) · [let an area pay](#let-an-area-pay) · [make waiting cost](#make-waiting-cost) · [choose your rewards](#choose-your-rewards) · [see what was paid](#see-what-was-paid)
- **Advanced:** [read an episode's rewards](#read-an-episodes-rewards) · [chart a number from your game](#chart-a-number-from-your-game) · [how rewards add up](#how-rewards-add-up)
- **Fix a problem:** [a reward area pays nothing](#a-reward-area-pays-nothing) · [a reward is ignored](#a-reward-is-ignored) · [an episode starts with a reward for nothing](#an-episode-starts-with-a-reward-for-nothing) · [`total_of()` returns 0](#total_of-returns-0) · [my metric has no chart](#my-metric-has-no-chart)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Pay a reward

Name where the reward comes from once, then call `add_reward()` when it is earned:

<!-- snippet: rewards.first -->
```gdscript
static var GOAL := RLRewardSource.named(&"goal")

func _on_actions() -> void:
	player.velocity = act.move * SPEED
	player.move_and_slide()
	if touches_goal():
		add_reward(1.0, GOAL)
		end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

A positive number is a reward and a negative one is a penalty. The name is a **reward source**, and GodotRL adds up each
source on its own.

From any other script, call `RL.add_reward()` with the body that was touched:

<!-- snippet: rewards.from_outside -->
```gdscript
static var HURT := RLRewardSource.named(&"hurt")

func _on_body_entered(body: Node2D) -> void:
	RL.add_reward(body, -0.2, HURT)
```
<!-- /snippet -->

The agent must sit directly under that body. You can also pass the agent itself or any node under it.

> [!NOTE]
> The source is optional. A reward without one is counted as `unlabeled`, and you can't tell it from other unnamed rewards.

## Let an area pay

For a goal, a checkpoint or lava you need no code. Add an `RLRewardArea2D` (in 3D, `RLRewardArea3D`) with a collision
shape:

```text
LavaField (Node2D)
├── Goal (RLRewardArea2D)        ← Reward 1, End Episode, Success
│   └── Shape (CollisionShape2D)
├── Lava (RLRewardArea2D)        ← Reward -1, End Episode, Failure
│   └── Shape (CollisionShape2D)
└── Player (CharacterBody2D)
    ├── Shape (CollisionShape2D)
    └── Agent (RLAgent2D)
```

It pays the agent whose body touches it. Set the rest in the Inspector:

![The Inspector of a goal area: Reward 1.0, a Source file, Trigger On Enter, Once per Episode off, End Episode on, Episode Result Success and Target Groups](images/rewards-area-inspector.png)

- **Trigger** says when it pays: **On Enter**, **On Exit**, or **Per Second** for as long as the body is inside.
- **Once per Episode** makes a checkpoint pay only the first time.
- **End Episode** ends the attempt, and **Episode Result** says if it was won or lost.
- **Source** is a file: choose **New RLRewardSource**, set its **Name** (such as `reached`) and save it.

> [!WARNING]
> With **Per Second**, **Reward** is the amount for a whole second, not for one physics tick.

## Make waiting cost

Set **Step Penalty** on the agent, for example to `0.002`. No code is needed.

The agent then loses that much at every **decision** (each time it picks its actions), so a faster way scores higher. The
default is 0, the most is 1, and the penalty is counted under the source `step_penalty`.

<details>
<summary><b>Read more:</b> how large should it be?</summary>

Compare it with the reward for winning. The lava field's agent decides 15 times a second (every 4th of 60 physics ticks), so
`0.002` costs 0.03 a second and 0.3 over a whole ten-second attempt. The goal pays 1, so reaching it is always worth much
more than the waiting cost.

If the penalty is large and there is a way to end the episode early, such as jumping into the lava, the agent may learn that
losing quickly is cheaper than trying. Then lower the penalty or raise the price of losing.

</details>

## Choose your rewards

Pay for what you want to happen, and add small hints only when the agent can't find it by chance. A hint that pays for
progress looks like this:

<!-- snippet: rewards.shaping -->
```gdscript
func _reward_progress() -> void:
	var new_distance := player.position.distance_to(goal.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
```
<!-- /snippet -->

It pays the distance gained since the last move, so walking back takes the reward away again. Set `distance` in
`_on_episode_begin()`, after you have moved the player and the goal, or the first move pays for the whole way:

<!-- snippet: rewards.first_distance -->
```gdscript
distance = player.position.distance_to(goal.position)
```
<!-- /snippet -->

> [!WARNING]
> Don't pay for *being close*. An agent paid every step for standing near the goal learns to stand there and never touch it.

<details>
<summary><b>Read more:</b> a way to build up rewards</summary>

1. Start with the goal alone: 1 for winning, and -1 for losing if there is a way to lose.
2. Train and watch. If the agent never finds the goal, add a progress reward like the one above. This is called
   **shaping**.
3. If it wins but takes its time, add a small step penalty.
4. Keep every number roughly between -1 and 1. The hints of a whole episode should add up to less than the goal pays, or
   the agent may care more about the hints.

Agents do what you pay for, not what you meant. When one behaves strangely, look at which source pays it the most.

</details>

## See what was paid

Run the game from the editor, open the **Agent** dock and pick your agent. **Reward** lists what each source paid:

![The Reward section of the Agent dock in another game: a row for each source with its amount in the last step and in the episode, a total, and a graph of the step reward](images/rewards-agent-dock.png)

The pause button on a row pauses the game after the next step that source pays. See
[Editor and debugging](editor-and-debugging.md) for the rest of the dock.

During training, the **Runs** page has a chart for each source, named `reward/<name>`, in the **Reward** group.

> [!NOTE]
> A source's chart is its mean over all episodes, and an episode in which it paid nothing counts as 0. A goal that pays 1 and is
> reached in one of four episodes reads 0.25. The chart starts when the source first pays.

---

# Advanced

## Read an episode's rewards

`_on_episode_ended()` hands you a summary with the totals:

<!-- snippet: rewards.episode_ended -->
```gdscript
func _on_episode_ended(summary: RLEpisodeSummary) -> void:
	best_reward = maxf(best_reward, summary.reward)
	if summary.result == RL.EpisodeResult.SUCCESS:
		wins += 1
```
<!-- /snippet -->

`summary.reward` is the whole episode, and `summary.total_of(source)` is one source:

<!-- snippet: rewards.total_right -->
```gdscript
@export var reached: RLRewardSource

func goal_reward(summary: RLEpisodeSummary) -> float:
	return summary.total_of(reached)
```
<!-- /snippet -->

Pass the same source object that paid. For an area, that is the file in its **Source** slot: put the same file in
`reached`. While the episode runs,
`get_episode_reward()` is the total so far.

## Chart a number from your game

Declare a **metric** and write it with `record()`:

<!-- snippet: watching_training.metric -->
```gdscript
static var MISSED_BY := RLMetric.game(&"missed_by")
```
<!-- /snippet -->

<!-- snippet: watching_training.record -->
```gdscript
func _on_episode_ended(_summary: RLEpisodeSummary) -> void:
	record(MISSED_BY, player.position.distance_to(coin.position) / FIELD_SIZE)
```
<!-- /snippet -->

The **Runs** page charts it in the **Game** group. A metric is not a reward: the agent learns nothing from it. From another
script, call `RL.record(node, metric, value)`.

To count things instead of averaging them, say so when you declare the metric:

<!-- snippet: rewards.metric_sum -->
```gdscript
static var BURNS := RLMetric.game(&"burns", RLMetric.RLMetricFormat.COUNT, RLMetric.RLReduce.SUM)

func _on_episode_ended(summary: RLEpisodeSummary) -> void:
	if summary.result == RL.EpisodeResult.FAILURE:
		record(BURNS, 1.0)
```
<!-- /snippet -->

All values recorded between two training updates, by all agents, become one point. By default it is their mean.
`RLMetric.RLReduce` also has `SUM`, `LAST`, `MIN` and `MAX`.

A curriculum can use a metric as the goal of a lesson: see [Curriculum](curriculum.md).

## How rewards add up

Everything you pay between two decisions is added into one **step**, and training learns from that sum:

<!-- snippet: rewards.on_actions -->
```gdscript
func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
	_reward_progress()
```
<!-- /snippet -->

With **Repeat Actions** on (the default), this runs on every physics tick and each tick's progress counts.

<details>
<summary><b>Read more:</b> what changes with the Decision Period</summary>

In the lava field, a step with one direction held is four ticks of progress, `4 × 200 / 60 / 400` (about 0.033), minus the
step penalty of 0.002.

A progress reward pays for distance, and a **Per Second** area pays for time, so both total the same at any
**Decision Period**. The step penalty is paid once per decision, so a longer period makes waiting cheaper.

With **Repeat Actions** off, `_on_actions()` runs only on the tick of a decision, and a step pays one tick of progress.

</details>

---

# Fix a problem

## A reward area pays nothing

Check these:

- The area has a `CollisionShape2D` (in 3D, `CollisionShape3D`) with a shape.
- What touches it is a physics body, such as a `CharacterBody2D`. Another area is not enough.
- The agent is that body, is above it, or sits directly under it.
- The area's **Collision Mask** includes the body's **Collision Layer**.
- **Target Groups** is empty, or the body or the agent is in one of the groups.

## A reward is ignored

A reward paid while an episode begins does not count, and GodotRL warns about it once.

❌ **Wrong**

<!-- snippet: rewards.paid_in_begin -->
```gdscript
func _on_episode_begin() -> void:
	add_reward(5.0)
```
<!-- /snippet -->

✅ **Right:** pay while the episode runs.

<!-- snippet: rewards.paid_while_running -->
```gdscript
func _on_actions() -> void:
	if touches_goal():
		add_reward(5.0)
```
<!-- /snippet -->

The same holds for `_on_reset()`, and for an agent that has ended and waits for the others in its environment.

## An episode starts with a reward for nothing

You moved a reward area onto the spot where the body just stood. Godot then reports the body as entering it, even though the
body has moved away too. Keep areas away from that spot:

<!-- snippet: rewards.keep_clear -->
```gdscript
var previous := player.position
player.position = _free_spot([])
goal.position = _free_spot([player.position, previous])
lava.position = _free_spot([player.position, previous, goal.position])
```
<!-- /snippet -->

`_free_spot()` picks a random spot away from the ones you pass. It is in [the complete example](#the-complete-example).

## `total_of()` returns 0

Sources are told apart by object, not by name.

❌ **Wrong**

<!-- snippet: rewards.total_wrong -->
```gdscript
func goal_reward_by_a_new_source(summary: RLEpisodeSummary) -> float:
	return summary.total_of(RLRewardSource.named(&"reached"))
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: rewards.total_right -->
```gdscript
@export var reached: RLRewardSource

func goal_reward(summary: RLEpisodeSummary) -> float:
	return summary.total_of(reached)
```
<!-- /snippet -->

> [!WARNING]
> Do not make two sources with the same name. Their totals are added up in one chart, and `total_of()` gives each its own part.

## My metric has no chart

`record()` keeps values only during training, not when you play the game yourself. The chart appears after the first
training update that has a value.

---

# Reference

## Reward areas

`RLRewardArea2D` and `RLRewardArea3D` have the same settings:

<!-- api: RLRewardArea2D RLRewardArea3D -->
**Settings in the Inspector**

- **Reward** (`reward`, default `1.0`): The amount paid; negative for a penalty. With `PER_SECOND` it is the amount for one second.
- **Source** (`source`): The name the reward is counted under, in the Agent dock and the `reward/<name>` chart. Empty pays it unlabeled.
- **Trigger** (`trigger`, default `ON_ENTER`): When the reward is paid.
- **Once Per Episode** (`once_per_episode`, default `false`): This area pays each agent at most once in an episode, for checkpoints. Not used with `PER_SECOND`.
- **End Episode** (`end_episode`, default `false`): Ends the paid agent's episode when the area pays.
- **Episode Result** (`episode_result`, default `NONE`): How that episode ended when `end_episode` is on: SUCCESS for a goal, FAILURE for a kill zone.
- **Target Groups** (`target_groups`): Pays only when the body or its agent is in one of these groups. Empty: every agent.

**Enums**

- `Trigger`: When a reward area pays.
  - `ON_ENTER`: Once, when the body enters.
  - `ON_EXIT`: Once, when the body leaves.
  - `PER_SECOND`: The whole time the body is inside; reward is then the amount for one second.
<!-- /api -->

## RLRewardSource

<!-- api: RLRewardSource -->
**Settings in the Inspector**

- **Name** (`name`): The name in the Agent dock and in the `reward/<name>` chart: lowercase words with underscores, such as reached.
- **Label** (`label`): A name in words for your own code. The Agent dock and the charts show name, not this.

**Functions you call**

- `named(name: StringName, label := "") -> RLRewardSource`: A new source with this name. Keep it in a static variable: each call makes another source, and an episode's totals are kept by source, not by name.
- `metric_name() -> StringName`: The name of this source's chart: `reward/<name>`.
<!-- /api -->

## RLMetric

<!-- api: RLMetric -->
**Properties**

- `name`: The full name, such as game/missed_by.
- `label`: The name in words.
- `group`: Where its chart is shown.
- `format`: How its value is shown.
- `reduce`: How several recorded values become one.

**Functions you call**

- `game(name: StringName, format := NUMBER, reduce := MEAN, label := "") -> RLMetric`: A metric of your game, named `game/<name>`. An empty label_ becomes the name in words.

**Enums**

- `RLMetricGroup`: The group a chart is shown in; game metrics are in GAME.
  - `EPISODE`
  - `EVALUATION`
  - `LEARNING`
  - `REWARD`
  - `CURRICULUM`
  - `PERFORMANCE`
  - `GAME`
- `RLMetricFormat`: How the value is shown: NUMBER, PERCENT, DURATION or COUNT.
  - `NUMBER`
  - `PERCENT`
  - `DURATION`
  - `COUNT`
- `RLReduce`: How the values recorded between two training updates become one point of the chart: their MEAN, SUM, LAST, MIN or MAX.
  - `MEAN`
  - `SUM`
  - `LAST`
  - `MIN`
  - `MAX`
<!-- /api -->

## RLStd

The names GodotRL uses itself, for code that reads them:

- `RLStd.RLRewards.STEP_PENALTY` and `RLStd.RLRewards.UNLABELED`: the names of the two sources GodotRL makes. They are
  `StringName` values: `total_of()` takes a source object, not a name.
- `RLStd.RLMetrics`: the training metrics, such as `EPISODE_REWARD` and `SUCCESS_RATE`.
- `RLStd.RLSettings` and `RLStd.RLHeads`: the standard settings and network outputs, used on other pages.

<!-- api: RLStd -->
Everything it has comes from `RefCounted`.
<!-- /api -->

## RL

<!-- api: RL: add_reward record -->
**Functions you call**

- `add_reward(node: Node, amount: float, source: RLRewardSource = null)`: Pays a reward to the node's agent: the node itself, the agent above it, or the agent directly under the body. A negative amount is a penalty. Without a source it is unlabeled.
- `record(node: Node, metric: RLMetric, value: float)`: Writes down a number from your game for the node's agent. Training charts it under the metric's name; outside training nothing is kept.
<!-- /api -->

The agent has `add_reward()` and `record()` too, without the node. See [Agents](agents.md).

## The complete example

A player must reach the goal and stay out of the lava. The two areas are those in [let an area pay](#let-an-area-pay).

<details>
<summary>The agent, under the player</summary>

<!-- snippet: rewards.whole_script -->
```gdscript
class_name LavaAgent
extends RLAgent2D

enum Move { STAY, LEFT, RIGHT, UP, DOWN }

const DIRECTIONS: Dictionary[Move, Vector2] = {
	Move.STAY: Vector2.ZERO, Move.LEFT: Vector2.LEFT, Move.RIGHT: Vector2.RIGHT, Move.UP: Vector2.UP, Move.DOWN: Vector2.DOWN,
}

const FIELD_SIZE := 400.0
const SPEED := 200.0
const MIN_GAP := 80.0
const SPOT_ATTEMPTS := 32

static var TO_GOAL := RLObservationKey.vector2(&"to_goal", -FIELD_SIZE, FIELD_SIZE)
static var TO_LAVA := RLObservationKey.vector2(&"to_lava", -FIELD_SIZE, FIELD_SIZE)
static var CLOSER := RLRewardSource.named(&"closer")

class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()

@export var goal: Node2D
@export var lava: Node2D

@onready var player := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var distance := 0.0
var wins := 0
var best_reward := -INF


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_GOAL, goal.position - player.position)
	obs.add(TO_LAVA, lava.position - player.position)


func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
	_reward_progress()


func _reward_progress() -> void:
	var new_distance := player.position.distance_to(goal.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance


func _on_episode_begin() -> void:
	var previous := player.position
	player.position = _free_spot([])
	goal.position = _free_spot([player.position, previous])
	lava.position = _free_spot([player.position, previous, goal.position])
	distance = player.position.distance_to(goal.position)


func _free_spot(taken: Array[Vector2]) -> Vector2:
	var spot := Vector2.ZERO
	for attempt in SPOT_ATTEMPTS:
		spot = Vector2(rng.randf_range(0.0, FIELD_SIZE), rng.randf_range(0.0, FIELD_SIZE))
		if taken.all(func(other: Vector2) -> bool: return spot.distance_to(other) >= MIN_GAP):
			break
	return spot


func _on_episode_ended(summary: RLEpisodeSummary) -> void:
	best_reward = maxf(best_reward, summary.reward)
	if summary.result == RL.EpisodeResult.SUCCESS:
		wins += 1


func _heuristic() -> void:
	var input := Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
	if input == Vector2.ZERO:
		act.move.value = Move.STAY
	elif absf(input.x) > absf(input.y):
		act.move.value = Move.RIGHT if input.x > 0.0 else Move.LEFT
	else:
		act.move.value = Move.DOWN if input.y > 0.0 else Move.UP
```
<!-- /snippet -->

</details>

---

**Next:** [Environments and episodes](environments-and-episodes.md) · [Academy and training](academy-and-training.md) ·
[Curriculum](curriculum.md)
