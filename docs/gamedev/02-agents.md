# 2. Agents

In this chapter you learn what an agent node is, where it sits in your scene, what it does on every physics tick, and
which settings every agent has. You also share one behavior between several agents and choose how often they decide.

An agent is the node that learns: each time it decides, it looks at the game and picks what to do. You met one in
[Getting started](01-getting-started.md). Here you look at it from the outside.

## What you'll build

A field with three moths. Each moth flies to a lamp in the middle. All three agents play one behavior file, and one of
them decides more often than the others. The same moth is also made in 3D, and a last agent without a body guesses a
number.

```text
MothField (Node2D)
├── Field (ColorRect)
├── Lamp (Node2D)
│   └── Look (Sprite2D)
├── Moth1 (CharacterBody2D)
│   ├── Shape (CollisionShape2D)
│   ├── Look (Sprite2D)
│   └── Agent (RLAgent2D)
├── Moth2 (CharacterBody2D)   the same as Moth1
└── Moth3 (CharacterBody2D)   the same as Moth1
```

## Before you start

You need the plugin on and the C# project built, as in [Getting started](01-getting-started.md#before-you-start).
Training itself comes in [Training](06-training.md). This chapter plays the moths with a script of your own, so you can
watch them without training anything.

## Steps

### 1. Pick the agent node

GodotRL has three agent nodes. They have the same settings and the same functions. They differ only in their base node:

| Node | Base | Use it for |
|---|---|---|
| `RLAgent2D` | `Node2D` | a game in 2D |
| `RLAgent3D` | `Node3D` | a game in 3D |
| `RLAgent` | `Node` | a game with no place in space: cards, a menu, a puzzle |

The 2D and 3D agents have a position. Whatever you put under them, such as a [sensor](03-observations-and-sensors.md),
follows the body the agent sits under. An `RLAgent` has no position, so nothing under it follows anything.

To make an agent, add one of these nodes to your scene and give it a script that extends it
(**Right-click > Attach Script**, with **Inherits** set to the node's name).

### 2. Put the agent under its body

An agent sits under the node it controls. For a moth, that is a `CharacterBody2D`:

```text
Moth1 (CharacterBody2D)
├── Shape (CollisionShape2D)
├── Look (Sprite2D)
└── Agent (RLAgent2D)
```

The agent's script reaches its body with `get_parent()`. The other way round, game code that holds the body (a
collision, an `Area2D` that was entered) finds the agent with `RL.agent_of(body)`. This works when the agent is a
direct child of a physics body or an area. [Reward areas](05-rewards-and-episodes.md#2-let-the-areas-pay) find agents
the same way.

### 3. Write the agent

The moth script has the same parts as the coin script in chapter 1. It starts with its class, its moves, and the keys
it declares once:

<!-- snippet: agents.header -->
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
```
<!-- /snippet -->

The actions are one choice, as before:

<!-- snippet: agents.actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
```
<!-- /snippet -->

The agent needs the lamp it flies to, and its body. The `lamp` field is an `@export`, so you set it in the Inspector:
select **Agent** and drag the **Lamp** node into **Lamp**.

<!-- snippet: agents.body -->
```gdscript
@export var lamp: Node2D

@onready var moth := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var distance := 0.0
```
<!-- /snippet -->

The rest of the script fills in the functions the agent calls. You override the ones you need and leave the others out:

<!-- snippet: agents.hooks -->
```gdscript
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

These are all the functions an agent can override:

| Function | When it runs | More |
|---|---|---|
| `_on_episode_begin()` | when a new episode starts: put the game in its start state | [Rewards and episodes](05-rewards-and-episodes.md) |
| `_collect_observations(obs)` | at each decision: write what the agent sees | [Observations and sensors](03-observations-and-sensors.md) |
| `_write_action_mask()` | at each decision: forbid actions | [Actions](04-actions.md) |
| `_on_actions()` | after a decision, and in between while **Repeat Actions** is on: do what the agent chose | [Actions](04-actions.md) |
| `_heuristic()` | at each decision in Heuristic mode: choose the actions yourself | [Getting started](01-getting-started.md) |
| `_on_episode_ended(summary)` | when an episode ends, with how it went | [Rewards and episodes](05-rewards-and-episodes.md) |

The moth also steers itself in `_heuristic()`: it flies to the lamp along the longer axis. A script that plays the
agent is the quickest way to see that a scene works, before any training.

The 3D moth is the same script on an `RLAgent3D`. Its body is a `CharacterBody3D`, it observes a `Vector3`, and its moves
are left, right, forward and back:

<!-- snippet: agents.header_3d -->
```gdscript
class_name MothAgent3D
extends RLAgent3D

enum Move { STAY, LEFT, RIGHT, FORWARD, BACK }

const DIRECTIONS: Dictionary[Move, Vector3] = {
	Move.STAY: Vector3.ZERO, Move.LEFT: Vector3.LEFT, Move.RIGHT: Vector3.RIGHT, Move.FORWARD: Vector3.FORWARD, Move.BACK: Vector3.BACK,
}

const FIELD_SIZE := 10.0
const SPEED := 3.0
const HOME_DISTANCE := 0.5

static var TO_LAMP := RLObservationKey.vector3(&"to_lamp", -FIELD_SIZE, FIELD_SIZE)
static var HOME := RLRewardSource.named(&"home")
```
<!-- /snippet -->

<!-- snippet: agents.body_3d -->
```gdscript
@export var lamp: Node3D

@onready var moth := get_parent() as CharacterBody3D
```
<!-- /snippet -->

### 4. Know what the agent does each tick

An agent works once per physics tick, after all of your own `_physics_process` code has run. On every tick it does this,
in this order:

1. **Close the step.** A step is the time between two decisions. If the decision period has passed, or you asked for
   the end of the episode, the agent closes the step: it takes the reward you added, subtracts **Step Penalty**, checks
   **Max Steps**, and runs the components' `on_step`. If the episode ends here, `_on_episode_ended()` runs.
2. **Begin an episode** if none is running: `_on_episode_begin()`.
3. **Decide**, when a decision is due. The agent first writes its observations (its sensors first, then
   `_collect_observations()`), then forbids actions (`_write_action_mask()`), then the behavior's mode picks the
   actions: `_heuristic()` in **Heuristic**, the trained model in **Inference**, the trainer in **Train**.
4. **Act.** `_on_actions()` runs on the tick of a decision, and on the ticks in between while **Repeat Actions** is on.

A new episode begins on the same tick that the last one ended, so the agent never sits idle between episodes.

### 5. Set the agent up

Select the agent. The Inspector shows these settings, below the ones your script exports:

![The Inspector of an agent: Behavior, Max Steps, Step Penalty, Override Decision Period, Decision Period, Override Repeat Actions, Repeat Actions and Components (shown for a sample agent)](images/02-inspector-agent-period.png)

| Setting | Default | What it does |
|---|---|---|
| **Behavior** | none | The `RLBehavior` this agent plays ([step 6](#6-share-one-behavior-between-agents)). Without one, the agent plays its `_heuristic()`. |
| **Max Steps** | 0 | Ends the episode after this many decisions (0 to 100000). 0 means no limit. The episode ends as truncated, not as a success or a failure. |
| **Step Penalty** | 0 | Subtracted from the reward at every decision (0 to 1). It pays the reward source `step_penalty`, so you see it apart from your own rewards. Use it to make the agent hurry. |
| **Override Decision Period** and **Decision Period** | off, 1 | How many physics ticks pass between decisions, 1 to 100 ([step 7](#7-choose-how-often-an-agent-decides)). |
| **Override Repeat Actions** and **Repeat Actions** | off, on | Whether `_on_actions()` runs between decisions too ([step 7](#7-choose-how-often-an-agent-decides)). |
| **Components** | empty | Small reusable pieces that run with the agent ([step 8](#8-add-a-component)). |

**Max Steps** counts decisions, not physics ticks. With a **Decision Period** of 4, a **Max Steps** of 100 ends the
episode after 400 physics ticks.

### 6. Share one behavior between agents

A behavior is what all agents of one kind share: whether they train or play, the model they play, and how often they
decide. It is a resource, usually a `.tres` file. An agent joins a behavior when its **Behavior** field points to it.

In the moth scene, all three agents point to `moths.tres`:

![The Inspector of a behavior: Behavior Name, Mode, Model, Deterministic, Decision Period, Repeat Actions, Override Algorithm and Algorithm (shown for a sample behavior)](images/02-inspector-behavior-period.png)

Agents that share a behavior file share one policy. The policy is the part of the agent that picks its actions. While
you train, the moths' experience goes to the same learner, so you collect more experience in the same time. When the
moths play a model, they all play the same one.

- **The name** of a behavior is its **Behavior Name**, or the name of its file when that is empty. The scene check
  lists agents and behaviors by that name.
- **Agents of one behavior must see the same number of values.** An agent that observes a different number is refused
  with [`agent.shape_differs`](12-troubleshooting.md#agent) ("It observes 3 values; its behavior's rows have 2.").
  Give agents that see different things their own behavior file.
- **Two different behavior files with one name** are an error when they train ([`behavior.duplicate_name`](12-troubleshooting.md#behavior)). Give one of
  them another **Behavior Name**.

To share a behavior between scenes, save it as a file and point every agent to that file, as the moth scene does.

A behavior also has a **Network** field, below **Algorithm**. Empty, the algorithm picks a network that suits most
games. [Change the network](10-change-the-network.md) shows how to pick another one or write your own.

### 7. Choose how often an agent decides

**Decision Period** is how many physics ticks pass between two decisions. By default Godot runs 60 physics ticks per
second, so a period of 4 means 15 decisions per second. A period of 1 decides on every tick. The samples use 4.

**Repeat Actions** says what happens between two decisions. While it is on, `_on_actions()` runs on every tick, with the
actions of the last decision. That suits movement: the moth keeps flying. While it is off, `_on_actions()` runs only on
the tick of a decision. That suits one-shot actions such as a jump or a shot.

Both settings exist twice: on the behavior and on each agent. The behavior's value is the default for all its agents.
An agent uses its own value only when you turn its override on:

| Override Decision Period | Decision Period of the agent |
|---|---|
| off | read-only; shows the behavior's value, with the behavior's name |
| on | the agent's own value |

**Override Repeat Actions** and **Repeat Actions** work the same way. In the moth scene the behavior's **Decision
Period** is 4. `Moth3` has **Override Decision Period** on and a **Decision Period** of 2, so it decides twice as often
as the other two. When you change the behavior's period later, `Moth1` and `Moth2` follow and `Moth3` does not.

Keep the periods of the agents of one behavior equal when you train them. An agent with its own period trains the same
policy on a different rhythm. The scene check warns about it
([`training.mixed_decision_periods`](12-troubleshooting.md#training)):

```text
The agents of behavior 'moths' decide every 4 and every 2 physics ticks (repeating actions: True and True); the model
records no decision conditions.
```

For an agent that should decide at another rate, make another behavior file.

### 8. Add a component

A component is a small resource with a job, which runs with the agent and can be shared between scenes. It extends
`RLAgentComponent` and overrides `on_episode_begin(agent)` or `on_step(agent)`. This one ends the episode as a failure
when the agent leaves the field:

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

To add it, select an agent, open **Components** in the Inspector, click **Add Element**, and choose **New LeaveFieldEnd**.
Each agent runs its own copy of the component, so one resource in the scene file can sit in the list of all three
moths. `on_step` runs when the step closes (step 1 of [the tick](#4-know-what-the-agent-does-each-tick)), so an episode
ended there ends on that same tick.

### 9. React to an episode from outside

The agent has a signal, `episode_ended(summary)`, that fires after `_on_episode_ended()`. The summary holds the
episode's reward, its length in decisions and its result. Anything in your game can connect to it. The field counts how
many moths reached the lamp:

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

### 10. Make an agent without a body

A game with no body to move has no use for a position. This agent extends `RLAgent` and guesses a number from 0 to 9. It
sees the last hint (the secret number is lower, higher, or the same) and its last guess, and it gets a reward when it is
right. `RLChoice.new(10)` is a choice of ten numbered options; [Actions](04-actions.md) explains the choice types.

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

Its `_heuristic()` halves the range after every hint, so it finds any number in at most four guesses. A trained agent
has to learn that for itself.

## What you see

- Run `moths.tscn` with the behavior's **Mode** on **Heuristic**. The three moths fly to the lamp along a straight
  line, jump to a new place when they arrive, and start again. The third moth changes direction more often.
- The Inspector of `Moth3`'s agent shows **Override Decision Period** ticked and **Decision Period** editable. The
  other two show it read-only, with the behavior's value.
- If you train a scene that copies `moths.tscn` ([Training](06-training.md)), its scene check lists the agents of the
  `moths` behavior and warns about the third moth's period.

## Next

- [Observations and sensors](03-observations-and-sensors.md): what the agent sees, and nodes that see for it.
- [Actions](04-actions.md): what the agent can do, and how to forbid some of it.
- [Rewards and episodes](05-rewards-and-episodes.md): when an episode starts and ends, and what pays.
