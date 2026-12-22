# Basic setup

The steps every project takes to train an agent, whatever the game. The heart of it is what the agent sees and what it does:

<!-- snippet: basic_setup.see_and_do -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
	obs.add(FROM_CENTER, player.position)


func _on_actions() -> void:
	player.velocity = act.move * SPEED
	player.move_and_slide()
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Build:** [set up the scene](#1-set-up-the-scene) · [let the agent see](#2-say-what-the-agent-sees) · [let it act](#3-say-what-the-agent-does) · [reward it and end the attempt](#4-reward-the-agent-and-end-the-episode) · [reset the game](#5-reset-the-game)
- **Try:** [play it yourself](#6-play-it-yourself)
- **Train:** [make the training scene](#7-make-the-training-scene) · [check it](#8-check-the-scene) · [train](#9-train) · [use the model](#10-use-the-trained-model)
- **Fix a problem:** [common problems](#fix-a-problem)

Reinforcement learning (RL) teaches a program by trial and error: it tries actions, gets a reward when they go well, and
learns to pick the actions that earn the most. The example is one small game, a player that collects a coin. The same
ten steps work for any game.
[Your first agent](../guides/first-agent.md) builds a game like it click by click.

Before the first step, [install GodotRL](../../README.md#install). Training needs the .NET build of Godot.

Do not skip the `.csproj` lines there: without them the build fails with "Duplicate 'GodotRLExtension' attribute". After
you update the plugin, build the C# project again.

---

## 1. Set up the scene

Put your game under an `RLEnvironment`, and the agent directly under the body it controls:

```text
Collect (Node2D)                  ← extends RLEnvironment
├── Field (ColorRect)             ← Position -130, -130, Size 260 × 260
├── Coin (Node2D)                 ← Position 0, -100
│   └── Look (Sprite2D)
├── Player (CharacterBody2D)      ← Motion Mode: Floating
│   ├── Shape (CollisionShape2D)
│   ├── Look (Sprite2D)
│   └── Agent (RLAgent2D)         ← extends RLAgent2D
└── Camera (Camera2D)
```

The **agent** is the node that learns. The **environment** is the root of your game: it puts the game back to its start.

Attach a script to each: `collect_arena.gd` on the root, which extends `RLEnvironment`, and `collect_agent.gd` on
**Agent**, which extends `RLAgent2D`. The next steps fill them in. They leave out small helpers such as `touches_coin()`
and `random_spot()`: if a step does not run yet, paste the whole scripts from
[the complete example](#the-complete-example).

On **Agent**, set these in the Inspector:

- **Max Steps**: 100. One attempt is an **episode**, and this ends it after 100 decisions.
- **Behavior**: **New RLBehavior**. A behavior holds what agents of one kind share.
- In the behavior, set **Mode** to **Heuristic** (you play) and **Decision Period** to 4 (the agent decides every 4
  physics ticks).
- Save the behavior as `collector.tres`, with **Save As...** in the arrow menu next to **Behavior**. The file name is
  the behavior's name.

More: [agents](../systems/agents.md) and [behaviors and models](../systems/behaviors-and-models.md).

## 2. Say what the agent sees

In the agent's script, name each thing it should see, with the smallest and largest value it can have:

<!-- snippet: basic_setup.keys -->
```gdscript
const VIEW := 300.0

static var TO_COIN := RLObservationKey.vector2(&"to_coin", -VIEW, VIEW)
static var FROM_CENTER := RLObservationKey.vector2(&"from_center", -VIEW, VIEW)
```
<!-- /snippet -->

Then write the values:

<!-- snippet: basic_setup.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
	obs.add(FROM_CENTER, player.position)
```
<!-- /snippet -->

These are the **observations**. The agent knows nothing about the game except what you write here. Ask yourself: could
you play the game from these numbers alone? Here the answer is yes, with an arrow to the coin and your place on the
field.

`coin` and `player` are ordinary references:

<!-- snippet: basic_setup.nodes -->
```gdscript
@export var coin: Node2D

@onready var player := get_parent() as CharacterBody2D
```
<!-- /snippet -->

Save the script, then set **Coin** in the agent's Inspector to the **Coin** node.

More: [observations](../systems/observations.md) and [sensors](../systems/sensors.md), which observe for you.

## 3. Say what the agent does

Declare the **actions** as fields of a class that extends `RLActionSet`, and keep one instance in the agent:

<!-- snippet: basic_setup.actions -->
```gdscript
const SPEED := 200.0

class Actions:
	extends RLActionSet
	var move := Vector2.ZERO    # two numbers, each -1 to 1


var act := Actions.new()
```
<!-- /snippet -->

Then move your game with them:

<!-- snippet: basic_setup.on_actions -->
```gdscript
func _on_actions() -> void:
	player.velocity = act.move * SPEED
	player.move_and_slide()
```
<!-- /snippet -->

GodotRL fills in `act` and calls `_on_actions()`. The values come from your keyboard, from training or from a trained
model, and the game code is the same for all three.

More: [actions](../systems/actions.md), for buttons and lists of choices.

## 4. Reward the agent and end the episode

In the environment's script, name the field's sizes, the reward and the nodes:

<!-- snippet: basic_setup.arena_values -->
```gdscript
const FIELD_HALF := 130.0
const COIN_DISTANCE := 100.0
const TOUCH_DISTANCE := 24.0

static var COIN := RLRewardSource.named(&"coin")

@onready var player := $Player as CharacterBody2D
@onready var coin := $Coin as Node2D
@onready var rng := RL.rng_for(self)
```
<!-- /snippet -->

Then say when the attempt is over and what it was worth:

<!-- snippet: basic_setup.end -->
```gdscript
func _physics_process(_delta: float) -> void:
	if touches_coin():
		RL.add_reward(player, 1.0, COIN)
		end_episode_all(RL.EpisodeResult.SUCCESS)
	elif is_off_field():
		end_episode_all(RL.EpisodeResult.FAILURE)
```
<!-- /snippet -->

A **reward** is a number that says how well things went. The coin pays 1, and leaving the field pays nothing.
`RL.add_reward()` finds the agent under `player`, and `end_episode_all()` ends the attempt of every agent in the
environment.

> [!WARNING]
> Pay the reward before you end the episode. `SUCCESS` and `FAILURE` only count wins for the charts; the agent learns
> from rewards alone.

**Max Steps** is the other way an episode ends: a time limit that needs no code.

<details>
<summary><b>Read more:</b> what to reward in your own game</summary>

Start with one reward for the thing you want, such as the coin, the goal or a finished lap. An agent that moves at random
must be able to reach it now and then, or it never learns that it exists. If it can't, also pay small rewards for getting
closer, or make the task easier at first with a [curriculum](../systems/curriculum.md).

</details>

More: [rewards](../systems/rewards.md).

## 5. Reset the game

Override `_on_reset()` in the environment and put back everything that changed:

<!-- snippet: basic_setup.reset -->
```gdscript
func _on_reset() -> void:
	player.position = Vector2.ZERO
	player.velocity = Vector2.ZERO
	coin.position = random_spot()
```
<!-- /snippet -->

GodotRL calls it before every episode, including the first. Placing the coin at random makes the agent look for it
instead of learning one route.

> [!WARNING]
> Reset speeds, timers, health and spawned nodes too, not only positions.

More: [environments and episodes](../systems/environments-and-episodes.md).

## 6. Play it yourself

Fill in the actions from your keyboard:

<!-- snippet: basic_setup.heuristic -->
```gdscript
func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
```
<!-- /snippet -->

With the behavior's **Mode** on **Heuristic**, run the game scene (F6). Check these before you train:

- The player moves with the arrow keys.
- Touching the coin starts a new episode: the player jumps back to the middle and the coin moves.
- Walking off the field does the same.
- Standing still does the same after **Max Steps**, here about 7 seconds.

A game you can't win with these actions is a game the agent can't learn.

## 7. Make the training scene

Make a second scene with an `RLAcademy` as its root:

```text
Training (RLAcademy)              ← Default Algorithm: New RLPpoConfig, Time Scale: 16
├── Arenas (RLArenaCopies)        ← Scene: collect.tscn, Play Behavior: collector.tres
├── Camera (Camera2D)
└── StopAtReward (RLStopAtReward) ← Reward: 0.9
```

The **academy** trains the agents in its scene. `RLArenaCopies` fills the scene with copies of your game, so the agent
learns from all of them at once. Keep **Copies** at 16, set **Spacing** to 400 so they don't overlap, and place the
camera so you see them (**Position** 600, 600 and **Zoom** 0.4).

The **algorithm** is the method that turns rewards into better choices; PPO's default settings are a good start.
`RLStopAtReward` ends training when recent episodes average this reward. Here 0.9 means that about 9 of 10 attempts reach
the coin.

Leave the behavior's **Mode** on **Heuristic**. The copies train whatever it says, and your game scene stays playable.

More: [academy and training](../systems/academy-and-training.md) and [algorithms](../systems/algorithms.md).

## 8. Check the scene

With the training scene open, choose **Train > Check scene**. It runs the scene for a moment with random actions and
lists what it found. Fix every error and warning, then go on.

## 9. Train

Click **Train**, the play button beside the **Train** menu. A game window opens with the copies, and the players go from
wandering to heading for their coins. This example reaches its goal in less than a minute.

To watch the numbers, open the **GodotRL** tab and its **Runs** page. **Episode reward** should climb. When it reaches
the goal, training stops and saves a **model**: the trained agent as a file.

## 10. Use the trained model

On the **Runs** page, pick your run and click **Use Model…**. In the dialog, check that **Behavior** is your
`collector.tres`, then click **Use Model**.

The model is copied into your project, and the behavior gets it with **Mode** set to **Inference**. Run the game scene
again (F6): the player now collects coins by itself.

## The complete example

<details>
<summary><code>collect_agent.gd</code></summary>

<!-- snippet: basic_setup.whole_agent -->
```gdscript
class_name CollectAgent
extends RLAgent2D
## Under the player's body: what it sees, what it does, and how you play it yourself.

const VIEW := 300.0

static var TO_COIN := RLObservationKey.vector2(&"to_coin", -VIEW, VIEW)
static var FROM_CENTER := RLObservationKey.vector2(&"from_center", -VIEW, VIEW)

const SPEED := 200.0

class Actions:
	extends RLActionSet
	var move := Vector2.ZERO    # two numbers, each -1 to 1


var act := Actions.new()

@export var coin: Node2D

@onready var player := get_parent() as CharacterBody2D


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
	obs.add(FROM_CENTER, player.position)


func _on_actions() -> void:
	player.velocity = act.move * SPEED
	player.move_and_slide()


func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
```
<!-- /snippet -->

</details>

<details>
<summary><code>collect_arena.gd</code></summary>

<!-- snippet: basic_setup.whole_arena -->
```gdscript
class_name CollectArena
extends RLEnvironment
## The root of the game scene: reaching the coin wins, leaving the field loses.

const FIELD_HALF := 130.0
const COIN_DISTANCE := 100.0
const TOUCH_DISTANCE := 24.0

static var COIN := RLRewardSource.named(&"coin")

@onready var player := $Player as CharacterBody2D
@onready var coin := $Coin as Node2D
@onready var rng := RL.rng_for(self)


func _physics_process(_delta: float) -> void:
	if touches_coin():
		RL.add_reward(player, 1.0, COIN)
		end_episode_all(RL.EpisodeResult.SUCCESS)
	elif is_off_field():
		end_episode_all(RL.EpisodeResult.FAILURE)


func _on_reset() -> void:
	player.position = Vector2.ZERO
	player.velocity = Vector2.ZERO
	coin.position = random_spot()


func touches_coin() -> bool:
	return player.position.distance_to(coin.position) < TOUCH_DISTANCE


func is_off_field() -> bool:
	return maxf(absf(player.position.x), absf(player.position.y)) > FIELD_HALF


func random_spot() -> Vector2:
	return Vector2.from_angle(rng.randf() * TAU) * COIN_DISTANCE
```
<!-- /snippet -->

</details>

---

# Fix a problem

## The player moves by itself when you play

The behavior's **Mode** is **Train** or **Inference**. With **Train** and no academy, the agent moves at random, and the
Output panel says so (`agent.random_without_training`). Set **Mode** to **Heuristic**.

## The game never resets

The environment's script must be on a node **above** the agent, usually the root. An environment beside the agent never
resets.

## There is no reward

`RL.add_reward(player, ...)` finds the agent only when it is **directly** under `player`.

## Training runs but the reward stays low

Play the game yourself first ([step 6](#6-play-it-yourself)). Then check that the agent sees what it needs to
([step 2](#2-say-what-the-agent-sees)) and that it can reach the reward by chance
([step 4](#4-reward-the-agent-and-end-the-episode)). [Editor and debugging](../systems/editor-and-debugging.md) shows
how to look at what one agent sees and earns.

---

**Next:** [Agents](../systems/agents.md) · [Observations](../systems/observations.md) · [Rewards](../systems/rewards.md) · [Academy and training](../systems/academy-and-training.md)
