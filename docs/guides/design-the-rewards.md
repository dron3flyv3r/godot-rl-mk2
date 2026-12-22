# Design the rewards of a game

Teach a player to reach a goal and stay out of the lava, with rewards from areas, from code and from a time cost.

<!-- snippet: rewards.shaping -->
```gdscript
func _reward_progress() -> void:
	var new_distance := player.position.distance_to(goal.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
```
<!-- /snippet -->

**Steps:** [make the field](#1-make-the-lava-field) · [let areas pay](#2-let-the-goal-and-the-lava-pay) ·
[pay for progress](#3-pay-for-progress) · [make waiting cost](#4-make-waiting-cost) · [start over](#5-start-each-attempt) ·
[train](#6-train) · [use the model](#7-use-the-trained-model) · [see what was paid](#8-see-what-was-paid)

## What you'll build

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

Do [Your first agent](first-agent.md) first. This guide does not explain its clicks again.

## 1. Make the lava field

Make `lava_field.tscn` with the tree above. `Field` and `Player` are the ones of
[your first agent](first-agent.md#1-make-the-game-scene).

Give `Goal` a `Shape` with a **CircleShape2D** of **Radius** 16, and a `Look` (a **Sprite2D**) with **Texture** `icon.svg`,
**Scale** 0.25 and a green **Modulate**. Give `Lava` the same with **Radius** 36, **Scale** 0.56 and a red **Modulate**.

Add the agent under `Player` with the script `lava_agent.gd`, and paste in [the whole script](#the-whole-script). Set its
**Goal** and **Lava** fields to the two areas. Give it a behavior saved as `lava_runner.tres`, with **Decision Period** 4
and **Mode** **Heuristic**.

Steps 3 to 5 explain parts of the script you just pasted: add nothing to it. It also counts your wins in
`_on_episode_ended()`, which training does not use.

## 2. Let the goal and the lava pay

A **reward** is a number that says how well things went. A reward area pays it to the agent whose body touches it, with no
code. Set these in the Inspector:

| Setting | Goal | Lava |
|---|---|---|
| **Reward** | 1 | -1 |
| **Source** | `reached.tres` | `lava.tres` |
| **End Episode** | on | on |
| **Episode Result** | **Success** | **Failure** |

![The Inspector of the goal area: Reward, Source, Trigger, Once per Episode, End Episode, Episode Result and Target Groups](images/design-the-rewards-goal.png)

To make a **Source** file, choose **New RLRewardSource** in the slot, set **Name** to `reached` (or `lava`) and save it.
More: [let an area pay](../systems/rewards.md#let-an-area-pay).

## 3. Pay for progress

A small hint from code helps the agent find the goal. The script names what the agent sees and the source of the hint:

<!-- snippet: rewards.keys -->
```gdscript
static var TO_GOAL := RLObservationKey.vector2(&"to_goal", -FIELD_SIZE, FIELD_SIZE)
static var TO_LAVA := RLObservationKey.vector2(&"to_lava", -FIELD_SIZE, FIELD_SIZE)
static var CLOSER := RLRewardSource.named(&"closer")
```
<!-- /snippet -->

It sees one arrow to the goal and one to the lava:

<!-- snippet: rewards.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_GOAL, goal.position - player.position)
	obs.add(TO_LAVA, lava.position - player.position)
```
<!-- /snippet -->

It pays the distance gained, each time the player moves:

<!-- snippet: rewards.shaping -->
```gdscript
func _reward_progress() -> void:
	var new_distance := player.position.distance_to(goal.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
```
<!-- /snippet -->

<!-- snippet: rewards.on_actions -->
```gdscript
func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
	_reward_progress()
```
<!-- /snippet -->

Walking back takes the reward away again, so circling earns nothing. This is called **shaping**. More:
[choose your rewards](../systems/rewards.md#choose-your-rewards).

## 4. Make waiting cost

On `Agent`, set **Step Penalty** to 0.002 and **Max Steps** to 150.

The penalty is taken at every decision, so a faster way scores higher. **Max Steps** ends an attempt that takes too long:
150 decisions are ten seconds here.

![The Inspector of the lava field's agent: Behavior, Max Steps, Step Penalty and Decision Period](images/design-the-rewards-agent.png)

## 5. Start each attempt

Put the player, the goal and the lava at random places when an **episode** (one attempt) begins:

<!-- snippet: rewards.new_attempt -->
```gdscript
func _on_episode_begin() -> void:
	var previous := player.position
	player.position = _free_spot([])
	goal.position = _free_spot([player.position, previous])
	lava.position = _free_spot([player.position, previous, goal.position])
	distance = player.position.distance_to(goal.position)
```
<!-- /snippet -->

`distance` is set last, so the first move pays only for itself.

> [!WARNING]
> Keep a moved area away from where the player just stood (`previous`), or the episode can start with a
> [reward for nothing](../systems/rewards.md#an-episode-starts-with-a-reward-for-nothing).

Run the scene with F6 and walk into the goal and the lava with the arrow keys.

## 6. Train

Make the training scene as in [your first agent](first-agent.md#5-make-the-training-scene), with these values:

- **Scene** `lava_field.tscn` and **Play Behavior** `lava_runner.tres`.
- The same **Spacing**, camera, **Time Scale** and algorithm.
- **Reward** 0.8 on `StopAtReward`.

Click **Train**. The episode reward starts near 0 and passes 0.8 within a minute. The trained model reaches the goal in
about 9 of 10 attempts and ends in the lava in a few.

## 7. Use the trained model

Click **Use Model…** as in [your first agent](first-agent.md#8-use-the-trained-model), with the behavior
`lava_runner.tres`. Then run
`lava_field.tscn` with F6: the model plays instead of your keyboard.

## 8. See what was paid

Run the game from the editor, open the **Agent** dock and pick the agent. Its **Reward** section lists `closer`,
`reached`, `lava` and `step_penalty` apart. More: [see what was paid](../systems/rewards.md#see-what-was-paid).

## What you see

The player heads for the green goal and goes around the red lava. An episode ends on the goal (a success), on the lava
(a failure), or after 150 decisions (neither).

## The whole script

<details>
<summary><code>lava_agent.gd</code></summary>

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

**Next:** [Teach in lessons](teach-in-lessons.md) · [Rewards](../systems/rewards.md) ·
[When it does not learn](when-it-does-not-learn.md)
