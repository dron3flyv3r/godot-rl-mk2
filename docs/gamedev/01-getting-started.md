# 1. Getting started

In this chapter you teach a player to collect a coin. You build a small 2D game, write one agent script, train it in
the editor, and then play the trained result. Training itself takes less than a minute.

Reinforcement learning (RL) teaches a program by trial and error: it tries actions, gets a reward when they go well, and
slowly learns to pick the actions that earn the most reward. GodotRL runs all of this inside Godot.

## What you'll build

Two scenes:

- **The game scene** (`coin_chase.tscn`): a dark field, a coin, and a player that moves left, right, up and down. An
  agent under the player decides where to move. You can play this scene with the arrow keys, and later with the
  trained model.
- **The training scene** (`train_coin_chase.tscn`): 16 copies of the game scene that train together, much faster than
  one.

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

## Before you start

You need the .NET build of Godot 4.8. Training runs in C#. A trained model also plays in the standard build and on the
web ([Shipping a model](11-shipping-a-model.md)).

1. Get the plugin, in one of these ways:
   - **From the Godot Asset Store:** download the zip and unzip it into your project folder (the one with
     `project.godot`). The files land in `addons/godot_rl`.
   - **From GitHub:** download [the repository](https://github.com/dron3flyv3r/godot-rl-mk2) and copy its
     `addons/godot_rl` folder into your project's `addons` folder.
   - **As a git submodule:** see [Install as a git submodule](../../README.md#install-as-a-git-submodule).
2. Turn the plugin on: **Project > Project Settings > Plugins**, tick **GodotRL**. A **GodotRL** tab appears at the top
   of the editor, and a **Train** menu at the top right.
3. If your project has no `.csproj` file yet, make one: **Project > Tools > C# > Create C# solution**.
4. Open the `.csproj` file in a text editor and add these lines inside `<Project>`. They build the training core as a
   library of its own, always optimized. Without them the build fails with "Duplicate 'GodotRLExtension' attribute".

<!-- snippet: install.csproj_core -->
```xml
<ItemGroup>
  <Compile Remove="addons/godot_rl/core/**" />
  <ProjectReference Include="addons/godot_rl/core/GodotRL.Core.csproj" />
</ItemGroup>
```
<!-- /snippet -->

5. Build the C# project with the **Build** button (the hammer at the top right of the editor). Build again after you
   update the plugin. Without the editor, build and import from a terminal instead
   ([Training](06-training.md#5-start-check-and-stop-a-run) shows the two commands).

## Steps

### 1. Make the game scene

Make a new scene with a **Node2D** root named `CoinChase`, and save it as `coin_chase.tscn`. Add these children:

- **Field**: a **ColorRect**. Set **Size** to 400 × 400 and pick a dark **Color**. This is where the game happens.
- **Coin**: a **Node2D**. Give it a **Sprite2D** child named `Look`, with `icon.svg` as **Texture**, **Scale** 0.15 and
  a yellow **Modulate**, so you can see it.
- **Player**: a **CharacterBody2D** with **Motion Mode** set to **Floating** (it moves in all four directions, with no
  gravity). Give it a **CollisionShape2D** child named `Shape` with a **CircleShape2D** of **Radius** 12, and a
  **Sprite2D** child named `Look` with `icon.svg` and **Scale** 0.2.

Nothing here knows about RL yet. The agent comes next.

### 2. Add the agent

An agent is the node that learns: each time it decides, it looks at the game and picks what to do.

1. Select **Player** and add a child node of type **RLAgent2D**. Name it `Agent`. An agent sits under the node it
   controls and moves along with it; its script moves the player.
2. Right-click **Agent** > **Attach Script**. Set **Inherits** to `RLAgent2D` and **Path** to `coin_agent.gd`, then
   click **Create**. You write the script in step 3.
3. In the Inspector, set **Max Steps** to 100. An episode is one attempt, from start to end; this one ends after 100
   decisions if the player has not reached the coin.
4. Next to **Behavior**, choose **New RLBehavior**. A behavior is what all agents of one kind share: whether they train
   or play, the model they play, and how often they decide.
5. Click the new behavior to open it. Set **Decision Period** to 4: the agent decides every 4 physics ticks (15 times a
   second) and repeats its move in between.
6. Save the behavior as a file: click the arrow next to **Behavior** > **Save As...** and name it `coin_chaser.tres`.
   The file name becomes the behavior's name, and the editor can later put the trained model into this file.

![The Inspector of an agent, with its Behavior, Max Steps, Step Penalty and Decision Period (the sample's values)](images/01-inspector-agent.png)

### 3. Write the agent script

Open `coin_agent.gd` and replace its text, part by part. The whole script is at the end of this step.

The script starts with its class, the five moves the player can make, and the size of the field:

<!-- snippet: getting_started.header -->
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
```
<!-- /snippet -->

The agent needs the coin, the player body above it, and a random number generator. `RL.rng_for(self)` gives a
generator seeded from the training run, so a run can be repeated exactly by
[using its seed again](06-training.md#1-know-what-the-academy-does):

<!-- snippet: getting_started.nodes -->
```gdscript
@export var coin: Node2D

@onready var player := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var distance := 0.0
```
<!-- /snippet -->

#### What the agent sees

An observation is what the agent sees when it decides. Here it is one arrow: from the player to the coin. Declare it
once, as a key with a name and a range:

<!-- snippet: getting_started.observation_key -->
```gdscript
static var TO_COIN := RLObservationKey.vector2(&"to_coin", -FIELD_SIZE, FIELD_SIZE)
```
<!-- /snippet -->

Then write it every time the agent decides. GodotRL scales each value from the key's range to -1..1, which is what
training works best with. Pick a range that holds every value the game can make; the scene check warns about a value
outside it.

<!-- snippet: getting_started.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
```
<!-- /snippet -->

#### What the agent can do

An action is what the agent does with a decision: here, one of the five moves. Declare the actions as fields of an inner
class that extends `RLActionSet`, and keep one instance of it in the agent. `RLChoice.from_enum(Move)` makes one choice
per member of the enum. The agent finds the set by its type; the name `act` is up to you.

<!-- snippet: getting_started.actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
```
<!-- /snippet -->

GodotRL writes the chosen move into `act.move.value` and then calls `_on_actions()`. Apply it to the game there:

<!-- snippet: getting_started.on_actions -->
```gdscript
func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
	_score()
```
<!-- /snippet -->

#### What the agent gets for it

A reward is a number that says how well things went. The agent learns to collect as much reward as it can over an
episode. Give each kind of reward a source, so you can tell them apart in the editor:

<!-- snippet: getting_started.reward_sources -->
```gdscript
static var COIN := RLRewardSource.named(&"coin")
static var CLOSER := RLRewardSource.named(&"closer")
```
<!-- /snippet -->

The agent earns a little for every move that brings it closer to the coin, and 1 for reaching it. Reaching the coin also ends
the episode as a success:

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

#### How each episode starts

`_on_episode_begin()` runs before every episode. Put the player and the coin in new random places, so the agent learns
to find the coin anywhere:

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

#### Playing it yourself

`_heuristic()` fills the actions from your keyboard. It lets you check the game before any training:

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

#### The whole script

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

Save the script. Select **Agent** again: the Inspector now has a **Coin** field. Set it to the **Coin** node.

### 4. Try it with the keyboard

1. Open `coin_chaser.tres` and set **Mode** to **Heuristic**.
2. Run the game scene (**Run Current Scene**, F6).
3. Move with the arrow keys. When you reach the coin, the player and the coin jump to new places: a new episode began.

Leave **Mode** on **Heuristic**. The training scene trains a copy of the behavior, whatever its mode.

### 5. Make the training scene

The Academy trains every agent in its scene. One agent learns slowly; many copies of the game learn together, much
faster.

1. Make a new scene with an **RLAcademy** root named `Training`, and save it as `train_coin_chase.tscn`.
2. In the Inspector, next to **Default Algorithm**, choose **New RLPpoConfig**. The algorithm is the method that turns
   rewards into a better policy, the part of the agent that picks its actions. PPO's defaults work well here.
3. Set **Time Scale** to 16: the game runs 16 times faster while it trains.
4. Add a child of type **RLArenaCopies** named `Arenas`. Set **Scene** to `coin_chase.tscn`, **Play Behavior** to
   `coin_chaser.tres` and **Spacing** to 450. Keep **Copies** at 16. When the scene runs, it fills itself with 16 copies
   of the game, and all their agents train as one behavior.
5. Add a **Camera2D** named `Camera` at **Position** (875, 875) with **Zoom** 0.35, so the window shows every copy.
6. Add a child of type **RLStopAtReward** named `StopAtReward`, and set its **Reward** to 1.3. Training stops once the
   last 100 episodes (the Academy's **Progress Episodes**) average a reward of 1.3. A perfect player earns a little under
   1.5 on average. Without a stop condition, training runs until **Total Steps**.

![The Inspector of an RLAcademy: Total Steps, Time Scale, Seed, Default Algorithm, Runs Folder](images/01-inspector-academy.png)

### 6. Check the scene

With `train_coin_chase.tscn` open, open the **Train** menu and choose **Check scene**. GodotRL runs the scene for a
moment with random actions, writes nothing, and reports what it found.

![The Train menu: Train, Train headless, Resume, Preview model, Check scene and Training scene](images/01-train-menu.png)

A passed check lists the agents, the behavior with its algorithm, observations and actions, and how many ticks ran:

![A passed scene check (shown for a sample scene with 16 agents)](images/01-check-scene.png)

If a line has a warning or an error, the dialog says how to fix it. [Troubleshooting](12-troubleshooting.md) lists the
common ones.

### 7. Train

With `train_coin_chase.tscn` open, click **Train** (the play button right of the **Train** menu). A game window opens
with the 16 copies, at 16 times normal speed. At first the players move at random. Within a minute they head straight
for their coins.

While it trains, a chip left of the **Train** menu shows the behavior, its speed and how far it is. To watch the run,
open the **GodotRL** tab. Its **Runs** page lists the run under **Training now**, and the run opens beside the list:

![The Runs page while a run trains: Training now in the list, the run's header with Pause and Stop, tiles for steps, speed and time left, and the episode reward chart](images/01-live-training.png)

- The header shows **Training** with how far the run is. **Pause** freezes the game, and **Stop** ends the run and saves its model.
- The tiles show **Steps** (done of **Total Steps**), **Speed**, **Elapsed**, **Time left** and **Updates**.

- **Episode reward** is the mean reward per episode. Here it climbs from about 0.2 to past 1.3.
- **Success rate** is the share of episodes that ended in success: reaching the coin.
- **Updates** counts how often training improved the policy from what the agents did.

When the reward goal is reached, training stops and the chip says so. The agents in the window keep playing what they
learned. Close the window when you have seen enough.

![The chip after training: Goal reached, with the best reward](images/01-run-finished.png)

Each training run is saved in a run folder: its settings, its charts, its checkpoints and its model. A model is the
trained policy as a file (`.rlmodel`) that agents can play.

### 8. Play the trained model

1. Open the **GodotRL** tab's **Runs** page and click your run in the list (clicking the chip opens it there too). Then
   click **Use Model…** in the run's header.

   ![A run on the Runs page, with its Use Model, Export and Resume buttons](images/01-use-model.png)

2. The dialog copies the run's best model into your project. Check that **Model** is **Best model** and **Behavior**
   names `coin_chaser.tres`, and click **Use Model**. The behavior's **Mode** becomes **Inference** and its **Model** the
   new file. **Copied to** shows where the file goes.

   ![The Use Model dialog: the model, the behavior that will play it, and where the model is copied to](images/01-use-model-dialog.png)

3. Open `coin_chase.tscn` and run it (F6). The player now goes for the coin on its own, at normal speed.

## What you see

- The Inspector of `coin_chaser.tres` shows **Mode: Inference** and the model file.
- The **Runs** page keeps every run, with its charts, for as long as its folder exists (`user://runs` by default).
- The game scene plays the model without the Academy, so it runs in any build of your game.

## Next

- [Agents](02-agents.md): agents in 2D and 3D, and the settings every agent has.
- [Observations and sensors](03-observations-and-sensors.md): more ways for an agent to see its world.
- [Training](06-training.md): the Academy, the algorithm and the training scene in depth.
