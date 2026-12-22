# 5. Rewards and episodes

In this chapter you decide what an agent is paid for and when an attempt starts and ends. You add rewards in code and
with reward areas, name them so you can tell them apart, take a little away at every decision, and end an episode in
five ways. You also see in the editor what the agent was paid, source by source.

A reward is a number that says how well things went: the agent learns to collect as much of it as it can. An episode is
one attempt, from its start to its end. Chapter 1 used both; this chapter goes through them in detail.

## What you'll build

A small lava field. The player has to reach the green goal and stay out of the red lava. The goal and the lava pay their
rewards without any code (they are reward areas), the agent pays a small reward for getting closer to the goal, and the
Inspector takes a little away at every decision.

```text
LavaField (Node2D)
├── Field (ColorRect)
├── Goal (RLRewardArea2D)
│   ├── Shape (CollisionShape2D)
│   └── Look (Sprite2D)
├── Lava (RLRewardArea2D)
│   ├── Shape (CollisionShape2D)
│   └── Look (Sprite2D)
└── Player (CharacterBody2D)
    ├── Shape (CollisionShape2D)
    ├── Look (Sprite2D)
    └── Agent (RLAgent2D)
```

## Before you start

Do [Getting started](01-getting-started.md) first. This chapter builds the same kind of game scene and training scene,
and does not repeat how to make them.

## Steps

### 1. Make the game scene

Make a scene with a **Node2D** root named `LavaField` and save it as `lava_field.tscn`. Add a **ColorRect** named `Field`
(**Size** 400 × 400, a dark **Color**). Add a `Player` like the one in chapter 1: a **CharacterBody2D** with **Motion
Mode** set to **Floating**, a **CollisionShape2D** with a **CircleShape2D** of **Radius** 12, and a **Sprite2D**.

Add two **RLRewardArea2D** nodes, `Goal` and `Lava` (an **Area2D** that pays rewards, see step 2). Give each a
**CollisionShape2D** named `Shape` with a **CircleShape2D** (**Radius** 16 for the goal, 36 for the lava) and a
**Sprite2D** named `Look` so you can see it. Make the goal green and the lava red.

An area only notices physics bodies. The player is one, because it is a **CharacterBody2D**. The agent goes under the
player, as in chapter 1, and that is how an area finds the agent to pay.

### 2. Let the areas pay

A reward area is an **Area2D** that pays a reward to the agent whose body touches it, with no code. It needs a collision
shape. For a 3D game use **RLRewardArea3D**; it has the same settings. Select **Goal** and set its reward settings in the
Inspector, then do the lava:

![The Inspector of a reward area (the goal of the lava field): Reward, Source, Trigger, Once per Episode, End Episode, Episode Result and Target Groups](images/05-reward-area.png)

| Setting | What it does | Goal | Lava |
|---|---|---|---|
| **Reward** | The amount paid. | 1 | -1 |
| **Source** | Where the reward comes from: a name you can see in the editor (step 3). | `reached.tres` | `lava.tres` |
| **Trigger** | When it pays: **On Enter** once when the body enters, **On Exit** once when it leaves, or **Per Second** on every physics tick while the body is inside. | **On Enter** | **On Enter** |
| **Once per Episode** | Pays each agent at most once in an episode, for checkpoints. Not used with **Per Second**. | off | off |
| **End Episode** | Ends the agent's episode when the area pays. | on | on |
| **Episode Result** | How that episode ended: **None**, **Success** or **Failure**. Used with **End Episode**. | **Success** | **Failure** |
| **Target Groups** | Only bodies (or agents) in one of these groups are paid. Empty: every agent. | empty | empty |

With **Per Second**, **Reward** is the amount for a whole second: each physics tick pays its share of it.

To make a **Source** file, click the **Source** slot, choose **New RLRewardSource**, set its **Name** to `reached` (or
`lava`) and save it as `reached.tres` (or `lava.tres`). A reward area with no **Source** pays an unlabeled reward.

### 3. Name your rewards and pay one from code

A reward source is a name for where a reward came from. The editor adds up the rewards of each source on its own, so you can
see which part of your game the agent is paid for. The two areas already use one each. Declare a third, for the reward the
agent pays from code, once, as a static variable next to the observations:

<!-- snippet: rewards.keys -->
```gdscript
static var TO_GOAL := RLObservationKey.vector2(&"to_goal", -FIELD_SIZE, FIELD_SIZE)
static var TO_LAVA := RLObservationKey.vector2(&"to_lava", -FIELD_SIZE, FIELD_SIZE)
static var CLOSER := RLRewardSource.named(&"closer")
```
<!-- /snippet -->

`RLRewardSource.named()` takes a lowercase name with underscores. To pay a reward, call `add_reward(amount, source)`. Here
the agent is paid for progress: the distance to the goal before the move minus the distance after it, as a share of the
field:

<!-- snippet: rewards.shaping -->
```gdscript
func _reward_progress() -> void:
	var new_distance := player.position.distance_to(goal.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
```
<!-- /snippet -->

Paying for progress (a change in distance) works better than paying for being close. The `closer` rewards of an episode add
up to the distance gained, and walking away takes them back, so circling around the goal earns nothing. A small reward that
points the agent toward the real goal is called shaping.

Pay it where the player moves, in `_on_actions()`:

<!-- snippet: rewards.on_actions -->
```gdscript
func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
	_reward_progress()
```
<!-- /snippet -->

`add_reward(amount)` with no source pays an unlabeled reward. From any other script, pay an agent with
`RL.add_reward(node, amount, source)`, where `node` is the agent, a node under it, or the body it sits under.

### 4. Take a little away at every decision

A decision is a moment when the agent picks its actions; it happens every **Decision Period** physics ticks. A step penalty is a
small amount taken away at every decision, so waiting costs something and a faster way scores higher. Select **Agent** and set **Step Penalty** to 0.002. It can be 0 to 1; the default is 0 (none).

The penalty is a source of its own, named `step_penalty`. With a **Decision Period** of 4 and 60 physics ticks a second,
the agent decides 15 times a second, so the penalty costs 0.03 a second.

![The Inspector of the lava field's agent: Behavior, Max Steps, Step Penalty and Decision Period](images/05-inspector-agent.png)

### 5. End an episode

An episode ends in one of these ways:

| What ends it | How | Result |
|---|---|---|
| The goal | A reward area with **End Episode**, or `end_episode(RL.EpisodeResult.SUCCESS)` in code. | **Success** |
| The lava | A reward area with **End Episode**, or `end_episode(RL.EpisodeResult.FAILURE)` in code. | **Failure** |
| Any other end of the task | `end_episode()` with no result. | none |
| Too many decisions | **Max Steps** on the agent. `0` means no limit. | none |
| The game cuts it short | `interrupt()`. | none |

Set **Max Steps** to 150 on the lava field's agent. It counts decisions, not physics ticks: with a **Decision Period** of 4,
150 steps are 600 ticks, ten seconds.

The first three say the task is over: the agent won, lost, or cannot go on. The last two stop an attempt that could have
gone on, and training treats them differently. After `end_episode()` nothing more can be earned. After **Max Steps** or
`interrupt()` the agent is trained knowing that more reward could have followed. Use `interrupt()` for a reset or a time
limit of your own, and `end_episode()` when the game is really over.

The result shows in the training charts: **Success rate** is the share of episodes that ended with **Success**, and
**Failure rate** the share that ended with **Failure**. An episode with no result counts in neither. A curriculum can use
the success rate as the goal of a lesson ([Curriculum](07-curriculum.md)).

An end request does not wait for the next decision. The step closes at the next physics tick, with the reward the end
earned, and the next episode begins right after it.

### 6. Start the next episode

`_on_episode_begin()` runs before every episode. Put everything in a new place there. The lava field places the player, the
goal and the lava at random, at least 80 pixels apart:

<!-- snippet: rewards.episode_begin -->
```gdscript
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
```
<!-- /snippet -->

Two rules matter here.

- Rewards given while the episode begins are ignored. GodotRL warns once ("Rewards outside an episode (in
  `_on_episode_begin` or a reset) are ignored."). Pay for what happens during an episode, not for setting it up.
- Godot reports a body as entering an area that was moved, in the same frame, onto the spot where the body stood a moment
  ago, even if the body has moved away. The script keeps the new places of the goal and the lava away from where the player
  was (`previous`). Without that, about 1 episode in 20 starts with a reward for touching an area that is nowhere near the
  player. Do the same in any game that moves reward areas when an episode begins.

### 7. How rewards add up

The agent decides every **Decision Period** physics ticks, but the game runs on every tick. A step is what happens between
two decisions, and training counts steps. With **Repeat Actions** on (the
default), `_on_actions()` runs on every tick and repeats the last move. The rewards you add on the ticks of one step add up
into the reward of that step, and the step penalty is taken away once.

In the lava field, a step with the right arrow held is four ticks of progress, `4 × 200 / 60 / 400` (about 0.033), minus
the penalty 0.002. The same distance pays the same total whatever the **Decision Period** is, because `closer` rewards
distance and not time. A **Per Second** area also pays the same per second at any period. The step penalty is the exception:
it is paid once per decision, so a longer period costs less per second.

With **Repeat Actions** off, `_on_actions()` runs only on the tick of a decision, so a step pays one tick of progress.

### 8. See what the agent was paid

Everything an agent is paid shows by source. Run the game from the editor and open the **Agent** dock (the **Agent** tab
beside **Groups**, see [Watching training](08-watching-training.md#5-debug-one-agent-in-the-agent-dock)), then pick the
agent at the top. Its **Reward** section lists each source with what it paid in the last
step and in the episode so far, then the total, and a graph of the reward of each step:

![The Reward section of the Agent dock, with a row for each reward source and a total (shown for the reach_target sample)](images/05-agent-dock-reward.png)

A reward with no source shows as `unlabeled`. The pause button at the end of a source's row pauses the game after the next
step that source pays. Use it to stop at the moment the lava hits, and not at the `closer` reward that is paid every step.

Training keeps the mean reward of each source per episode as a chart on the **Runs** page, named after the source
([Watching training](08-watching-training.md#4-compare-runs-on-the-runs-page)).

Your code can read rewards too. `get_episode_reward()` is the total so far in this episode and `get_episode_steps()` the
decisions so far. When an episode ends, `_on_episode_ended(summary)` runs, and the `episode_ended` signal is emitted with
the same summary. `summary.reward` is the episode's total, `summary.length` its decisions, `summary.result` how it ended
and `summary.total_of(source)` what one source paid. The lava field counts its wins:

<!-- snippet: rewards.episode_ended -->
```gdscript
func _on_episode_ended(summary: RLEpisodeSummary) -> void:
	best_reward = maxf(best_reward, summary.reward)
	if summary.result == RL.EpisodeResult.SUCCESS:
		wins += 1
```
<!-- /snippet -->

### 9. Train it

Make the training scene as in [chapter 1](01-getting-started.md#5-make-the-training-scene): an **RLAcademy** with an **RLPpoConfig**, **Time Scale** 16, and an
**RLArenaCopies** with **Scene** `lava_field.tscn`, **Play Behavior** `lava_runner.tres` (a behavior with **Decision
Period** 4) and **Spacing** 450, and an **RLStopAtReward** with **Reward** 0.8. Click **Train**. The mean episode reward starts
near 0 and passes 0.8 within a minute (about 2 seconds without a window). A model trained like this reaches the goal in about
85 to 90 of 100 episodes and ends in the lava in 5 to 10.

## What you see

- **Goal** and **Lava** are reward areas that each pay under their own source, `reached` and `lava`.
- The **Reward** section of the Agent dock lists `closer`, `reached`, `lava` and `step_penalty`, each with its step and
  episode amounts.
- An episode ends on the goal (a success), on the lava (a failure), or after 150 decisions (no result).

## The whole script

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

## Next

- [Training](06-training.md): the Academy, the algorithm and the training scene in depth.
- [Curriculum](07-curriculum.md): teach a hard task in easy lessons first.
- [Watching training](08-watching-training.md): the Agent dock and the Runs page.
