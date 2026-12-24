# Matches and teams

Several agents play in one environment. End the **match** (everything from one reset to the next) and say who won:

<!-- snippet: matches.time_up -->
```gdscript
func _on_time_up() -> void:
	end_match(hiders)
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [end a match](#end-a-match) · [make teams](#make-teams) · [reward a team](#reward-a-team) · [take one agent out](#take-one-agent-out)
- **Advanced:** [start an agent later](#start-an-agent-later) · [bring an agent back](#bring-an-agent-back) · [freeze an agent](#freeze-an-agent) · [change role during a match](#change-role-during-a-match) · [rank more than two sides](#rank-more-than-two-sides) · [count wins](#count-the-matches-a-side-won) · [play against your agents](#play-against-your-agents) · [train several roles](#train-several-roles) · [learn as a team](#learn-as-a-team)
- **Fix a problem:** [the game never resets](#the-game-never-resets) · [an agent never plays](#an-agent-never-plays) · [training never ends](#training-never-ends) · [a new behavior changes nothing](#a-new-behavior-changes-nothing) · [the team reward is lost](#the-team-reward-is-lost)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## End a match

Call `end_match()` on the environment with the winner:

<!-- snippet: matches.tagged -->
```gdscript
func _on_tagged(hider: FieldAgent) -> void:
	seeker.add_reward(1.0, TAG)
	hider.add_reward(-1.0, TAGGED)
	hider.end_episode(RL.EpisodeResult.FAILURE)
	freeze_seeker()
	if hiders.is_empty():
		end_match(seeker)
```
<!-- /snippet -->

The winner's agents get `SUCCESS` and all others get `FAILURE`. Then the game resets. Pass a team, an agent or the body the
agent sits under.

When nobody won, call `end_match_draw()`. Every agent that still plays then gets `DRAW`.

> [!NOTE]
> A result is a label for the charts, not a reward. The agents learn from rewards only, so pay them before you end the match.

## Make teams

Put the players of a team under an `RLTeam2D`:

```text
HideAndSeek (Node2D)            ← extends RLEnvironment
├── Hiders (RLTeam2D)
│   ├── Hider1 (Node2D)
│   │   └── Agent (RLAgent2D)      Behavior: hider.tres
│   └── Hider2 (Node2D)
│       └── Agent (RLAgent2D)      Behavior: hider.tres
└── Seeker (Node2D)
    └── Agent (RLAgent2D)          Behavior: seeker.tres
```

Every agent below the team is a member. The members may have different behaviors, such as a tank and a healer. The seeker has
no team, so it is a side of its own.

Use `RLTeam3D` in a 3D game, and `RLTeam` when nothing below it has a position.

## Reward a team

Pay the team, and every member that plays gets the amount:

<!-- snippet: matches.team_reward -->
```gdscript
team.add_reward(0.5, TEAMWORK)
```
<!-- /snippet -->

## Take one agent out

End only that agent's episode. The others play on:

<!-- snippet: matches.car_finished -->
```gdscript
func _on_car_finished(car: FieldAgent, team: RLTeam2D) -> void:
	cars_home[team] += 1
	car.add_reward(1.0, FINISHED)
	car.end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

The car waits until the match is over. It keeps its `SUCCESS`, even when its team loses.

> [!WARNING]
> The body stays in the game. Move it out of the way, or the others may run into it.

---

# Advanced

## Start an agent later

Call `sit_out()` in `_on_reset()`, and `join_match()` when the agent may play:

<!-- snippet: matches.head_start -->
```gdscript
func _on_reset() -> void:
	place_everyone()
	head_start = HEAD_START
	seeker.sit_out()


func _physics_process(delta: float) -> void:
	head_start -= delta
	if head_start <= 0.0 and seeker.is_sitting_out():
		seeker.join_match()
```
<!-- /snippet -->

An agent that sits out makes no decisions and collects no steps, so training sees nothing of the wait. The match does not wait
for it either.

For an agent that never plays from the start, turn off **Starts In Match** on the agent instead.

<details>
<summary><b>Read more:</b> the four states of an agent in a match</summary>

- **Playing**: it is in an episode.
- **Done**: its episode ended. It waits for the match to end.
- **Sitting out**: it is not in the match. Nobody waits for it.
- **Joining**: it begins an episode at the end of this physics tick, without a reset.

The game resets when nobody plays or joins and at least one agent is done. `end_match()`, `end_match_draw()`,
`end_match_ranked()` and `end_episode_all()` reset it in any case.

</details>

## Bring an agent back

`join_match()` also works for an agent whose episode ended:

<!-- snippet: matches.respawn -->
```gdscript
func _on_tagged(hider: FieldAgent) -> void:
	hider.end_episode(RL.EpisodeResult.FAILURE)
	var this_match := reset_index()
	await get_tree().create_timer(RESPAWN_SECONDS, true, true).timeout
	if reset_index() != this_match:
		return
	hider.player.position = Vector2.ZERO
	hider.join_match()
```
<!-- /snippet -->

It begins a new episode in the same match. The game does not reset, so place the body yourself. The check of `reset_index()`
leaves the agent alone when a new match began while it waited.

## Freeze an agent

`pause()` stops an agent for a number of seconds, and its episode goes on:

<!-- snippet: matches.freeze -->
```gdscript
func freeze_seeker() -> void:
	seeker.pause(FREEZE_SECONDS)
```
<!-- /snippet -->

A paused agent makes no decisions, and its `_on_actions()` does not run. Rewards meanwhile count for its last action, so the
seeker learns what its tag led to. Before an agent's first action, they count for the episode's reward but for no action. Without a number, the pause lasts until you call `resume()`.

> [!NOTE]
> Physics goes on. A `RigidBody2D` keeps sliding unless you stop it.

<details>
<summary><b>Read more:</b> what training sees of a pause</summary>

The whole pause is one step, however long it is. The lost time costs the agent nothing by itself, and **Step Penalty** is
taken once. If being frozen must hurt, pay a small negative reward.

Let the other agents observe that a player is frozen, or they can't learn to use it.

</details>

## Change role during a match

Give the body one agent for each role, and turn off **Starts In Match** on the role that comes later:

```text
Player (Node2D)
├── Human (RLAgent2D)              Behavior: human.tres
└── Infected (RLAgent2D)           Behavior: infected.tres      Starts In Match: off
```

`hand_over_to()` ends the first agent's episode, and the other one joins the match:

<!-- snippet: matches.infect -->
```gdscript
func infect(player: InfectionPlayer) -> void:
	player.human.add_reward(-1.0, CAUGHT)
	player.human.hand_over_to(player.infected, RL.EpisodeResult.FAILURE)
	if humans.is_empty():
		end_match(infected)
```
<!-- /snippet -->

Each role keeps its own observations, actions and network. `RL.agent_of(body)` gives the agent that plays now.

The two agents belong to different teams, but they sit under one body. Add them to their teams in code:

<!-- snippet: matches.role_teams -->
```gdscript
func _ready() -> void:
	for player in players:
		humans.add_member(player.human)
		infected.add_member(player.infected)
```
<!-- /snippet -->

The next match starts with the starting roles again. Pick who starts as infected in `_on_reset()`:

<!-- snippet: matches.first_infected -->
```gdscript
func _on_reset() -> void:
	time_left = MATCH_SECONDS
	for player in players:
		player.position = random_spot()
	var first := players[rng.randi_range(0, players.size() - 1)]
	first.position = Vector2.ZERO
	first.human.sit_out()
	first.infected.join_match()
```
<!-- /snippet -->

## Rank more than two sides

Fill in an `RLMatchResult`; 1 is the best rank:

<!-- snippet: matches.ranked -->
```gdscript
func end_race() -> void:
	var result := RLMatchResult.new()
	for team in teams:
		result.place(team, 1 + teams_ahead_of(team))
	end_match_ranked(result)
```
<!-- /snippet -->

Rank 1 gets `SUCCESS`, all others `FAILURE`. Sides may share a rank, and a side you leave out comes last.

## Count the matches a side won

`match_ended` hands you the same result, just before the reset:

<!-- snippet: matches.match_ended -->
```gdscript
func _ready() -> void:
	arena.match_ended.connect(_on_match_ended)


func _on_match_ended(result: RLMatchResult) -> void:
	for side in result.winners():
		wins[side] = wins.get(side, 0) + 1
```
<!-- /snippet -->

A match in which every agent ended and nobody called `end_match()` counts as a draw.

## Play against your agents

Keep the agent under your player, and set its behavior's **Mode** to **Heuristic**. `_heuristic()` reads your keyboard, and the
teams, the results and the other agents' observations keep working.

All of this page works in an exported game too, without an `RLAcademy` and without .NET.

## Train several roles

Nothing changes: the `RLAcademy` trains every behavior it finds in the scene.

Behaviors whose agents share an environment **end together**. A seeker can't learn without hiders, so the hiders train on
until the seeker has its **Total Steps** too. When one of them stops for another reason, such as an `RLStopAtReward`, the others
stop as well.

<details>
<summary><b>Read more:</b> uneven sides and the learning rate</summary>

Two hiders collect steps twice as fast as one seeker, so they go past **Total Steps** while they wait. The learning rate falls
from the start of training to its end. For behaviors that end together it follows the slowest one, or the hiders would stop
learning halfway.

Rewards of agents that play against each other go up and down: when the seeker gets better, the hiders earn less. A flat or
falling reward does not mean that nothing is learned. [Self-play](self-play.md) gives each side a rating that says more.

</details>

## Learn as a team

Sometimes one agent has to lose for its team to win. Here the runner that pushes the button is out, and only the other one can
leave:

<!-- snippet: teams.sacrifice -->
```gdscript
func push_button(runner: EscapeAgent) -> void:
	runner.end_episode(RL.EpisodeResult.FAILURE)


func escape() -> void:
	runners.add_reward(1.0, ESCAPED)
	end_match(runners)
```
<!-- /snippet -->

Set **Default Algorithm** to **New RLPocaConfig** (MA-POCA). An agent whose episode ended then still learns from what its team
earns later in the match. With PPO it learns only from its own episode, so nobody pushes the button.

In a test run of this room, MA-POCA learned to escape in less than a minute, and PPO kept collecting coins.

The members should see each other. Put an [`RLTeamSensor2D`](sensors.md#see-the-other-players) under each agent. Which algorithm
fits when is on [Choose an algorithm](algorithms.md#train-a-team).

<details>
<summary><b>Read more:</b> own rewards, late members and Max Size</summary>

A reward for one agent stays its own: `agent.add_reward()` counts for that agent, `team.add_reward()` for all of them. Each
member is judged by both, so a healer and a tank can be paid for different things.

A member that sits out is not part of the team until it joins. One that ended keeps earning with its team until the match
resets, also when it handed over to a teammate or nobody plays for a while.

A team algorithm has a place for each member, counted when training starts: **Max Size** for each behavior in the team, or the
members in the scene when that is 0. An agent that finds no place learns as if it had no team, and GodotRL reports
`team.no_slot`. Members that play later must be in the scene from the start, with **Starts In Match** off.

</details>

---

# Fix a problem

## The game never resets

Every agent sits out, so nobody ends an episode. This also happens when the last agent that played is freed. After a minute
GodotRL reports `match.nobody_plays`. Bring an agent in with `join_match()`, or end the match.

## An agent never plays

Look at **Starts In Match** on the agent. When it is off, something has to call `join_match()` or `hand_over_to()`.

A team that is full keeps the agent out too, and reports `team.full`. Raise **Max Size** on the team; 0 means no limit.

## Training never ends

One of the behaviors gets no steps, because its agents never come into a match. The others wait for it: see
[train several roles](#train-several-roles). Bring its agents in, or set its behavior's **Mode** to something other than
**Train**.

## A new behavior changes nothing

An agent trains as the behavior it started with.

❌ **Wrong**

<!-- snippet: matches.role_change_wrong -->
```gdscript
func infect(player: InfectionPlayer) -> void:
	player.human.behavior = infected_behavior
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: matches.infect -->
```gdscript
func infect(player: InfectionPlayer) -> void:
	player.human.add_reward(-1.0, CAUGHT)
	player.human.hand_over_to(player.infected, RL.EpisodeResult.FAILURE)
	if humans.is_empty():
		end_match(infected)
```
<!-- /snippet -->

## The team reward is lost

A team pays the members that play. Pay it before you end the match, not after (`team.reward_to_nobody`).

---

# Reference

## RLTeam

The same for `RLTeam`, `RLTeam2D` and `RLTeam3D`:

<!-- api: RLTeam RLTeam2D RLTeam3D -->
**Settings in the Inspector**

- **Max Size** (`max_size`, default `0`): The most members that play at once; one more sits out, with an error. 0 means no limit.

**Functions you call**

- `add_reward(amount: float, source: RLRewardSource = null)`: Pays every member that plays. A `source` keeps the reward apart in the charts.
- `add_member(node: Node)`: Moves the node's agent into this team, from any other. It stays there, wherever it is in the scene tree.
- `remove_member(node: Node)`: Takes the node's agent out of this team; it then plays for itself.
- `members() -> Array[Node]`: All members, those that sit out or have ended too.
- `members_in_match() -> Array[Node]`: The members that play now or are about to.
- `is_empty() -> bool`: True when nobody of the team is left in the match.
<!-- /api -->

## RLMatchResult

<!-- api: RLMatchResult -->
**Functions you call**

- `place(side: Node, rank: int)`: Gives the node's side a rank; 1 is the best. Pass a team, an agent or an agent's body.
- `rank_of(side: Node) -> int`: The rank of the node's side; 0 when it has none.
- `sides() -> Array[Node]`: Every side that has a rank and still exists.
- `winners() -> Array[Node]`: The sides ranked first; empty after a draw.
- `is_draw() -> bool`: True when nobody won: all sides share the first rank, or the match ended without a result.
<!-- /api -->

## RL

The calls for any script. All of them take the agent, a node under it, or the body it sits directly under.

<!-- api: RL: sit_out join_match hand_over_to pause resume request_decision team_of side_of -->
**Functions you call**

- `sit_out(node: Node)`: The node's agent leaves the match: no decisions, no rewards, and nobody waits for it.
- `join_match(node: Node)`: The node's agent comes into the running match with a new episode.
- `hand_over_to(node: Node, other: Node, result: EpisodeResult = NONE)`: Ends the episode of the node's agent, and `other` joins the match in its place, for a player that changes role.
- `request_decision(node: Node)`: The node's agent decides in the next physics tick. With **Decision Mode** set to **On Request** it decides only then.
- `pause(node: Node, seconds := 0.0)`: Freezes the node's agent for this many seconds of game time, or until `RL.resume()` when you give none. Its episode goes on.
- `resume(node: Node)`: Ends the pause of the node's agent.
- `team_of(node: Node) -> Node`: The team the node plays for: the node itself when it is an `RLTeam`, its agent's team, or the nearest team above it. Null when there is none.
- `side_of(node: Node) -> Node`: Who wins and loses together with the node: its team, or its agent when that has no team. Null when it has neither.
<!-- /api -->

The functions of the environment are on [Environments and episodes](environments-and-episodes.md#reference), those of the agent
on [Agents](agents.md#reference).

## The complete example

<details>
<summary>Infection: the environment, on the root of the scene</summary>

<!-- snippet: matches.whole_infection -->
```gdscript
class_name InfectionArena
extends RLEnvironment
## One player starts infected and infects whoever it touches. The infected win when no human is left, the humans when time
## runs out.

const TOUCH_DISTANCE := 15.0
const MATCH_SECONDS := 8.0

static var CATCH := RLRewardSource.new(&"catch")
static var CAUGHT := RLRewardSource.new(&"caught")

@onready var humans: RLTeam2D = $Humans
@onready var infected: RLTeam2D = $Infected
@onready var players: Array[InfectionPlayer] = [$Player1, $Player2, $Player3]
@onready var rng := RL.rng_for(self)

var time_left := 0.0


func _ready() -> void:
	for player in players:
		humans.add_member(player.human)
		infected.add_member(player.infected)


func _on_reset() -> void:
	time_left = MATCH_SECONDS
	for player in players:
		player.position = random_spot()
	var first := players[rng.randi_range(0, players.size() - 1)]
	first.position = Vector2.ZERO
	first.human.sit_out()
	first.infected.join_match()


func _physics_process(delta: float) -> void:
	time_left -= delta
	if time_left <= 0.0:
		end_match(humans)
		return
	for catcher in players.filter(func(player: InfectionPlayer) -> bool: return player.is_infected()):
		for player in players:
			if not player.is_infected() and touches(catcher, player):
				catcher.infected.add_reward(1.0, CATCH)
				infect(player)


func infect(player: InfectionPlayer) -> void:
	player.human.add_reward(-1.0, CAUGHT)
	player.human.hand_over_to(player.infected, RL.EpisodeResult.FAILURE)
	if humans.is_empty():
		end_match(infected)


func touches(one: Node2D, other: Node2D) -> bool:
	return one.position.distance_to(other.position) < TOUCH_DISTANCE


func places_against(agent: FieldAgent) -> Array[Vector2]:
	var places: Array[Vector2] = []
	var against_infected := RL.team_of(agent) == humans
	for player in players:
		if player.is_infected() == against_infected:
			places.append(player.position)
	return places


func random_spot() -> Vector2:
	return Vector2.from_angle(rng.randf() * TAU) * FieldAgent.FIELD * rng.randf_range(0.5, 1.0)
```
<!-- /snippet -->

</details>

<details>
<summary>The player, with its two roles</summary>

<!-- snippet: matches.whole_player -->
```gdscript
class_name InfectionPlayer
extends Node2D
## One body with two roles. Only one of its agents plays at a time.

@onready var human: FieldAgent = $Human
@onready var infected: FieldAgent = $Infected


func is_infected() -> bool:
	return not infected.is_sitting_out()
```
<!-- /snippet -->

</details>

<details>
<summary>The escape room: the environment</summary>

<!-- snippet: teams.whole_arena -->
```gdscript
class_name EscapeArena
extends RLEnvironment
## Two runners in a locked room. Pushing the button locks in whoever pushed it, and then the door opens. So one runner has to
## stay behind for the other to escape.

const MATCH_SECONDS := 2.0

static var ESCAPED := RLRewardSource.new(&"escaped")
static var COINS := RLRewardSource.new(&"coins")

@onready var runners: RLTeam2D = $Runners
@onready var rng := RL.rng_for(self)

var is_open := false
var time_left := 0.0
var by_button: EscapeAgent


func _on_reset() -> void:
	is_open = false
	time_left = MATCH_SECONDS
	by_button = runners.members()[rng.randi_range(0, 1)]
	for runner: EscapeAgent in runners.members():
		runner.player.position = Vector2(-80.0 if runner == by_button else 80.0, 0.0)


func _physics_process(delta: float) -> void:
	if reset_index() == 0:
		return
	is_open = is_open or by_button.is_locked_in()
	time_left -= delta
	if time_left <= 0.0:
		end_match_draw()


func push_button(runner: EscapeAgent) -> void:
	runner.end_episode(RL.EpisodeResult.FAILURE)


func escape() -> void:
	runners.add_reward(1.0, ESCAPED)
	end_match(runners)
```
<!-- /snippet -->

</details>

<details>
<summary>The runner</summary>

<!-- snippet: teams.whole_runner -->
```gdscript
class_name EscapeAgent
extends RLAgent2D
## Collects coins while it is in the room. The runner by the button can push it, the other can walk out once the door is open.

enum Move { COLLECT, ACT }

static var BY_BUTTON := RLObservationKey.scalar(&"by_button")
static var DOOR_IS_OPEN := RLObservationKey.scalar(&"door_is_open")
static var TIME_LEFT := RLObservationKey.scalar(&"time_left", 0.0, EscapeArena.MATCH_SECONDS)


class Actions:
	extends RLActionSet
	var move := Move.COLLECT


var act := Actions.new()

@onready var player := get_parent() as Node2D
@onready var arena := RL.environment_of(self) as EscapeArena


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(BY_BUTTON, float(arena.by_button == self))
	obs.add(DOOR_IS_OPEN, float(arena.is_open))
	obs.add(TIME_LEFT, maxf(arena.time_left, 0.0))


func _on_actions() -> void:
	add_reward(0.05, EscapeArena.COINS)
	if act.move == Move.COLLECT:
		return
	if arena.by_button == self:
		arena.push_button(self)
	elif arena.is_open:
		arena.escape()


func is_locked_in() -> bool:
	return not RL.team_of(self).members_in_match().has(self)
```
<!-- /snippet -->

</details>

---

**Next:** [Train two sides](../guides/train-two-sides.md) · [Turn-based games](turn-based-games.md) · [Self-play](self-play.md) · [Rewards](rewards.md) · [Academy and training](academy-and-training.md) ·
[Multi-process training](multi-process.md)
