# 7. Curriculum

In this chapter you teach a hard task in easy lessons. You let the game read its settings from the current lesson, write
the lessons in the Inspector, say when an agent has learned one, and watch the lessons go by in the editor.

A curriculum is a series of lessons. A lesson is a set of game settings the agent must master before the next lesson
begins: the first is easy, the last is the real game. This helps when the agent almost never earns a reward in the real
game, so that it has nothing to learn from.

## What you'll build

A flag run: the player has to reach a flag that is far away, with lava on the way. The same game, played with no lessons,
is not learned. With three lessons it is: the flag starts close by, then moves away, and only in the last lesson does lava
lie on the path.

```text
FlagRun (Node2D)                  Training (RLAcademy)
├── Field (ColorRect)             ├── Curriculum (RLCurriculumLearning)
├── Flag (RLRewardArea2D)         ├── Arenas (RLArenaCopies)
├── Lava (RLRewardArea2D)         └── Camera (Camera2D)
└── Player (CharacterBody2D)
    └── Agent (RLAgent2D)
```

| Lesson | Flag distance | Lava on the path | The lesson is done when |
|---|---|---|---|
| `near` | 40 to 100 | no | the success rate reaches 0.8 over 100 episodes |
| `farther` | 100, moving to 200 over 10,000 steps | no | the same |
| `lava` | 200 to 300 | yes | (the last lesson: training stops at the reward goal) |

## Before you start

You need a game with an agent and a training scene ([Getting started](01-getting-started.md)), rewards that end episodes
with a result ([Rewards and episodes](05-rewards-and-episodes.md)), and the Academy ([Training](06-training.md)). The flag
run is built like the lava field of chapter 5: the flag and the lava are reward areas (the flag pays 1 and ends the episode
with **Success**, the lava pays -1 and ends it with **Failure**), and the agent has a **Step Penalty** of 0.001 and **Max
Steps** 150. This game pays no reward for getting closer, so the agent is only rewarded when it reaches the flag or the lava.

## Steps

### 1. See why the game needs lessons

Make the training scene of the game with an **RLStopAtReward** at **Reward** 0.7 and train it. The reward starts below zero and stays
there: after 150 thousand steps, 74 updates, the mean episode reward is still about -0.16. The agent has learned to stand
still, because that is the only thing that never touches the lava. -0.15 is what 150 decisions of the step penalty cost.
It never reached the flag by chance often enough to learn that the flag pays.

### 2. Let the game read its settings

The settings a lesson can change go in a script of their own: a class of plain variables with their default values. Here
the flag's distance and whether the lava lies on the path to it:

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

Two things to know about it:

- `@export_range` sets the range a lesson can draw the value from, and the editor shows it. A variable can be a decimal
  number, a whole number, an on/off value, an enum, or a `Vector2` or `Vector3`.
- The default values are the real game. Without a curriculum (in your game scene, or in the game you ship) nothing draws
  anything and every variable keeps its default: the flag is 250 away and the lava is on the path.

The names of the variables are how lessons find them, so the script also keeps them as constants
(`FlagParams.FLAG_DISTANCE`, `FlagParams.LAVA_ON_PATH`).

Now read the values when each episode begins. `RLParams.of(self, FlagParams)` returns a `FlagParams` filled with the values
this episode was drawn with:

<!-- snippet: curriculum.episode_begin -->
```gdscript
func _on_episode_begin() -> void:
	var params: FlagParams = RLParams.of(self, FlagParams)
	player.position = _new_start()
	flag.position = _flag_spot(params.flag_distance)
	lava.position = _lava_spot(params.lava_on_path)
```
<!-- /snippet -->

The values are drawn once for each episode (for an arena with several agents, once for each reset of the arena). `RLParams`
works from the agent, from any node under it, and from an `RLEnvironment`. `RLParams.lesson_of(self)` is the number of the
current lesson, counting from 0, or -1 when no curriculum is running.

### 3. Add the curriculum to the training scene

1. Open the training scene. Select the **RLAcademy** root and add a child node of type **RLCurriculumLearning**. (It is an
   Academy module, a node that adds a feature to the Academy.)
2. Next to **Curriculum**, choose **New RLCurriculum** and save it as `flag_lessons.tres`.
3. Click it. Next to **Param Set**, choose `flag_params.gd`.

![The RLCurriculumLearning node in the Inspector: the Curriculum file, and the Behaviors it covers](images/07-curriculum-node.png)

The node's **Behaviors** list picks the behaviors the lessons apply to. Leave every one unticked and the lessons apply to
all of them. The Academy's Inspector also lists the module and its lessons.

### 4. Write the lessons

The Inspector shows the curriculum as a lesson editor. Nothing is typed by hand: you pick names, pick how a value is drawn,
and type numbers.

![The lesson editor: the Param Set, the parameters with their ranges, the Base values and the first lessons](images/07-lesson-editor.png)

- **Parameters** lists what the parameter script offers, with the range of each.
- **Base** holds the values every lesson starts from. Click **Add parameter…** and pick **Lava On Path**. Leave it as
  **Constant** and off.
- **Lessons** holds the lessons in order. Click **Add lesson** and type its name. The arrows move a lesson earlier or later,
  the bin removes it.

In a lesson, **Add parameter…** adds a setting. Each has a name and a way of being drawn (a **Constant**, a **Range**, a
**Ramp** or a **Choice**):

| Way | Settings | What an episode gets |
|---|---|---|
| **Constant** | **Value** | The same value every episode. |
| **Range** | **Min**, **Max** | A random value from **Min** to **Max**, both included. A whole-number setting gets whole numbers. |
| **Ramp** | **From**, **To**, **Steps** | A value that moves from **From** to **To** over **Steps** training steps of the lesson, then stays at **To**. Every episode at one moment gets the same value. |
| **Choice** | **Options**, **Weights** | One of the **Options**, picked by **Weights** (equal when there are none). |

A value outside the range the parameter script declares is reported in the Inspector and by the scene check. A lesson
that leaves a parameter out keeps its value from the latest earlier lesson that set it, else from **Base**, else from the
value the script declares. That is why the `farther` lesson needs no **Lava On Path**: it is off from **Base**.

Set up the three lessons of the table above. The ramp is in `farther`:

![The farther lesson with a Ramp for the flag distance, then the lava lesson, Add lesson, Revisit Share and Save at Completion](images/07-lessons-ramp-and-last.png)

### 5. Say when a lesson is learned

A lesson ends when its goal is met. Every lesson but the last needs one: click **Add goal** in the lesson. The last lesson
has no goal; it runs until the training stops. The settings of a goal:

| Setting | What it means |
|---|---|
| **Measure** | What is measured: **Success Rate** (the share of the episodes that ended in success), **Reward** (the mean episode reward), **Episode Length** (the mean number of decisions), **Steps** (the training steps the lesson has run) or **Metric** (the mean of a metric your game records, over the last **Window** updates; pick it in the **Metric** list, which lists the metrics your agents declare with `RLMetric.game`, or use `RLLessonGoal.for_metric()` in code). |
| **Threshold** | The value to reach. A success rate is from 0 to 1. |
| **Compare** | **At Least** or **At Most** the threshold. |
| **Window** | The number of episodes (updates, for a metric) the measure averages over. The default is 100; a goal made with `RLLessonGoal.for_metric()` defaults to 10. **Steps** has no window. |
| **Min Steps** | The fewest steps the lesson lasts. The default is 0. |

The window starts empty in every lesson and must be full before the goal can be met, so a lesson lasts at least a window of
episodes. Only episodes played with the lesson's final values count: while a ramp is still moving, nothing counts.

An **RLStopAtReward** counts only in the last lesson. A high reward in an easy lesson does not stop the training,
unless you turn on its **Any Lesson**.

### 6. Check and train

Open the **Train** menu and choose **Check scene**. A scene with lessons adds a line to the report:

![A passed scene check with the line "curriculum with 3 lessons, parameters match the parameter script"](images/07-check-scene.png)

Then click **Train**. The agents play the first lesson, and move on one lesson at a time. In a test run this took 5 seconds
without a window: the first lesson ended after about 6 thousand steps, the second after about 20 thousand, and the reward
passed 0.7 in the last lesson at about 50 thousand. A model trained like this reaches the flag in about 7 of 10 episodes
of the real game.

Open the **GodotRL** tab's **Runs** page and the **Overview** tab of the run. While a run has lessons it has a **Curriculum** card:

- **Lesson** is the lesson that plays now, of how many (`2 of 3`), and **In this lesson** the steps it has run.
- **Goal** is what the lesson measures against its threshold (`success rate ≥ 80%`), **Now** its value, and **Window** how
  many of the window's episodes it holds (`0 of 100`). **Now** says `(met)` when the goal is met.
- The **Episode reward** chart has a dashed line at each lesson change. The chip at the top says `lesson 2/3`.

![The Overview tab of a run in its second lesson: the Curriculum card shows Lesson 2 of 3, the steps in this lesson and the goal, success rate at least 80%, and the chip at the top says lesson 2/3](images/07-curriculum-card.png)

The **Agent** dock names the lesson of the agent you inspect. The Academy sends `lesson_changed(behavior, lesson)` at each
change; `lesson` is the number of the new lesson, from 0. The run keeps a model for every lesson: the **Use Model…** dialog
lists them as **Lesson 1 complete**, **Best of lesson 1** and so on. The files count from 0 like `lesson`, so
`stage_0_complete.rlmodel` is **Lesson 1 complete**. The final model records the lesson it was trained
in ([Shipping a model](11-shipping-a-model.md#1-know-the-model-files) lists the files). A run you resume goes on in the lesson it stopped in.

### 7. Build the lessons in code

The Inspector edits a plain resource, and you can make the same one in code. This is the curriculum of the chapter. A
lesson has a name and a goal (`RLLesson.named(name, goal)`), and `with_value(name, how)` sets a parameter. The four ways to
draw a value are `RLParamConstant.of()`, `RLParamRange.between()`, `RLParamRamp.over()` and `RLParamChoice.among()`:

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

To get a file for the **Curriculum** slot, save it with `ResourceSaver.save()`. Add this to the class and call
`FlagCurriculum.save_to()` once, with a `res://` path such as `res://flag_lessons.tres`:

<!-- snippet: curriculum.save -->
```gdscript
static func save_to(path: String) -> Error:
	return ResourceSaver.save(build(), path)
```
<!-- /snippet -->

The `flag_lessons.tres` of this chapter was made this way, and the example's test checks that the file and the code
describe the same lessons.

### 8. More settings

- **Revisit Share** (0 to 0.5, default 0) is the share of episodes that replay a random earlier lesson, so the agent does not
  forget it. Those episodes never count toward a goal.
- **Save at Completion** (on by default) saves the model when a lesson is complete.
- A curriculum with no lessons only has **Base**: every episode draws the base values. That is a way to randomize the game
  without lessons.

## What you see

- The Academy has an **RLCurriculumLearning** child, and the Inspector shows the lessons of `flag_lessons.tres`.
- The scene check says the curriculum has 3 lessons and its parameters match the parameter script.
- Training goes through the lessons, the **Curriculum** card of the run shows where it is, and it stops in the last lesson at **Stop at
  Reward** 0.7.
- The model plays the real game, with no lessons, because the game's own script holds its real values.

## The whole script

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

## Next

- [Training](06-training.md): the Academy and the training scene.
- [Watching training](08-watching-training.md): the Runs page in depth.
- [Rewards and episodes](05-rewards-and-episodes.md): the success rate that most lessons use as their goal.
