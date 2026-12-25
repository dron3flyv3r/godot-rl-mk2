# Environments and episodes

`RLEnvironment` puts your game back to its start before each **episode** (one attempt by the agent).

<!-- snippet: environments.reset -->
```gdscript
func _on_reset() -> void:
	player.position = Vector2.ZERO
	player.velocity = Vector2.ZERO
	coin.position = random_spot()
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [add an environment](#add-an-environment) · [reset the game](#reset-the-game) · [win or lose](#win-or-lose) · [end from another script](#end-from-another-script)
- **Advanced:** [cut an episode short](#cut-an-episode-short) · [let several agents play together](#let-several-agents-play-together) · [count wins](#count-wins)
- **Fix a problem:** [`_on_reset()` never runs](#_on_reset-never-runs) · [`end_episode()` does nothing](#rlend_episode-does-nothing) · [one agent ended, but nothing resets](#one-agent-ended-but-nothing-resets)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Add an environment

Put a script that extends `RLEnvironment` on the root of your game scene, with the agent somewhere below it:

```text
Island (Node2D)               ← extends RLEnvironment
├── Coin (Node2D)
└── Player (CharacterBody2D)
    └── Agent (RLAgent2D)
```

The agent finds the environment by itself when the scene starts.

> [!NOTE]
> You don't need an `RLAcademy`. Episodes and resets also work when you play the game yourself.

## Reset the game

Override `_on_reset()` and put everything back where it starts:

<!-- snippet: environments.reset -->
```gdscript
func _on_reset() -> void:
	player.position = Vector2.ZERO
	player.velocity = Vector2.ZERO
	coin.position = random_spot()
```
<!-- /snippet -->

GodotRL calls it before every episode, including the first.

> [!WARNING]
> Reset everything that changed, not only positions. A player that keeps its old `velocity` goes on falling after the reset.

<details>
<summary><b>Read more:</b> why place the coin at random?</summary>

If the coin is always in the same place, the agent can memorize one route and never learn to look for the coin. A random
place forces it to use what it sees.

Take the random numbers from `RL.rng_for(self)`. A training run with the same seed then gets the same coins, so you can
compare two runs fairly.

</details>

## Win or lose

Call `end_episode_all()` when the attempt is over. The reset follows by itself:

<!-- snippet: environments.end -->
```gdscript
func _physics_process(_delta: float) -> void:
	if touches_coin():
		end_episode_all(RL.EpisodeResult.SUCCESS)
	elif is_off_island():
		end_episode_all(RL.EpisodeResult.FAILURE)
```
<!-- /snippet -->

`SUCCESS` and `FAILURE` are what the success rate and failure rate in the training charts count. An episode ended without
a result counts in neither.

> [!NOTE]
> The result is not a reward. The agent learns from rewards only, so pay it too: see
> [Rewards](rewards.md).

## End from another script

Pass the body that was hit, and `RL.end_episode()` finds its agent:

<!-- snippet: environments.spikes -->
```gdscript
func _on_body_entered(body: Node2D) -> void:
	RL.end_episode(body, RL.EpisodeResult.FAILURE)
```
<!-- /snippet -->

The agent must sit directly under that body. You can also pass the agent itself or any node under it.

---

# Advanced

## Cut an episode short

Use `interrupt()` when you stop an attempt that could have gone on, such as a restart:

<!-- snippet: environments.interrupt -->
```gdscript
func _on_restart_pressed() -> void:
	RL.interrupt(player)
```
<!-- /snippet -->

For a time limit you need no code: set **Max Decisions** on the agent.

<details>
<summary><b>Read more:</b> what training learns from each</summary>

`end_episode()` tells training that nothing more could have been earned (the episode is terminated). `interrupt()` tells it
that more could have followed, so training estimates that reward (the episode is truncated, and the value bootstraps).
**Max Decisions** cuts an episode short the same way as `interrupt()`.

If running out of time counted as a real end, the agent would learn that a good position is suddenly worth nothing, for a
reason it can't see.

</details>

## Let several agents play together

Put them under the same environment. End the round for everyone with the winner:

<!-- snippet: environments.win_round -->
```gdscript
func win_round(winner: Node) -> void:
	end_match(winner)
```
<!-- /snippet -->

The winner gets `SUCCESS` and everyone else `FAILURE`. Teams, late starts and changing roles are on
[Matches and teams](matches-and-teams.md).

> [!WARNING]
> An agent that ends early waits. The game resets once, after the last agent has ended.

## Count wins

The environment emits `agent_episode_ended` for each agent that ends:

<!-- snippet: environments.listen -->
```gdscript
func _ready() -> void:
	agent_episode_ended.connect(_count_win)


func _count_win(agent: Node, summary: RLEpisodeSummary) -> void:
	if summary.result == RL.EpisodeResult.SUCCESS:
		wins[agent] = wins.get(agent, 0) + 1
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> the order everything is called in</summary>

```text
_on_episode_ended()     on each agent that ended
_on_reset()             on the environment, once
_on_episode_begin()     on each agent
```

All of it happens at the end of the physics tick in which the last agent ended. The game is already reset when
`_on_episode_begin()` runs, so use that function for one agent's own variables.

Agents begin one after another, and each looks at the game right after it begins. Move shared objects in `_on_reset()`, never
in `_on_episode_begin()`, or the first agents see them in the old place.

</details>

---

# Fix a problem

## `_on_reset()` never runs

The environment is beside the agent. It must be above it.

```text
❌ Wrong                       ✅ Right

World                         World  ← extends RLEnvironment
├── RLEnvironment             └── Player
└── Player                        └── Agent
    └── Agent
```

## `RL.end_episode()` does nothing

It looks **up** the tree for an agent, and from the environment there is none above. GodotRL warns once (`rl.no_agent`).

❌ **Wrong**

<!-- snippet: environments.died_wrong -->
```gdscript
func _on_player_died() -> void:
	RL.end_episode(self, RL.EpisodeResult.FAILURE)
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: environments.died_right -->
```gdscript
func _on_player_died() -> void:
	end_episode_all(RL.EpisodeResult.FAILURE)
```
<!-- /snippet -->

## One agent ended, but nothing resets

Another agent under the same environment is still playing. End them all with `end_match()` or `end_episode_all()`, or give each
agent its own environment.

---

# Reference

## RLEnvironment

<!-- api: RLEnvironment -->
**Functions you override**

- `_on_reset()`: Put the game back to its start here. Runs before every match, the first one too, once every agent that plays has ended. Its agents run `_on_episode_begin()` after it.

**Functions you call**

- `reset_index() -> int`: How many times the environment has reset: 1 during the first episode.
- `end_match(winner: Node)`: Ends the match with one winner: a team, an agent or an agent's body. Its agents that still play get SUCCESS, all others FAILURE. The reset follows at the end of this physics tick.
- `end_match_draw()`: Ends the match without a winner: every agent that still plays gets DRAW, and those that ended keep their result.
- `end_match_ranked(result: RLMatchResult)`: Ends the match with a rank for each side, for more than two sides. Rank 1 gets SUCCESS, all others FAILURE; sides you leave out come last.
- `end_episode_all(result: RL.EpisodeResult = NONE)`: Ends the episode of every agent under the environment at the end of this physics tick; one reset follows. It says nothing about who won.
- `agents() -> Array[Node]`: The agents under this environment, in the order they entered the tree.

**Signals**

- `agent_episode_ended(agent: Node, summary: RLEpisodeSummary)`: An agent's episode ended, before the reset. Emitted once for each agent.
- `match_started()`: A match begins: `_on_reset()` has run, and its agents begin right after this.
- `match_ended(result: RLMatchResult)`: The match is over, before the reset. A match in which nobody called one of the `end_match` functions is a draw.
<!-- /api -->

## RLEpisodeSummary

What `agent_episode_ended` hands you:

<!-- api: RLEpisodeSummary -->
**Properties**

- `reward`: All rewards of the episode added up.
- `length`: How many decisions the agent made.
- `result`: How the episode ended; NONE when nobody said.
- `sources`: What each reward source paid, by `RLRewardSource`; rewards without a source are under null.

**Functions you call**

- `total_of(source: RLRewardSource) -> float`: What one reward source paid in the episode; null asks for the rewards without a source.
<!-- /api -->

## RL

The calls for any script. All of them take the agent, a node under it, or the body it sits directly under.

<!-- api: RL: end_episode interrupt agent_of environment_of EpisodeResult -->
**Functions you call**

- `end_episode(node: Node, result: EpisodeResult = NONE)`: Ends the episode of the node's agent at the end of this physics tick.
- `interrupt(node: Node)`: Cuts the episode of the node's agent short, for a time limit or a restart: training knows it could have gone on.
- `agent_of(node: Node) -> Node`: The node's agent: the node itself, the nearest agent above it, or the agent directly under it when the node is a physics body or area. Null when there is none.
- `environment_of(node: Node) -> RLEnvironment`: The nearest `RLEnvironment` above the node. Null when there is none.

**Enums**

- `EpisodeResult`: How an episode ended. NONE: nobody said. DRAW: the match had no winner.
  - `NONE`
  - `SUCCESS`
  - `FAILURE`
  - `DRAW`
<!-- /api -->

## The complete example

<details>
<summary>The environment, on the root of the scene</summary>

<!-- snippet: environments.whole_arena -->
```gdscript
class_name IslandArena
extends RLEnvironment
## The island: touch the coin to win, leave the island to lose. On the root of the game scene.

const ISLAND_RADIUS := 150.0
const COIN_DISTANCE := 100.0
const TOUCH_DISTANCE := 24.0

@onready var player := $Player as CharacterBody2D
@onready var coin := $Coin as Node2D
@onready var rng := RL.rng_for(self)


func _on_reset() -> void:
	player.position = Vector2.ZERO
	player.velocity = Vector2.ZERO
	coin.position = random_spot()


func _physics_process(_delta: float) -> void:
	if touches_coin():
		end_episode_all(RL.EpisodeResult.SUCCESS)
	elif is_off_island():
		end_episode_all(RL.EpisodeResult.FAILURE)


func _on_restart_pressed() -> void:
	RL.interrupt(player)


func touches_coin() -> bool:
	return player.position.distance_to(coin.position) < TOUCH_DISTANCE


func is_off_island() -> bool:
	return player.position.length() > ISLAND_RADIUS


func random_spot() -> Vector2:
	return Vector2.from_angle(rng.randf() * TAU) * COIN_DISTANCE
```
<!-- /snippet -->

</details>

<details>
<summary>The agent, under the player</summary>

<!-- snippet: environments.whole_agent -->
```gdscript
class_name IslandAgent
extends RLAgent2D
## Under the player's body. Owns the player: what it sees and what it does.

const SPEED := 200.0
const VIEW := 300.0

static var TO_COIN := RLObservationKey.vector2(&"to_coin", -VIEW, VIEW)
static var FROM_CENTER := RLObservationKey.vector2(&"from_center", -VIEW, VIEW)

class Actions:
	extends RLActionSet
	var move := Vector2.ZERO    # two numbers, each -1 to 1


var act := Actions.new()

@export var coin: Node2D

@onready var player := get_parent() as CharacterBody2D


## What the agent sees.
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
	obs.add(FROM_CENTER, player.position)


## What the agent does. `act` is already filled in: by the keyboard, by training or by a model.
func _on_actions() -> void:
	player.velocity = act.move * SPEED
	player.move_and_slide()


## You play: used when the behavior's Mode is Heuristic.
func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
```
<!-- /snippet -->

</details>

---

**Next:** [Matches and teams](matches-and-teams.md) · [Rewards](rewards.md) · [Academy and training](academy-and-training.md) ·
[Curriculum](curriculum.md)
