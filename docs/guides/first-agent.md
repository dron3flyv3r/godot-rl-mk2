# Your first agent

Teach a player to collect a coin: build a tiny game, train it in the editor, and watch it play.

<!-- snippet: getting_started.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
```
<!-- /snippet -->

**Steps:** [make the game](#1-make-the-game-scene) · [add the agent](#2-add-the-agent) · [write its script](#3-write-the-script) ·
[play it yourself](#4-play-it-yourself) · [make the training scene](#5-make-the-training-scene) · [check it](#6-check-the-scene) ·
[train](#7-train) · [use the model](#8-use-the-trained-model)

**Reinforcement learning** (RL) teaches a program by trial and error: it tries actions, gets a reward when they go well,
and learns to pick the actions that earn the most.

## What you'll build

A game scene, and a training scene that runs 16 copies of it at once:

```text
CoinChase (Node2D)                Training (RLAcademy)
├── Field (ColorRect)             ├── Arenas (RLArenaCopies)
├── Coin (Node2D)                 ├── Camera (Camera2D)
│   └── Look (Sprite2D)           └── StopAtReward (RLStopAtReward)
└── Player (CharacterBody2D)
    ├── Shape (CollisionShape2D)
    ├── Look (Sprite2D)
    └── Agent (RLAgent2D)
```

First [install GodotRL](../../README.md#install). Training needs the .NET build of Godot.

To do the same with a game of your own, follow [Basic setup](../start/basic-setup.md).

## 1. Make the game scene

Make a **2D Scene**, rename its root to `CoinChase` and save it as `coin_chase.tscn`. Add a child with Ctrl+A.

Under `CoinChase`, add:

1. A **ColorRect** named `Field`. Set **Size** to 400 × 400 and pick a dark **Color**.
2. A **Node2D** named `Coin`.
3. A **CharacterBody2D** named `Player`. Set **Motion Mode** to **Floating**, so it has no floor and no gravity.

Under `Coin`, add:

- A **Sprite2D** named `Look`: **Texture** `icon.svg`, **Scale** 0.15, a yellow **Modulate**.

Under `Player`, add:

- A **CollisionShape2D** named `Shape`: **Shape** **New CircleShape2D**, **Radius** 12.
- A **Sprite2D** named `Look`: **Texture** `icon.svg`, **Scale** 0.2.

## 2. Add the agent

The **agent** is the node that learns: each time it decides, it looks at the game and picks what to do.

1. Select `Player` and add an **RLAgent2D** named `Agent`.
2. Right-click it > **Attach Script**. Set **Inherits** to `RLAgent2D` and **Path** to `coin_agent.gd`.
3. In the Inspector, set **Max Steps** to 100. One attempt is an **episode**, and it now ends after 100 decisions.
4. At **Behavior**, choose **New RLBehavior**. A behavior holds what agents of one kind share.
5. Click the behavior and set **Decision Period** to 4: the agent decides every 4 physics ticks, 15 times a second.
6. Click the arrow next to **Behavior** > **Save As...** and name it `coin_chaser.tres`.

## 3. Write the script

Replace everything in `coin_agent.gd` with the blocks of this step, one after another. The
[whole script](#the-whole-script) is also at the end of the page.

### Name the moves and sizes

<!-- snippet: getting_started.moves -->
```gdscript
class_name CoinAgent
extends RLAgent2D

enum Move { STAY, LEFT, RIGHT, UP, DOWN }

const DIRECTIONS: Dictionary[Move, Vector2] = {
	Move.STAY: Vector2.ZERO, Move.LEFT: Vector2.LEFT, Move.RIGHT: Vector2.RIGHT, Move.UP: Vector2.UP, Move.DOWN: Vector2.DOWN,
}
```
<!-- /snippet -->

<!-- snippet: getting_started.sizes -->
```gdscript
const FIELD_SIZE := 400.0
const SPEED := 200.0
const PICKUP_DISTANCE := 24.0
```
<!-- /snippet -->

### Say what the agent sees

<!-- snippet: getting_started.observation_key -->
```gdscript
static var TO_COIN := RLObservationKey.vector2(&"to_coin", -FIELD_SIZE, FIELD_SIZE)
```
<!-- /snippet -->

Name the coin, the player, a random generator, and the last distance to the coin:

<!-- snippet: getting_started.nodes -->
```gdscript
@export var coin: Node2D

@onready var player := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var distance := 0.0
```
<!-- /snippet -->

<!-- snippet: getting_started.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
```
<!-- /snippet -->

This **observation** is one arrow from the player to the coin. The agent knows nothing else about the game. The two
numbers are the smallest and largest value the arrow can have. More: [Observations](../systems/observations.md).

### Move the player

<!-- snippet: getting_started.actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
```
<!-- /snippet -->

<!-- snippet: getting_started.on_actions -->
```gdscript
func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
	_score()
```
<!-- /snippet -->

An **action** is what the agent does with a decision, here one of five moves. GodotRL puts the move it picked in
`act.move.value` and calls `_on_actions()`. More: [Actions](../systems/actions.md).

### Reward the agent

<!-- snippet: getting_started.reward_sources -->
```gdscript
static var COIN := RLRewardSource.named(&"coin")
static var CLOSER := RLRewardSource.named(&"closer")
```
<!-- /snippet -->

<!-- snippet: getting_started.score -->
```gdscript
func _score() -> void:
	var new_distance := player.position.distance_to(coin.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
	if distance < PICKUP_DISTANCE:
		add_reward(1.0, COIN)
		end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

A **reward** is a number that says how well things went. The agent earns a little for getting closer and 1 for reaching
the coin, which also ends the episode. More: [Rewards](../systems/rewards.md).

### Start each attempt somewhere new

<!-- snippet: getting_started.episode_begin -->
```gdscript
func _on_episode_begin() -> void:
	player.position = _random_spot()
	coin.position = _random_spot()
	distance = player.position.distance_to(coin.position)


func _random_spot() -> Vector2:
	return Vector2(rng.randf_range(0.0, FIELD_SIZE), rng.randf_range(0.0, FIELD_SIZE))
```
<!-- /snippet -->

Random places make the agent look for the coin instead of learning one route. `rng` comes from `RL.rng_for(self)`, so a
training run can be [repeated](../systems/academy-and-training.md#repeat-a-run).

### Steer it with the keyboard

<!-- snippet: getting_started.heuristic -->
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

Save the script. Select `Agent` again and set its new **Coin** field to the `Coin` node.

## 4. Play it yourself

Open `coin_chaser.tres`, set **Mode** to **Heuristic** (your code plays), and run the scene with F6.

Move with the arrow keys. When you reach the coin, the player and the coin jump to new places: a new episode began.
They also jump after about 7 seconds without the coin: that is **Max Steps**.

> [!NOTE]
> Leave **Mode** on **Heuristic**. The training scene trains copies of the behavior whatever its mode says.

## 5. Make the training scene

Make a new scene with an **RLAcademy** root named `Training`, and save it as `train_coin_chase.tscn`. The **academy**
trains the agents in its scene. Set on it:

- **Default Algorithm**: **New RLPpoConfig**. The algorithm turns rewards into better choices.
- **Time Scale**: 16, so the game runs 16 times faster while it trains.

Add three children:

1. An **RLArenaCopies** named `Arenas`: **Scene** `coin_chase.tscn`, **Play Behavior** `coin_chaser.tres`,
   **Spacing** 450. It fills the scene with copies of your game (**Copies**, 16).
2. A **Camera2D** named `Camera`: **Position** 875, 875 and **Zoom** 0.35, so you see every copy.
3. An **RLStopAtReward** named `StopAtReward`: **Reward** 1.3. Training stops when the last 100 episodes average that.
   A perfect player earns a little under 1.5.

More: [Academy and training](../systems/academy-and-training.md).

## 6. Check the scene

With the training scene open, choose **Train > Check scene**. It runs the scene for a moment with random actions, saves
nothing, and lists what it found. Fix any error before you go on.

![The Train menu: Train, Train headless, Resume, Preview model, Check scene and Training scene](images/first-agent-train-menu.png)

## 7. Train

Click **Train**, the play button beside the **Train** menu. A window opens with 16 games. The players wander at first,
and within a minute they head straight for their coins.

To watch the numbers, open the **GodotRL** tab. The **Runs** page shows your run under **Training now**:

![The Runs page while a run of a sample scene trains: the run with its Pause and Stop buttons, tiles for steps, speed and time left, and the episode reward chart](images/first-agent-training.png)

**Episode reward** climbs from about 0.1 to past 1.3. **Success rate** is the share of episodes that reached the coin.
**Stop** ends a run early and still saves its model.

When the goal is reached, training stops by itself. Close the game window when you have seen enough.

## 8. Use the trained model

A **model** is the trained agent saved as a file. On the **Runs** page, pick your run and click **Use Model…**. Check that
**Model** is **Best model** and **Behavior** names `coin_chaser.tres`, then click **Use Model**.

![The Use Model dialog for a sample run: the model, the behavior that will play it, and where the model is copied to](images/first-agent-use-model.png)

The model is copied into your project, and the behavior gets it with **Mode** set to **Inference** (the model plays).

## What you see

Run `coin_chase.tscn` again with F6. The player now collects coin after coin by itself.

## The whole script

<details>
<summary><code>coin_agent.gd</code></summary>

<!-- snippet: getting_started.whole_script -->
```gdscript
class_name CoinAgent
extends RLAgent2D

enum Move { STAY, LEFT, RIGHT, UP, DOWN }

const DIRECTIONS: Dictionary[Move, Vector2] = {
	Move.STAY: Vector2.ZERO, Move.LEFT: Vector2.LEFT, Move.RIGHT: Vector2.RIGHT, Move.UP: Vector2.UP, Move.DOWN: Vector2.DOWN,
}

const FIELD_SIZE := 400.0
const SPEED := 200.0
const PICKUP_DISTANCE := 24.0

static var TO_COIN := RLObservationKey.vector2(&"to_coin", -FIELD_SIZE, FIELD_SIZE)
static var COIN := RLRewardSource.named(&"coin")
static var CLOSER := RLRewardSource.named(&"closer")

class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()

@export var coin: Node2D

@onready var player := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var distance := 0.0


func _on_episode_begin() -> void:
	player.position = _random_spot()
	coin.position = _random_spot()
	distance = player.position.distance_to(coin.position)


func _random_spot() -> Vector2:
	return Vector2(rng.randf_range(0.0, FIELD_SIZE), rng.randf_range(0.0, FIELD_SIZE))


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)


func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
	_score()


func _score() -> void:
	var new_distance := player.position.distance_to(coin.position)
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
	if distance < PICKUP_DISTANCE:
		add_reward(1.0, COIN)
		end_episode(RL.EpisodeResult.SUCCESS)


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

**Next:** [Design the rewards of a game](design-the-rewards.md) · [Basic setup](../start/basic-setup.md) ·
[When it does not learn](when-it-does-not-learn.md)
