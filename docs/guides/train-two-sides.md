# Train two sides

Two hiders and a seeker learn by playing against each other. Then you play: hide from a trained seeker, at a level you choose.

<!-- snippet: two_sides.person -->
```gdscript
func sit_down(agent: FieldAgent) -> void:
	var person: RLBehavior = agent.behavior.duplicate()
	person.mode = RLBehavior.BehaviorMode.HEURISTIC
	person.decision_period = 1
	agent.behavior = person
```
<!-- /snippet -->

**Steps:** [make the game](#make-the-game) · [say who wins](#say-who-wins) ·
[help the seeker start](#help-the-seeker-start) · [train both sides](#train-both-sides) ·
[see who is ahead](#see-who-is-ahead) · [export the levels](#export-the-levels) · [play yourself](#play-yourself)

## What you'll build

```text
HideAndSeek (Node2D)              Training (RLAcademy)         Default Algorithm: RLPpoConfig
├── Hiders (RLTeam2D)             ├── Games (RLArenaCopies)    Scene: hide_and_seek.tscn, Copies: 16
│   ├── Hider1 (Node2D)           └── SelfPlay (RLSelfPlay)
│   │   └── Agent (RLAgent2D)
│   └── Hider2 (Node2D)
│       └── Agent (RLAgent2D)
└── Seeker (Node2D)
    └── Agent (RLAgent2D)
```

New to agents and training scenes? Start with [Your first agent](first-agent.md).

## Make the game

Give the two hiders one behavior, `hider.tres`, and the seeker another, `seeker.tres`. Each behavior becomes a model of its own.
Give each player a `Sprite2D` so you see it, and set in the Inspector:

```text
hider.tres     Mode: Heuristic, Decision Period: 4
seeker.tres    Mode: Heuristic, Decision Period: 4
Agent          Speed: 60 for the hiders, 80 for the seeker
```

All three agents share one script, `field_agent.gd`. The steps show the important parts; [paste both whole scripts](#the-whole-scripts)
to run them. The agent sees where it is and where the nearest player of the other side is, and it moves:

<!-- snippet: two_sides.agent -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(POSITION, player.position)
	obs.add(TO_OTHER, nearest_other() - player.position)


func _on_actions() -> void:
	player.position += act.move * speed * get_physics_process_delta_time()
	player.position = player.position.clampf(-FIELD, FIELD)
```
<!-- /snippet -->

The root of the scene has a script that extends `RLEnvironment`. When a match begins, it puts everyone in place and lets the
seeker wait:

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

See [start an agent later](../systems/matches-and-teams.md#start-an-agent-later).

Below that, `_physics_process()` runs the clock and looks for a tag:

<!-- snippet: two_sides.tick -->
```gdscript
time_left -= delta
if time_left <= 0.0:
	_on_time_up()
	return
if seeker.is_sitting_out() or seeker.is_paused():
	return
pay_for_getting_closer()
for hider: FieldAgent in hiders.members_in_match():
	if hider.player.position.distance_to(seeker.player.position) < TOUCH_DISTANCE:
		_on_tagged(hider)
		_last_distance = INF
```
<!-- /snippet -->

## Say who wins

A tag pays the seeker and costs the hider, who is out. When both are out, the seeker wins:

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

When time runs out, the hiders win:

<!-- snippet: matches.time_up -->
```gdscript
func _on_time_up() -> void:
	end_match(hiders)
```
<!-- /snippet -->

`end_match()` gives no reward. It says who won, and [self-play](../systems/self-play.md) rates the two sides by that.

## Help the seeker start

An untrained seeker wanders, and almost never touches a hider. So it never finds out that a tag pays. Pay it a little for every
bit it gets closer to the nearest hider:

<!-- snippet: two_sides.closer -->
```gdscript
func pay_for_getting_closer() -> void:
	var distance := seeker.player.position.distance_to(seeker.nearest_other())
	if _last_distance != INF:
		seeker.add_reward((_last_distance - distance) / FieldAgent.FIELD * 0.3, CLOSER)
	_last_distance = distance
```
<!-- /snippet -->

Moving away again costs the same, so running back and forth earns nothing. Without this reward, some test runs never
learned to catch. See [design the rewards](design-the-rewards.md).

## Train both sides

Make the training scene from the tree above, and set:

```text
Training    Total Steps: 100000
            Default Algorithm: New RLPpoConfig (Steps Per Update: 2048, Batch Size: 256, Epochs: 4, Entropy Coef: 0.01,
                                                Step Floor: Off, Optimizer > Learning Rate: 0.001)
Games       Spacing: 400
SelfPlay    Snapshot Every Steps: 4000, Pool Size: 25
```

Choose **Train > Check scene**, then click **Train**.

Both sides learn in the same run. In about half of the matches, one of them plays an older version of itself, so the seeker does
not forget how to catch a hider that hides differently.

> [!NOTE]
> The sides stop together. The hiders collect steps faster than the seeker here, so they train past **Total Steps** until the
> seeker gets there too.

The seeker learns fast, so the run saves a version every 4000 steps. The first ones become your easy levels.

## See who is ahead

Open the run's **Matches** tab. Each side has its own rating, which starts at 1200. Do not wait for both rewards to go up: a tag
that pays one side costs the other.

If one side wins nearly every match, the other learns little. Change the game: a longer head start, a slower seeker, or less time.

## Export the levels

In the **Matches** tab, click **Export opponents…** and choose the seeker. Tick a very early version, one a
little later and one from the middle, and save them as `seekers.tres`. Do the same with one version of the hider, as `hiders.tres`.

Each file is an [`RLModelSet`](../systems/behaviors-and-models.md#play-difficulty-levels). In a test, the three seekers won
about 30, 80 and 100 of 100 matches against hiders that stand still.

## Play yourself

Make the finished game: a `Node2D` with your game scene and a camera in it, and no academy. Its script holds both files:

```text
SeekGame (Node2D)                 seek_game.gd, Seekers: seekers.tres, Hiders: hiders.tres
├── HideAndSeek (Node2D)
└── Camera (Camera2D)             Zoom: (3, 3)
```

Your player is an agent too, so the seeker sees it and the match counts it. It only plays through `_heuristic()`, which reads the
arrow keys:

<!-- snippet: two_sides.person -->
```gdscript
func sit_down(agent: FieldAgent) -> void:
	var person: RLBehavior = agent.behavior.duplicate()
	person.mode = RLBehavior.BehaviorMode.HEURISTIC
	person.decision_period = 1
	agent.behavior = person
```
<!-- /snippet -->

See [play against your agents](../systems/matches-and-teams.md#play-against-your-agents). A **Decision Period** of 1 reads the keys in every physics tick. The other two play their models:

<!-- snippet: two_sides.level -->
```gdscript
func play_level(index: int) -> void:
	play_model(arena.seeker, seekers.entry(index))


func play_model(agent: FieldAgent, level: RLModelSetEntry) -> void:
	var trained: RLBehavior = agent.behavior.duplicate()
	trained.mode = RLBehavior.BehaviorMode.INFERENCE
	trained.model = level.model_for(trained)
	agent.behavior = trained
```
<!-- /snippet -->

Call `play_level()` from your menu. It works in the middle of a match too.

> [!NOTE]
> `duplicate()` gives this agent a behavior of its own. Without it, you would also change the other hider, which uses the same file.

## What you see

- The training took about a minute in a test run without a window.
- The easy seeker often misses you, and the hard one runs straight at you.
- With the arrow keys you move one hider, and the other hides by itself.

To put the game on the web, [ship it](ship-a-model.md#ship-it).

## The whole scripts

<details>
<summary><code>hide_and_seek_arena.gd</code></summary>

<!-- snippet: two_sides.whole_arena -->
```gdscript
class_name HideAndSeekArena
extends RLEnvironment
## Two hiders run from one seeker, who has to wait before it may start. The seeker wins when it has tagged both, the hiders
## when time runs out.

const TOUCH_DISTANCE := 15.0
const HEAD_START := 2.0
const MATCH_SECONDS := 8.0
const FREEZE_SECONDS := 1.0

static var TAG := RLRewardSource.new(&"tag")
static var CLOSER := RLRewardSource.named(&"closer")
static var TAGGED := RLRewardSource.new(&"tagged")

@onready var hiders: RLTeam2D = $Hiders
@onready var seeker: FieldAgent = $Seeker/Agent
@onready var rng := RL.rng_for(self)

var time_left := 0.0
var head_start := 0.0
var _last_distance := INF


func _on_reset() -> void:
	place_everyone()
	head_start = HEAD_START
	seeker.sit_out()


func _physics_process(delta: float) -> void:
	head_start -= delta
	if head_start <= 0.0 and seeker.is_sitting_out():
		seeker.join_match()
	time_left -= delta
	if time_left <= 0.0:
		_on_time_up()
		return
	if seeker.is_sitting_out() or seeker.is_paused():
		return
	pay_for_getting_closer()
	for hider: FieldAgent in hiders.members_in_match():
		if hider.player.position.distance_to(seeker.player.position) < TOUCH_DISTANCE:
			_on_tagged(hider)
			_last_distance = INF


func pay_for_getting_closer() -> void:
	var distance := seeker.player.position.distance_to(seeker.nearest_other())
	if _last_distance != INF:
		seeker.add_reward((_last_distance - distance) / FieldAgent.FIELD * 0.3, CLOSER)
	_last_distance = distance


func _on_tagged(hider: FieldAgent) -> void:
	seeker.add_reward(1.0, TAG)
	hider.add_reward(-1.0, TAGGED)
	hider.end_episode(RL.EpisodeResult.FAILURE)
	freeze_seeker()
	if hiders.is_empty():
		end_match(seeker)


func freeze_seeker() -> void:
	seeker.pause(FREEZE_SECONDS)


func _on_time_up() -> void:
	end_match(hiders)


func place_everyone() -> void:
	time_left = MATCH_SECONDS
	_last_distance = INF
	seeker.player.position = Vector2.ZERO
	for hider: FieldAgent in hiders.members():
		hider.player.position = Vector2.from_angle(rng.randf() * TAU) * FieldAgent.FIELD * 0.5


func places_against(agent: FieldAgent) -> Array[Vector2]:
	if agent != seeker:
		return [seeker.player.position]
	var places: Array[Vector2] = []
	for hider: FieldAgent in hiders.members_in_match():
		places.append(hider.player.position)
	return places
```
<!-- /snippet -->

</details>

<details>
<summary><code>field_agent.gd</code></summary>

<!-- snippet: two_sides.whole_agent -->
```gdscript
class_name FieldAgent
extends RLAgent2D
## Moves the player it sits under over a square field, and sees where it is and where the player it cares about is.

const FIELD := 100.0
const FAR := FIELD * 3.0

static var POSITION := RLObservationKey.vector2(&"position", -FIELD, FIELD)
static var TO_OTHER := RLObservationKey.vector2(&"to_other", -FAR, FAR)


class Actions:
	extends RLActionSet
	var move := Vector2.ZERO


var act := Actions.new()

@export var speed := 60.0

@onready var player := get_parent() as Node2D
@onready var arena := RL.environment_of(self)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(POSITION, player.position)
	obs.add(TO_OTHER, nearest_other() - player.position)


func _on_actions() -> void:
	player.position += act.move * speed * get_physics_process_delta_time()
	player.position = player.position.clampf(-FIELD, FIELD)


func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")


## Where the nearest player of the other side stands; its own place when there is none.
func nearest_other() -> Vector2:
	var nearest := player.position
	var distance := INF
	for place: Vector2 in arena.places_against(self):
		if player.position.distance_to(place) < distance:
			distance = player.position.distance_to(place)
			nearest = place
	return nearest
```
<!-- /snippet -->

</details>

<details>
<summary><code>seek_game.gd</code></summary>

<!-- snippet: two_sides.whole_game -->
```gdscript
class_name SeekGame
extends Node2D
## The finished game: a person hides together with a trained hider, from a seeker of the level they chose.

@export var seekers: RLModelSet
@export var hiders: RLModelSet

@onready var arena: HideAndSeekArena = $HideAndSeek


func _ready() -> void:
	sit_down($HideAndSeek/Hiders/Hider1/Agent)
	play_model($HideAndSeek/Hiders/Hider2/Agent, hiders.strongest())
	play_level(0)


func play_level(index: int) -> void:
	play_model(arena.seeker, seekers.entry(index))


func play_model(agent: FieldAgent, level: RLModelSetEntry) -> void:
	var trained: RLBehavior = agent.behavior.duplicate()
	trained.mode = RLBehavior.BehaviorMode.INFERENCE
	trained.model = level.model_for(trained)
	agent.behavior = trained


func sit_down(agent: FieldAgent) -> void:
	var person: RLBehavior = agent.behavior.duplicate()
	person.mode = RLBehavior.BehaviorMode.HEURISTIC
	person.decision_period = 1
	agent.behavior = person
```
<!-- /snippet -->

</details>

---

**Next:** [Matches and teams](../systems/matches-and-teams.md) · [Self-play](../systems/self-play.md) ·
[Ship a model](ship-a-model.md)
