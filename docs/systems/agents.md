# Agents

An **agent** is the node that learns: again and again it looks at your game, picks what to do, and does it.

<!-- snippet: agents.see_and_act -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_LAMP, lamp.position - moth.position)


func _on_actions() -> void:
	moth.velocity = DIRECTIONS[act.move.value] * SPEED
	moth.move_and_slide()
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [add an agent](#add-an-agent) · [see and act](#write-what-it-sees-and-does) · [start and finish](#start-and-finish-an-episode) · [play it yourself](#play-it-yourself) · [limit an episode](#limit-an-episode) · [share a behavior](#use-several-agents)
- **Advanced:** [change how often it decides](#choose-how-often-it-decides) · [add a component](#add-a-component) · [react to an episode](#react-to-an-episode) · [drop the body](#make-an-agent-without-a-body)
- **Fix a problem:** [it moves at random](#the-agent-moves-at-random) · [`_on_actions()` never runs](#_on_actions-never-runs) · [no agent on the body](#rlagent_of-returns-null)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Add an agent

Put an agent node under the body it controls:

```text
Moth (CharacterBody2D)
├── Shape (CollisionShape2D)
├── Look (Sprite2D)
└── Agent (RLAgent2D)
```

Then give the agent a script:

<!-- snippet: agents.class -->
```gdscript
class_name MothAgent
extends RLAgent2D
```
<!-- /snippet -->

Use `RLAgent2D` in a 2D game, `RLAgent3D` in a 3D game and `RLAgent` when there is no place in space, such as a card
game. All three have the same settings and functions.

<details>
<summary><b>Read more:</b> the same moth in 3D</summary>

The code has the same shape, with 3D types. The agent extends `RLAgent3D`:

<!-- snippet: agents.class_3d -->
```gdscript
class_name MothAgent3D
extends RLAgent3D
```
<!-- /snippet -->

It sees a `Vector3`:

<!-- snippet: agents.key_3d -->
```gdscript
static var TO_LAMP := RLObservationKey.vector3(&"to_lamp", -FIELD_SIZE, FIELD_SIZE)
```
<!-- /snippet -->

And its body is a `CharacterBody3D`:

<!-- snippet: agents.body_3d -->
```gdscript
@export var lamp: Node3D

@onready var moth := get_parent() as CharacterBody3D
```
<!-- /snippet -->

</details>

<details>
<summary><b>Read more:</b> why under the body?</summary>

A 2D or 3D agent has a position, so everything under it moves with the body. A [sensor](sensors.md) you add under the
agent looks from where the body is.

Game code that only holds the body, such as an `Area2D` that was entered, can find the agent with `RL.agent_of(body)`.
This works when the agent is a direct child of a physics body or an area.

</details>

## Write what it sees and does

Name what it sees and give the choices names:

<!-- snippet: agents.names -->
```gdscript
enum Move { STAY, LEFT, RIGHT, UP, DOWN }

const DIRECTIONS: Dictionary[Move, Vector2] = {
	Move.STAY: Vector2.ZERO, Move.LEFT: Vector2.LEFT, Move.RIGHT: Vector2.RIGHT, Move.UP: Vector2.UP, Move.DOWN: Vector2.DOWN,
}

const FIELD_SIZE := 400.0
const SPEED := 120.0

static var TO_LAMP := RLObservationKey.vector2(&"to_lamp", -FIELD_SIZE, FIELD_SIZE)
```
<!-- /snippet -->

The `static var` is required: it is the **key** that names a value the agent sees and gives its range.

List what the agent can do, in a class that extends `RLActionSet`:

<!-- snippet: agents.actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
```
<!-- /snippet -->

Point it at the nodes it needs, and get its random generator:

<!-- snippet: agents.nodes -->
```gdscript
@export var lamp: Node2D

@onready var moth := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
```
<!-- /snippet -->

Then write what it sees, and do what it picked:

<!-- snippet: agents.see_and_act -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_LAMP, lamp.position - moth.position)


func _on_actions() -> void:
	moth.velocity = DIRECTIONS[act.move.value] * SPEED
	moth.move_and_slide()
```
<!-- /snippet -->

`obs.add()` writes what the agent sees: its **observations**. By the time `_on_actions()` runs, `act` holds what the
agent picked.

> [!NOTE]
> `lamp` is an `@export`: select **Agent** and drag the lamp node into **Lamp** in the Inspector.

More on each: [Observations](observations.md) · [Actions](actions.md).

## Start and finish an episode

An **episode** is one attempt, from start to end. Set the agent up for a new one:

<!-- snippet: agents.episode_start -->
```gdscript
func _on_episode_begin() -> void:
	moth.position = Vector2(rng.randf_range(0.0, FIELD_SIZE), rng.randf_range(0.0, FIELD_SIZE))
```
<!-- /snippet -->

Name the **reward** (a number that says how well it went) and how near the lamp counts as home:

<!-- snippet: agents.home -->
```gdscript
const HOME_DISTANCE := 20.0
static var HOME := RLRewardSource.named(&"home")
```
<!-- /snippet -->

In `_on_actions()`, pay it and end the episode when the attempt is over:

<!-- snippet: agents.arrive -->
```gdscript
if moth.position.distance_to(lamp.position) < HOME_DISTANCE:
	add_reward(1.0, HOME)
	end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

The next episode begins by itself. When several things must be reset together, use an
[environment](environments-and-episodes.md). More on paying the agent: [Rewards](rewards.md).

## Play it yourself

Choose the actions in `_heuristic()`, to test the game before you train it:

<!-- snippet: agents.steer -->
```gdscript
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

Set the agent's **Behavior** to a new `RLBehavior` and set its **Mode** to **Heuristic**. The arrow keys then fly the
moth.

> [!WARNING]
> A new behavior is in **Train** mode. When you play the scene without training, such an agent acts at random.

## Limit an episode

Set **Max Decisions** and **Step Penalty** in the Inspector, or from code:

<!-- snippet: agents.limit -->
```gdscript
agent.max_decisions = 100
agent.step_penalty = 0.01
```
<!-- /snippet -->

After 100 decisions the episode is cut short, and each decision costs 0.01 of reward. Both are off by default.

## Use several agents

Agents of one kind share one behavior file in their **Behavior** field:

```text
MothField (Node2D)
├── Moth1 (CharacterBody2D)
│   └── Agent (RLAgent2D)      Behavior: moths.tres
└── Moth2 (CharacterBody2D)
    └── Agent (RLAgent2D)      Behavior: moths.tres
```

They then share one **policy** (the part that picks actions). Training learns from all of them at once, and a trained
model plays all of them. Give a different kind of agent its own behavior file.

> [!WARNING]
> Agents that share a behavior must see the same number of values, else one is refused (`agent.shape_differs`).
>
> Two different behavior files with the same name cannot train together (`behavior.duplicate_name`). Give one another
> **Behavior Name**.

More on the file itself: [Behaviors and models](behaviors-and-models.md). Agents that play with or against each other:
[Matches and teams](matches-and-teams.md).

---

# Advanced

## Choose how often it decides

**Decision Period** is the number of physics ticks from one decision to the next. Set it on the behavior, for all its
agents. One agent can override it:

<!-- snippet: agents.own_period -->
```gdscript
agent.override_decision_period = true
agent.decision_period = 2
```
<!-- /snippet -->

While **Override Decision Period** is off, the agent's **Decision Period** is read-only and shows the behavior's value.
**Repeat Actions** has an override of the same kind.

At 60 physics ticks per second, a period of 2 means 30 decisions per second. **Repeat Actions** (on by default) keeps
`_on_actions()` running on the ticks in between. Turn it off for one-time actions, such as a jump.

When many agents share a behavior in a finished game, turn on its **Spread Decisions**. Agents that begin together
otherwise all decide in the same tick, which can make that frame slow. See
[many agents in one scene](../guides/ship-a-model.md#many-agents-in-one-scene).

> [!WARNING]
> Keep one period for all agents of a behavior while you train. The scene check warns when they differ
> (`training.mixed_decision_periods`).

<details>
<summary><b>Read more:</b> what an agent does on a physics tick</summary>

Agents run after all your `_physics_process` code. On each tick, in this order:

```text
1. close the step     when the period has passed or the episode is ending: Step Penalty, Max Decisions,
                      the components' on_step(), and _on_episode_ended() if it ended
2. begin an episode   if none runs: the components' on_episode_begin(), then _on_episode_begin()
3. decide             when due: sensors, _collect_observations(), _write_action_mask(), then
                      _heuristic(), the model or training picks
4. act                _on_actions()
```

A **step** is the time from one decision to the next. **Max Decisions** counts steps, so a limit of 100 with a period of 4
lasts 400 physics ticks. A new episode begins on the tick the last one ended, unless the agent's
[environment](environments-and-episodes.md) is waiting for other agents.

</details>

## Decide only when asked

Set the behavior's **Decision Mode** to **On Request**, and call `request_decision()` on the agent when it should decide:

<!-- snippet: agents.on_request -->
```gdscript
func _on_card_drawn() -> void:
	request_decision()
```
<!-- /snippet -->

`_on_actions()` runs once for each request, and **Decision Period** and **Repeat Actions** do not count. Rewards that come in before
the next request count for this decision. For players that take turns, see [Turn-based games](turn-based-games.md).

An agent with a steady period can be asked too. It then decides early, and its period starts again.

## Add a component

A **component** is a resource that gives any agent an extra rule. Extend `RLAgentComponent`:

<!-- snippet: agents.leave_field_end -->
```gdscript
class_name LeaveFieldEnd
extends RLAgentComponent

@export var field := Rect2(0.0, 0.0, 400.0, 400.0)


func on_step(agent: Node) -> void:
	if not field.has_point((agent.get_parent() as Node2D).position):
		agent.end_episode(RL.EpisodeResult.FAILURE)
```
<!-- /snippet -->

To use it, open **Components** on an agent, click **Add Element** and choose **New LeaveFieldEnd**. From code:

<!-- snippet: agents.add_component -->
```gdscript
agent.components.append(LeaveFieldEnd.new())
```
<!-- /snippet -->

`on_step()` runs once per step. `on_episode_begin()` runs when an episode starts.

> [!WARNING]
> Add components before the agent's first physics tick. Later changes to the list are ignored.

<details>
<summary><b>Read more:</b> one resource, many agents</summary>

Each agent makes its own shallow copy of every component when it first runs. A component can keep a plain value, such as
a counter, for its own agent. An array or a resource inside it is still shared.

</details>

## React to an episode

Any script can listen to the agent's `episode_ended` signal:

<!-- snippet: agents.listen -->
```gdscript
func _ready() -> void:
	for moth in moths:
		RL.agent_of(moth).episode_ended.connect(_on_moth_episode_ended)


func _on_moth_episode_ended(summary: RLEpisodeSummary) -> void:
	if summary.result == RL.EpisodeResult.SUCCESS:
		homecomings += 1
```
<!-- /snippet -->

The summary holds the episode's reward, its length in decisions and its result.

## Make an agent without a body

Extend `RLAgent` when there is nothing to move:

<!-- snippet: agents.guess_class -->
```gdscript
class_name GuessAgent
extends RLAgent
```
<!-- /snippet -->

<!-- snippet: agents.guess_act -->
```gdscript
func _on_actions() -> void:
	last_guess = act.guess.value
	hint = signf(secret - last_guess)
	if hint == 0.0:
		add_reward(1.0, CORRECT)
		end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

This one guesses a secret number and is rewarded when it is right. Everything else works as on the other two.

---

# Fix a problem

## The agent moves at random

Its behavior's **Mode** is **Train** and no training is running. Set **Mode** to **Heuristic** to play with your own code,
or start training: see [Academy and training](academy-and-training.md).

## An error names `EpisodeResult`, `ProcessRole` or `BehaviorMode`

For example: "Cannot assign a value of type RL.EpisodeResult to parameter "result" with specified type EpisodeResult". Your game has a class with a name that GodotRL uses itself. Do not name a class `EpisodeResult`, `ProcessRole` or
`BehaviorMode`, or anything that starts with `RL`.

## `_on_actions()` never runs

Look in the Output panel. The usual causes:

- The script has no variable of a class that extends `RLActionSet`.
- `_collect_observations()` writes nothing, and no sensor sits under the agent.
- The behavior's **Mode** is **Inference** and its **Model** is empty.

## `RL.agent_of()` returns null

The agent is not directly under the body.

```text
❌ Wrong                        ✅ Right

Moth (CharacterBody2D)          Moth (CharacterBody2D)
└── Brain (Node2D)              └── Agent (RLAgent2D)
    └── Agent (RLAgent2D)
```

---

# Reference

## RLAgent, RLAgent2D, RLAgent3D

<!-- api: RLAgent RLAgent2D RLAgent3D -->
**Settings in the Inspector**

- **Behavior** (`behavior`): What this agent shares with others of its kind: the mode, the model and the decision period. Without one it takes no part in training and plays `_heuristic()`.
- **Max Decisions** (`max_decisions`, default `0`): Cuts the episode short after this many decisions; it counts as neither won nor lost. 0 means no limit.
- **Step Penalty** (`step_penalty`, default `0.0`): Taken from the reward at every decision, so the agent learns to hurry. It is counted apart from your own rewards.
- **Override Decision Mode** (`override_decision_mode`, default `false`): Turn on to give this agent its own **Decision Mode** instead of its behavior's.
- **Decision Mode** (`decision_mode`, default `PERIODIC`): Whether the agent decides at a steady rate or only when the game calls `request_decision()`. It is the behavior's value while **Override Decision Mode** is off.
- **Override Decision Period** (`override_decision_period`, default `false`): Turn on to give this agent its own **Decision Period** instead of its behavior's.
- **Decision Period** (`decision_period`, default `1`): Physics ticks from one decision to the next. It is the behavior's value while **Override Decision Period** is off.
- **Override Repeat Actions** (`override_repeat_actions`, default `false`): Turn on to give this agent its own **Repeat Actions** instead of its behavior's.
- **Repeat Actions** (`repeat_actions`, default `true`): On: `_on_actions()` also runs on the ticks between decisions, with the last actions. It is the behavior's value while **Override Repeat Actions** is off.
- **Starts In Match** (`starts_in_match`, default `true`): Off: the agent sits out when a match starts, until `join_match()` or `hand_over_to()` brings it in.
- **Components** (`components`): Reusable pieces that run with this agent. Add them before it first runs; each agent gets its own copy.

**Functions you override**

- `_collect_observations(obs: RLObservationWriter)`: Write what the agent sees with `obs.add()`. Runs at every decision; write the same values every time. Sensors under the agent are written for you, before this.
- `_write_action_mask()`: Forbid choices the agent may not pick right now. Runs at every decision, after the observations.
- `_on_actions()`: Do what the agent chose: read your action set here. Runs after each decision, and between decisions too while **Repeat Actions** is on.
- `_heuristic()`: Choose the actions yourself, from the keyboard or a script, by filling the action set. Runs at each decision when the behavior's **Mode** is **Heuristic**, or without a behavior.
- `_on_episode_begin()`: Get ready for a new episode. Runs after the environment's `_on_reset()`. Rewards given here are ignored.
- `_on_episode_ended(summary: RLEpisodeSummary)`: This agent's episode ended; `summary` says how it went. Runs before the environment resets.

**Functions you call**

- `add_reward(amount: float, source: RLRewardSource = null)`: Adds to the agent's reward; a negative amount punishes. A `source` keeps it apart in the charts. Ignored outside an episode.
- `end_episode(result: RL.EpisodeResult = NONE)`: Ends the episode: the attempt is over, won or lost. The agent closes it after your game code has run, within one physics tick.
- `interrupt()`: Cuts the episode short, for a restart or your own time limit: training knows it could have gone on.
- `sit_out()`: Leaves the match: no decisions, no rewards, and nobody waits for this agent. An episode in progress is cut short first.
- `join_match()`: Comes into the running match with a new episode: a late start, a reserve or a respawn. Does nothing while the agent plays.
- `is_sitting_out() -> bool`: True after `sit_out()`, and from the start of a match when **Starts In Match** is off.
- `hand_over_to(other: Node, result: RL.EpisodeResult = NONE)`: Ends this agent's episode, and `other` joins the match in its place. For a player that changes role: give its body one agent for each role.
- `request_decision()`: The agent decides in the next physics tick. With **Decision Mode** set to **On Request** it decides only then.
- `is_in_match() -> bool`: True while the agent plays or is about to, and false once it is done or sits out.
- `pause(seconds := 0.0)`: Freezes the agent without ending its episode: no decisions and no `_on_actions()` for this many seconds of game time, or until `resume()` when you give none.
- `resume()`: Ends a pause: the agent decides again in the next physics tick.
- `is_paused() -> bool`: True while `pause()` holds the agent.
- `record(metric: RLMetric, value: float)`: Records a number from your game for the training charts. Kept only while training.
- `get_episode_steps() -> int`: How many decisions the agent has made in this episode.
- `get_episode_reward() -> float`: All reward of this episode so far, added up.

**Signals**

- `episode_ended(summary: RLEpisodeSummary)`: This agent's episode ended. Emitted right after `_on_episode_ended()`, with the same summary.
<!-- /api -->

## RLAgentComponent

<!-- api: RLAgentComponent -->
**Functions you override**

- `on_episode_begin(agent: Node)`: A new episode starts, just before the agent's `_on_episode_begin()`. `agent` is the agent node. Rewards given here are ignored.
- `on_step(agent: Node)`: A step closed: the time of one decision has passed, or the episode is ending. Add a reward or end the episode here.
<!-- /api -->

## The complete example

<details>
<summary>The moth's agent, under its body</summary>

Its `_heuristic()` flies to the lamp by itself, so you can watch a moth without touching a key.

<!-- snippet: agents.whole_moth -->
```gdscript
class_name MothAgent
extends RLAgent2D

enum Move { STAY, LEFT, RIGHT, UP, DOWN }

const DIRECTIONS: Dictionary[Move, Vector2] = {
	Move.STAY: Vector2.ZERO, Move.LEFT: Vector2.LEFT, Move.RIGHT: Vector2.RIGHT, Move.UP: Vector2.UP, Move.DOWN: Vector2.DOWN,
}

const FIELD_SIZE := 400.0
const SPEED := 120.0

static var TO_LAMP := RLObservationKey.vector2(&"to_lamp", -FIELD_SIZE, FIELD_SIZE)

const HOME_DISTANCE := 20.0
static var HOME := RLRewardSource.named(&"home")
static var CLOSER := RLRewardSource.named(&"closer")

class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()

@export var lamp: Node2D

@onready var moth := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var distance := 0.0


func _on_episode_begin() -> void:
	moth.position = Vector2(rng.randf_range(0.0, FIELD_SIZE), rng.randf_range(0.0, FIELD_SIZE))
	distance = moth.position.distance_to(lamp.position)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_LAMP, lamp.position - moth.position)


func _on_actions() -> void:
	moth.velocity = DIRECTIONS[act.move.value] * SPEED
	moth.move_and_slide()
	var new_distance := moth.position.distance_to(lamp.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
	if moth.position.distance_to(lamp.position) < HOME_DISTANCE:
		add_reward(1.0, HOME)
		end_episode(RL.EpisodeResult.SUCCESS)


func _heuristic() -> void:
	var to_lamp := lamp.position - moth.position
	if absf(to_lamp.x) > absf(to_lamp.y):
		act.move.value = Move.RIGHT if to_lamp.x > 0.0 else Move.LEFT
	else:
		act.move.value = Move.DOWN if to_lamp.y > 0.0 else Move.UP
```
<!-- /snippet -->

</details>

<details>
<summary>The field, which counts the moths that got home</summary>

<!-- snippet: agents.moth_field -->
```gdscript
class_name MothField
extends Node2D

@export var moths: Array[CharacterBody2D]

var homecomings := 0


func _ready() -> void:
	for moth in moths:
		RL.agent_of(moth).episode_ended.connect(_on_moth_episode_ended)


func _on_moth_episode_ended(summary: RLEpisodeSummary) -> void:
	if summary.result == RL.EpisodeResult.SUCCESS:
		homecomings += 1
```
<!-- /snippet -->

</details>

<details>
<summary>The agent without a body</summary>

<!-- snippet: agents.guess_agent -->
```gdscript
class_name GuessAgent
extends RLAgent

const HIGHEST := 9

static var HINT := RLObservationKey.scalar(&"hint", -1.0, 1.0)
static var LAST_GUESS := RLObservationKey.scalar(&"last_guess", 0.0, HIGHEST)
static var CORRECT := RLRewardSource.named(&"correct")


class Actions:
	extends RLActionSet
	var guess := RLChoice.new(HIGHEST + 1)


var act := Actions.new()

@onready var rng := RL.rng_for(self)
var secret := 0
var last_guess := 0
var hint := 0.0
var lowest := 0
var highest := HIGHEST


func _on_episode_begin() -> void:
	secret = rng.randi_range(0, HIGHEST)
	last_guess = 0
	hint = 0.0
	lowest = 0
	highest = HIGHEST


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(HINT, hint)
	obs.add(LAST_GUESS, last_guess)


func _on_actions() -> void:
	last_guess = act.guess.value
	hint = signf(secret - last_guess)
	if hint == 0.0:
		add_reward(1.0, CORRECT)
		end_episode(RL.EpisodeResult.SUCCESS)


func _heuristic() -> void:
	if hint > 0.0:
		lowest = last_guess + 1
	elif hint < 0.0:
		highest = last_guess - 1
	act.guess.value = floori((lowest + highest) / 2.0)
```
<!-- /snippet -->

</details>

---

**Next:** [Turn-based games](turn-based-games.md) · [Observations](observations.md) · [Actions](actions.md) · [Rewards](rewards.md) ·
[Behaviors and models](behaviors-and-models.md)
