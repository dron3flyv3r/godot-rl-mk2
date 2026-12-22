# Teach in lessons

A player has to reach a far flag with lava in the way. An agent cannot learn that at once, so you teach it in **lessons**.

<!-- snippet: curriculum.two_lessons -->
```gdscript
var near := RLLesson.named("near", eight_of_ten_succeed())
near.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(40.0, 100.0))
var farther := RLLesson.named("farther", eight_of_ten_succeed())
farther.with_value(FlagParams.FLAG_DISTANCE, RLParamRamp.over(100.0, 200.0, 10000))
```
<!-- /snippet -->

**Steps:** [build the game](#build-the-flag-run) · [see why it needs lessons](#see-why-it-needs-lessons) ·
[say what changes](#say-what-changes) · [write the lessons](#write-the-lessons) · [train](#train-and-watch-the-lessons) ·
[the whole agent](#the-whole-agent)

## What you'll build

```text
FlagRun (Node2D)                  Training (RLAcademy)            Default Algorithm: RLPpoConfig, Time Scale: 16
├── Field (ColorRect)             ├── Curriculum (RLCurriculumLearning)
├── Flag (RLRewardArea2D)         ├── Arenas (RLArenaCopies)      Scene: flag_run.tscn, Spacing: 450
├── Lava (RLRewardArea2D)         ├── StopAtReward (RLStopAtReward)  Reward: 0.7
└── Player (CharacterBody2D)      └── Camera (Camera2D)
    └── Agent (RLAgent2D)
```

The lessons move the flag from close to far, and only then put lava on the path:

- `near`: flag 40 to 100 away, lava at a random spot.
- `farther`: flag 100 away, moving to 200 over 10,000 steps, lava still at a random spot.
- `lava`: flag 200 to 300 away, lava on the path.

New to agents and training scenes? Start with [Your first agent](first-agent.md).

## Build the flag run

Make the game scene, `flag_run.tscn`. The field starts at (0, 0):

```text
FlagRun (Node2D)
├── Field (ColorRect)               Size: 400 x 400
├── Flag (RLRewardArea2D)
│   ├── Shape (CollisionShape2D)    CircleShape2D, Radius: 16
│   └── Look (Sprite2D)
├── Lava (RLRewardArea2D)
│   ├── Shape (CollisionShape2D)    CircleShape2D, Radius: 36
│   └── Look (Sprite2D)
└── Player (CharacterBody2D)        Motion Mode: Floating
    ├── Shape (CollisionShape2D)    CircleShape2D, Radius: 12
    ├── Look (Sprite2D)
    └── Agent (RLAgent2D)
```

So you can see the parts, give each `Look` the texture `icon.svg`. Scale it to about 0.25 (flag), 0.56 (lava) and 0.2
(player), and tint the flag green and the lava red with **Modulate**.

Give `Agent` a script, `flag_agent.gd`, that extends `RLAgent2D`. The steps below show its important parts; paste
[the whole agent](#the-whole-agent) to run it. It reads its settings from `flag_params.gd`, so
[make that script](#say-what-changes) too. Then set the areas and the agent in the Inspector.
[Rewards](../systems/rewards.md) explains reward areas.

```text
Flag    Reward:  1, Source: New RLRewardSource (Name: reached), End Episode: on, Episode Result: Success
Lava    Reward: -1, Source: New RLRewardSource (Name: lava), End Episode: on, Episode Result: Failure
Agent   Flag: Flag, Lava: Lava, Step Penalty: 0.001, Max Steps: 150
        Behavior: New RLBehavior (Mode: Heuristic, Decision Period: 4), saved as flag_runner.tres
```

With **Mode: Heuristic** you play the game scene yourself with the arrow keys. Then make the training scene from the tree
above, with two more settings so the copies train:

```text
Arenas (RLArenaCopies)    Play Behavior: flag_runner.tres
Camera (Camera2D)         Position: (875, 875), Zoom: (0.35, 0.35)
```

No reward pays for getting closer. The agent earns something only when it reaches the flag or the lava.

It moves one of five ways:

<!-- snippet: curriculum.agent_actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
```
<!-- /snippet -->

The choice moves the player, which stays on the field:

<!-- snippet: curriculum.act -->
```gdscript
func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))
```
<!-- /snippet -->

It sees where the flag and the lava are:

<!-- snippet: curriculum.observe -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_FLAG, flag.position - player.position)
	obs.add(TO_LAVA, lava.position - player.position)
```
<!-- /snippet -->

## See why it needs lessons

Train the scene without the `Curriculum` node. The reward settles at about -0.15 and stays there, even after 150,000 steps.

-0.15 is 150 decisions of step penalty: the agent stands still, out of the lava. It reached the flag by chance too rarely
to learn that the flag pays.

## Say what changes

Put the settings a lesson may change in a script of their own, `flag_params.gd`. Its values are your real game:

<!-- snippet: curriculum.params -->
```gdscript
class_name FlagParams
extends RefCounted

const FLAG_DISTANCE := &"flag_distance"
const LAVA_ON_PATH := &"lava_on_path"

@export_range(40.0, 300.0) var flag_distance := 250.0
var lava_on_path := true
```
<!-- /snippet -->

Read them when an episode begins, and build the episode from them:

<!-- snippet: curriculum.episode_begin -->
```gdscript
func _on_episode_begin() -> void:
	var params: FlagParams = RLParams.of(self, FlagParams)
	player.position = _new_start()
	flag.position = _flag_spot(params.flag_distance)
	lava.position = _lava_spot(params.lava_on_path)
```
<!-- /snippet -->

See [read it in your game](../systems/curriculum.md#read-it-in-your-game).

## Write the lessons

Add an `RLCurriculumLearning` node under the academy, make a **New RLCurriculum** in its **Curriculum** setting, save it as
`flag_lessons.tres` and set its **Param Set** to `flag_params.gd`. Write the three lessons of the list above in the
[lesson editor](../systems/curriculum.md#write-the-lessons). The snippets show the same lessons in code.

Start with what every lesson shares. For `lava_on_path`, 0 means the lava is not on the path:

<!-- snippet: curriculum.base -->
```gdscript
curriculum.param_set = FlagParams
curriculum.base = RLLesson.new().with_value(FlagParams.LAVA_ON_PATH, RLParamConstant.of(0))
```
<!-- /snippet -->

Move on when 8 in 10 of the last 100 episodes succeed:

<!-- snippet: curriculum.goal -->
```gdscript
static func eight_of_ten_succeed() -> RLLessonGoal:
	return RLLessonGoal.of(RLLessonGoal.Measure.SUCCESS_RATE, 0.8, RLLessonGoal.Compare.AT_LEAST, 100)
```
<!-- /snippet -->

The first two lessons have that goal:

<!-- snippet: curriculum.two_lessons -->
```gdscript
var near := RLLesson.named("near", eight_of_ten_succeed())
near.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(40.0, 100.0))
var farther := RLLesson.named("farther", eight_of_ten_succeed())
farther.with_value(FlagParams.FLAG_DISTANCE, RLParamRamp.over(100.0, 200.0, 10000))
```
<!-- /snippet -->

The last lesson puts the lava on the path. It has no goal and runs until training stops:

<!-- snippet: curriculum.last_lesson -->
```gdscript
var lava := RLLesson.named("lava")
lava.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(200.0, 300.0))
lava.with_value(FlagParams.LAVA_ON_PATH, RLParamConstant.of(1))
curriculum.lessons = [near, farther, lava]
```
<!-- /snippet -->

To build the file from code instead of the editor, put the script folded below in `flag_curriculum.gd` and add this
function to it:

<!-- snippet: curriculum.save -->
```gdscript
static func save_to(path: String) -> Error:
	return ResourceSaver.save(build(), path)
```
<!-- /snippet -->

Then make a new scene with one `Node` that has this script, and run it once (**F6**). It writes `flag_lessons.tres`:

<!-- snippet: curriculum.write_file -->
```gdscript
extends Node

@export var path := "res://flag_lessons.tres"


func _ready() -> void:
	FlagCurriculum.save_to(path)
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> the whole script that builds the lessons</summary>

<!-- snippet: curriculum.in_code -->
```gdscript
class_name FlagCurriculum
extends RefCounted

static func build() -> RLCurriculum:
	var curriculum := RLCurriculum.new()
	curriculum.param_set = FlagParams
	curriculum.base = RLLesson.new().with_value(FlagParams.LAVA_ON_PATH, RLParamConstant.of(0))
	var near := RLLesson.named("near", eight_of_ten_succeed())
	near.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(40.0, 100.0))
	var farther := RLLesson.named("farther", eight_of_ten_succeed())
	farther.with_value(FlagParams.FLAG_DISTANCE, RLParamRamp.over(100.0, 200.0, 10000))
	var lava := RLLesson.named("lava")
	lava.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(200.0, 300.0))
	lava.with_value(FlagParams.LAVA_ON_PATH, RLParamConstant.of(1))
	curriculum.lessons = [near, farther, lava]
	return curriculum


static func eight_of_ten_succeed() -> RLLessonGoal:
	return RLLessonGoal.of(RLLessonGoal.Measure.SUCCESS_RATE, 0.8, RLLessonGoal.Compare.AT_LEAST, 100)
```
<!-- /snippet -->

</details>

## Train and watch the lessons

Choose **Train > Check scene**. It says `curriculum with 3 lessons, parameters match the parameter script`. Then click
**Train**, and follow the [Curriculum card](../systems/curriculum.md#train-and-watch) on the **Runs** page.

## What you see

In a test run without a window, training took less than a minute:

- The second lesson started after about 8,000 steps, the last after about 22,000.
- The reward fell below zero when the lava moved onto the path, then climbed. The run stopped at 0.7, after about 47,000 steps.
- The model reached the flag of the real game in about 6 of 10 episodes.

Your game scene has no curriculum, so it plays with the values in `flag_params.gd`: the hardest game.

## The whole agent

<details>
<summary><code>flag_agent.gd</code></summary>

<!-- snippet: curriculum.whole_script -->
```gdscript
class_name FlagAgent
extends RLAgent2D

enum Move { STAY, LEFT, RIGHT, UP, DOWN }

const DIRECTIONS: Dictionary[Move, Vector2] = {
	Move.STAY: Vector2.ZERO, Move.LEFT: Vector2.LEFT, Move.RIGHT: Vector2.RIGHT, Move.UP: Vector2.UP, Move.DOWN: Vector2.DOWN,
}

const FIELD_SIZE := 400.0
const SPEED := 200.0
const MIN_GAP := 60.0
const SPOT_ATTEMPTS := 32

static var TO_FLAG := RLObservationKey.vector2(&"to_flag", -FIELD_SIZE, FIELD_SIZE)
static var TO_LAVA := RLObservationKey.vector2(&"to_lava", -FIELD_SIZE, FIELD_SIZE)

class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
var _last_end := Vector2.ZERO

@export var flag: Node2D
@export var lava: Node2D

@onready var player := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_FLAG, flag.position - player.position)
	obs.add(TO_LAVA, lava.position - player.position)


func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	player.position = player.position.clamp(Vector2.ZERO, Vector2(FIELD_SIZE, FIELD_SIZE))


func _on_episode_begin() -> void:
	var params: FlagParams = RLParams.of(self, FlagParams)
	player.position = _new_start()
	flag.position = _flag_spot(params.flag_distance)
	lava.position = _lava_spot(params.lava_on_path)


## A random spot; where the last episode ended is kept, so the flag and the lava stay away from it.
func _new_start() -> Vector2:
	_last_end = player.position
	return _random_spot()


func _flag_spot(distance: float) -> Vector2:
	var spot := player.position
	for attempt in SPOT_ATTEMPTS:
		spot = player.position + Vector2.from_angle(rng.randf() * TAU) * distance
		if Rect2(Vector2.ZERO, Vector2.ONE * FIELD_SIZE).has_point(spot) and spot.distance_to(_last_end) >= MIN_GAP:
			break
	return spot.clamp(Vector2.ZERO, Vector2.ONE * FIELD_SIZE)


func _lava_spot(on_path: bool) -> Vector2:
	var taken := [player.position, flag.position, _last_end]
	var spot := Vector2.ZERO
	for attempt in SPOT_ATTEMPTS:
		spot = _midway(rng.randf_range(0.4, 0.6)) if on_path else _random_spot()
		if taken.all(func(other: Vector2) -> bool: return spot.distance_to(other) >= MIN_GAP):
			break
	return spot


func _midway(share: float) -> Vector2:
	return player.position.lerp(flag.position, share)


func _random_spot() -> Vector2:
	return Vector2(rng.randf_range(0.0, FIELD_SIZE), rng.randf_range(0.0, FIELD_SIZE))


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

**Next:** [Curriculum](../systems/curriculum.md) · [Train faster](train-faster.md) ·
[When it does not learn](when-it-does-not-learn.md)
