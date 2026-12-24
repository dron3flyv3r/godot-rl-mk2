# Curriculum

A curriculum teaches a hard task in easy **lessons**: sets of game settings the agent masters one after the other.

<!-- snippet: curriculum.two_lessons -->
```gdscript
var near := RLLesson.named("near", eight_of_ten_succeed())
near.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(40.0, 100.0))
var farther := RLLesson.named("farther", eight_of_ten_succeed())
farther.with_value(FlagParams.FLAG_DISTANCE, RLParamRamp.over(100.0, 200.0, 10000))
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [say what lessons can change](#say-what-lessons-can-change) · [read it in your game](#read-it-in-your-game) · [add the curriculum](#add-the-curriculum) · [write the lessons](#write-the-lessons) · [say when a lesson is learned](#say-when-a-lesson-is-learned) · [train and watch](#train-and-watch)
- **Advanced:** [shuffle without lessons](#shuffle-the-game-without-lessons) · [revisit old lessons](#come-back-to-old-lessons) · [use your own goal](#move-on-by-a-number-from-your-game) · [draw your own values](#draw-values-your-own-way) · [drive it from C#](#drive-it-from-c)
- **Fix a problem:** [the game never changes](#the-game-never-changes) · [a lesson never ends](#a-lesson-never-ends) · [training does not stop at my reward](#training-does-not-stop-at-my-reward)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

The example is a flag run. A player has to reach a flag that is far away, with lava on the way. An agent that starts on the
full task rarely touches the flag, so it has nothing to learn from. With lessons the flag starts close, moves away, and
only then does the lava move onto the path.

## Say what lessons can change

Put those settings in a script of their own, as plain variables:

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

The values written here are your real game. Without a curriculum, every variable keeps them.

<details>
<summary><b>Read more:</b> what a parameter can be</summary>

A parameter can be a decimal number, a whole number, an on/off value, an enum, a `Vector2` or a `Vector3`.

`@export_range` sets the range a lesson may draw from. A lesson that asks for a value outside it is reported in the
Inspector and by **Check scene**.

Lessons find a parameter by the name of its variable. The constants (`FlagParams.FLAG_DISTANCE`) keep that name in one place
for code.

</details>

## Read it in your game

Call `RLParams.of()` when an episode begins, and build the episode from what you get:

<!-- snippet: curriculum.episode_begin -->
```gdscript
func _on_episode_begin() -> void:
	var params: FlagParams = RLParams.of(self, FlagParams)
	player.position = _new_start()
	flag.position = _flag_spot(params.flag_distance)
	lava.position = _lava_spot(params.lava_on_path)
```
<!-- /snippet -->

It hands you a `FlagParams` filled with this episode's values. The same code runs when you play the game yourself.
The values are drawn once for each episode. `RLParams.of()` works from the agent, any node under it, or an
`RLEnvironment`.

If an `RLEnvironment` sets up your game, read the values in `_on_reset()` instead:

<!-- snippet: curriculum.on_reset -->
```gdscript
func _on_reset() -> void:
	var params: FlagParams = RLParams.of(self, FlagParams)
	lava.visible = params.lava_on_path
	lava.monitoring = params.lava_on_path
```
<!-- /snippet -->

All agents under one environment get the same values, drawn once per reset. To show which lesson is on, ask
`RLParams.lesson_of()`. It counts from 0, and is -1 without a curriculum:

<!-- snippet: curriculum.lesson_of -->
```gdscript
## 1 in the first lesson; 0 without lessons.
func lesson_number() -> int:
	return RLParams.lesson_of(self) + 1
```
<!-- /snippet -->

## Add the curriculum

Open your training scene and add an `RLCurriculumLearning` node under the `RLAcademy`:

```text
Training (RLAcademy)
├── Curriculum (RLCurriculumLearning)
└── Arenas (RLArenaCopies)
```

In its **Curriculum** setting choose **New RLCurriculum** and save it, for example as `flag_lessons.tres`. Then set its
**Param Set** to your parameter script.

The node's **Behaviors** list picks who the lessons apply to. Leave every one unticked for all of them.

## Write the lessons

Click the curriculum. The Inspector shows a lesson editor:

![The lesson editor: Param Set, the parameters with their ranges, the Base values, and the lessons with their goals and settings](images/curriculum-lesson-editor.png)

- **Base** holds the values every lesson starts from.
- **Add lesson** adds a lesson. The arrows move it, the bin removes it.
- **Add parameter…** picks a setting and how it is drawn.

There are four ways to draw a value:

- **Constant**: the same value every episode.
- **Range**: a random value from **Min** to **Max**, both included. A whole-number setting gets whole numbers.
- **Ramp**: moves from **From** to **To** over **Steps** training steps, then stays.
- **Choice**: one of the **Options**, picked by **Weights**.

![The end of the lesson editor: a Ramp in one lesson, the last lesson without a goal, Add lesson, Revisit Share and Save at Completion](images/curriculum-lessons.png)

You can also build the same resource in code. Start with the script and the base:

<!-- snippet: curriculum.base -->
```gdscript
curriculum.param_set = FlagParams
curriculum.base = RLLesson.new().with_value(FlagParams.LAVA_ON_PATH, RLParamConstant.of(0))
```
<!-- /snippet -->

Then the lessons with a goal. `eight_of_ten_succeed()` is the goal, shown in the next task:

<!-- snippet: curriculum.two_lessons -->
```gdscript
var near := RLLesson.named("near", eight_of_ten_succeed())
near.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(40.0, 100.0))
var farther := RLLesson.named("farther", eight_of_ten_succeed())
farther.with_value(FlagParams.FLAG_DISTANCE, RLParamRamp.over(100.0, 200.0, 10000))
```
<!-- /snippet -->

An on/off value is written 0 (off) or 1 (on). The last lesson has no goal. It runs until training stops:

<!-- snippet: curriculum.last_lesson -->
```gdscript
var lava := RLLesson.named("lava")
lava.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(200.0, 300.0))
lava.with_value(FlagParams.LAVA_ON_PATH, RLParamConstant.of(1))
curriculum.lessons = [near, farther, lava]
```
<!-- /snippet -->

A lesson only lists what changes. Anything else keeps the value of the latest earlier lesson that set it, else the **Base**
value, else the value in your script.

## Say when a lesson is learned

Give every lesson but the last a goal. In the Inspector it is **Add goal**; in code:

<!-- snippet: curriculum.goal -->
```gdscript
static func eight_of_ten_succeed() -> RLLessonGoal:
	return RLLessonGoal.of(RLLessonGoal.RLMeasure.SUCCESS_RATE, 0.8, RLLessonGoal.RLCompare.AT_LEAST, 100)
```
<!-- /snippet -->

This one is met when 8 of 10 episodes end in success, counted over the last 100. Only episodes that end with
`RL.EpisodeResult.SUCCESS` count as successes: see [environments and episodes](environments-and-episodes.md).

A goal can measure:

- **Success Rate**: the share of episodes that ended in success.
- **Reward**: the mean episode reward.
- **Episode Length**: the mean number of decisions.
- **Steps**: the training steps the lesson has run.
- **Metric**: [a number your game records](#move-on-by-a-number-from-your-game).

**Compare** says whether the value must be **At Least** or **At Most** the **Threshold**. A success rate is from 0 to 1.

<details>
<summary><b>Read more:</b> when the goal is checked</summary>

The goal is checked after each update of the training. For episode goals the **Window** starts empty in every lesson and
must be full, so the lesson lasts at least that many episodes. A metric goal's window counts updates, and a **Steps** goal
has none. **Min Steps** makes a lesson last longer.

**Window** is 100 unless you change it, and 10 for a goal made with `RLLessonGoal.for_metric()`. **Min Steps** is 0.

While a ramp is still moving nothing counts: the goal measures the lesson's final values only.

With several behaviors, each fills its own window, and all of them have to pass.

</details>

## Train and watch

Run **Train > Check scene** first: it reports lessons that do not fit your parameter script. Then click **Train**. The run's
**Overview** tab has a **Curriculum** card:

![The Curriculum card of a run: Lesson 2 of 3, the steps in this lesson and the goal, success rate at least 80%](images/curriculum-card.png)

- **Lesson** and **In this lesson**: which lesson plays, and for how many steps.
- **Goal**, **Now** and **Window**: the target, the value so far (`(met)` once reached) and how full the window is.

The charts get a dashed line at each new lesson, the chip says `lesson 2/3`, and the **Agent** dock names the lesson of the
agent you pick. A resumed run goes on in the lesson it stopped in.

To react to a new lesson in code, connect to the Academy's `lesson_changed` signal:

<!-- snippet: curriculum.lesson_changed -->
```gdscript
func _ready() -> void:
	academy.lesson_changed.connect(_on_lesson_changed)


func _on_lesson_changed(behavior: RLBehavior, lesson: int) -> void:
	print("%s starts lesson %d" % [behavior.get_display_name(), lesson + 1])
```
<!-- /snippet -->

> [!NOTE]
> The run keeps a model for every finished lesson, unless you turn **Save at Completion** off. Files count from 0, so `stage_0_complete.rlmodel` is **Lesson 1 complete**
> in **Use Model…**, beside **Best of lesson 1**. The final model records the lesson it was trained in.
> See [behaviors and models](behaviors-and-models.md).

---

# Advanced

## Shuffle the game without lessons

A curriculum with no lessons draws the **Base** values in every episode. This is domain randomization:

<!-- snippet: curriculum.no_lessons -->
```gdscript
var every_game := RLLesson.new()
every_game.with_value(FlagParams.FLAG_DISTANCE, RLParamRange.between(40.0, 300.0))
every_game.with_value(FlagParams.LAVA_ON_PATH, RLParamChoice.among([0, 1], [1.0, 3.0]))
curriculum.base = every_game
```
<!-- /snippet -->

Here the lava is on the path in three episodes of four.

## Come back to old lessons

Set **Revisit Share** so that some episodes replay an earlier lesson, and the agent does not forget it:

<!-- snippet: curriculum.revisit -->
```gdscript
curriculum.revisit_share = 0.1
```
<!-- /snippet -->

Revisits never count for a goal. The share goes up to 0.5.

## Move on by a number from your game

Record the number in your agent with `record()`:

<!-- snippet: curriculum.record_metric -->
```gdscript
static var DISTANCE_LEFT := RLMetric.game(&"distance_left")


func _on_episode_ended(_summary: RLEpisodeSummary) -> void:
	record(DISTANCE_LEFT, player.position.distance_to(flag.position))
```
<!-- /snippet -->

Then make the lesson's goal read it. This one is met when episodes end within 40 of the flag:

<!-- snippet: curriculum.metric_goal -->
```gdscript
var close_enough := RLLessonGoal.for_metric(
		MeasuredFlagAgent.DISTANCE_LEFT, 40.0, RLLessonGoal.RLCompare.AT_MOST, 3)
var near := RLLesson.named("near", close_enough)
```
<!-- /snippet -->

The last number is the window. For a metric it counts updates, not episodes.

## Draw values your own way

A new way to draw is two halves with the same id: a resource in GDScript for the Inspector, and a kind in C# that draws.
This example picks small values more often. To add one, add three files. The built-in `constant` kind (`RLParamConstant`,
`ConstantParam`) is the smallest to read beside them.

```text
flag_param_log_range.gd   extends RLParamValue: kind(), args(), describe(), field_properties()
LogRangeParam.cs          extends ParamDistribution: Kind, Draw(), Describe(), Write()
LogRangeKind.cs           extends ParamDistributionKind: Id, Accepts(), Read()
```

Start with the resource and its settings:

<!-- snippet: curriculum.log_range_value -->
```gdscript
@tool
class_name FlagParamLogRange
extends RLParamValue
## A draw between min and max that picks small values more often than large ones.

@warning_ignore("shadowed_global_identifier")
@export var min := 1.0
@warning_ignore("shadowed_global_identifier")
@export var max := 10.0
```
<!-- /snippet -->

Name its kind, and hand the C# side the numbers:

<!-- snippet: curriculum.log_range_kind -->
```gdscript
func kind() -> StringName:
	return &"guide.log_range"


func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"min": flat_of(min, Vector3.ZERO, field, problems),
			&"max": flat_of(max, Vector3.ZERO, field, problems)}
```
<!-- /snippet -->

In C#, a `ParamDistribution` draws the value:

<!-- snippet: curriculum.log_range_draw -->
```csharp
public override void Draw(Rng rng, Span<float> into) =>
    into[0] = min * MathF.Pow(max / min, (float)rng.NextDouble());
```
<!-- /snippet -->

A `ParamDistributionKind` with the same id reads the numbers and checks them:

<!-- snippet: curriculum.log_range_reader -->
```csharp
public override ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics)
{
    float min = r.Floats("min")[0], max = r.Floats("max")[0];
    if (min <= 0 || max < min)
        diagnostics.Error(CurriculumCodes.BadValue, field.Name, $"{field.Label}: needs 0 < min <= max.");
    return new LogRangeParam(min, max);
}
```
<!-- /snippet -->

The classes are found by themselves. Use the new value like the built-in ones, or pick it in the lesson editor:

<!-- snippet: curriculum.log_range_use -->
```gdscript
far.with_value(FlagParams.FLAG_DISTANCE, FlagParamLogRange.between(40.0, 300.0))
```
<!-- /snippet -->

`describe()` and `Describe()` name the draw in a few words. `field_properties()` names the settings the Inspector limits to
the parameter's range, and `Accepts()` says which parameters the kind can draw. [The complete example](#the-complete-example)
has all of it.

## Drive it from C#

A label or any other node can ask the curriculum node where training stands:

<!-- snippet: curriculum.read_progress -->
```csharp
public string Describe()
{
    if (Curriculum?.Progress is not { Goal: { } goal } progress) return "";
    return $"lesson {Curriculum.Lesson + 1}: {goal.Label} {progress.Value:0.00}, goal {goal.Threshold}";
}
```
<!-- /snippet -->

To build lessons in C#, describe them as a `LessonPlan` and let a `CurriculumDriver` run it
(namespace `GodotRL.Curriculum`). `fields` lists the parameters of the `StaircaseParams` struct shown below, and `declared`
holds the value of each when no lesson sets it:

<!-- snippet: academy_modules.lesson_plan -->
```csharp
var near = new Lesson("near", new Dictionary<string, ParamDistribution> { ["distance"] = new ConstantParam(1f) },
    new LessonGoal(GoalMeasure.SuccessRate, Threshold: 0.9, Window: 10));
var far = new Lesson("far", new Dictionary<string, ParamDistribution> { ["distance"] = new ConstantParam(8f) });
var fields = FieldSchema.For<StaircaseParams>();
float[] declared = [3f];
var problems = new DiagnosticList();
var source = LessonSource.From(new LessonPlan(null, [near, far]), fields, declared, problems)!;
var setup = new CurriculumSetup(fields, SeedSequence.Root(3).Spawn("curriculum"), problems);
var driver = CurriculumDriver.Own(source, setup);
```
<!-- /snippet -->

Hand the driver every ended episode (an `EpisodeSummary`), and call `AfterUpdate` after each policy update with the
behavior's name and the step count. It returns the new lesson when one starts, else `null`:

<!-- snippet: academy_modules.goal_met -->
```csharp
driver.OnEpisodeEnded("chaser", episode);
var next = driver.AfterUpdate("chaser", totalSteps: 1_024);
```
<!-- /snippet -->

To decide in your own way when to move on, write a `ParamController`. Its `OnUpdate` publishes the next values. This one
moves to the next distance once enough recent episodes succeeded:

<!-- snippet: curriculum.controller_update -->
```csharp
public override bool OnUpdate(CurriculumContext ctx)
{
    if (_step == _distances.Count - 1 || ctx.Episodes.Count < _minEpisodes) return false;
    int successes = 0;
    foreach (var episode in ctx.Episodes)
        if (episode.Result == EpisodeResult.Success) successes++;
    if (successes < _successRate * ctx.Episodes.Count) return false;
    _step++;
    return PublishStep(keepVersion: false);
}
```
<!-- /snippet -->

An Academy module then puts it in the place of `RLCurriculumLearning`. In C# the parameters are a struct. The game still
reads them with `RLParams.of()` and its own parameter class: the field `Distance` fills the var `distance`.

<!-- snippet: academy_modules.params -->
```csharp
/// <summary>The task parameters the staircase draws; the game reads them with <c>RLParams.of(self, LineParams)</c>.</summary>
public struct StaircaseParams
{
    [Range(1f, 8f)] public float Distance;
}
```
<!-- /snippet -->

<!-- snippet: curriculum.module_setup -->
```csharp
[Export] public float[] Distances { get; set; } = [1f, 2f, 4f, 6f, 8f];
[Export(PropertyHint.Range, "0,1,0.01")] public float SuccessRate { get; set; } = 0.9f;
[Export] public int MinEpisodes { get; set; } = 10;

protected internal override void ConfigureRun(RunSetup setup)
{
    var fields = FieldSchema.For<StaircaseParams>();
    var staircase = new Staircase(Distances, SuccessRate, MinEpisodes);
    var driver = CurriculumDriver.Own(staircase, new CurriculumSetup(fields, setup.Seeds.Spawn("curriculum"), setup.Diagnostics));
    setup.Curriculum = driver;
    setup.State.Add("staircase", driver);
    setup.RegisterParamProvider((agent, reset, values) => Draw(driver, values));
}
```
<!-- /snippet -->

See [training loop and modules](training-loop-and-modules.md) for how to write the module.

---

# Fix a problem

## The game never changes

Lessons apply whenever a scene runs under an `RLAcademy` that has an `RLCurriculumLearning` node. **Preview model** of the
training scene plays the first lesson. A scene without them uses the values in your script. Check that:

- the training scene has the node under its `RLAcademy`, with a curriculum set;
- your game reads `RLParams.of()` in `_on_episode_begin()` or `_on_reset()`, not once in `_ready()`;
- the node's **Behaviors** list is empty or has your behavior.

## A lesson never ends

- For **Success Rate**, your episodes must end with `RL.EpisodeResult.SUCCESS`.
- A ramp is still moving: the goal waits for it.
- The window is not full yet: **Now** and **Window** on the card show how far it is.

## Training does not stop at my reward

With lessons, `RLStopAtReward` counts only in the last lesson, so an easy lesson cannot end the run. Turn on **Any Lesson**
to change that. See [academy and training](academy-and-training.md).

---

# Reference

## The curriculum

### RLCurriculum

<!-- api: RLCurriculum -->
**Settings in the Inspector**

- **Param Set** (`param_set`): The parameter script: a class of typed vars whose values are your game's defaults.
- **Base** (`base`): Values every lesson starts from.
- **Lessons** (`lessons`): The lessons, in the order they are learned. The last one runs until training stops.
- **Revisit Share** (`revisit_share`, default `0.0`): The share of episodes that replay a random earlier lesson, so the agent does not forget it. They never count toward a goal.
- **Save At Completion** (`save_at_completion`, default `true`): Saves `stage_<n>_complete.rlmodel` in the run folder when lesson n (counting from 0) is complete.
<!-- /api -->

### RLLesson

<!-- api: RLLesson -->
**Settings in the Inspector**

- **Name** (`name`, default `""`): The lesson's name, shown in the editor and in run details. An unnamed lesson is shown as `Lesson <n>`, counting from 0.
- **Values** (`values`): What this lesson changes: a var name of the parameter script -> how its value is drawn.
- **Goal** (`goal`): When the lesson is learned. Needed on every lesson but the last; the last one's goal is not used.

**Functions you call**

- `named(name: String, goal: RLLessonGoal = null) -> RLLesson`: A new lesson with a name and, unless it is the last one, a goal.
- `with_value(param: StringName, value: RLParamValue) -> RLLesson`: Sets how `param` (a var of the parameter script) is drawn in this lesson, and returns the lesson.
<!-- /api -->

### RLLessonGoal

<!-- api: RLLessonGoal -->
**Settings in the Inspector**

- **Measure** (`measure`, default `SUCCESS_RATE`): What is measured.
- **Threshold** (`threshold`, default `0.8`): The value the measure has to reach. A success rate goes from 0 to 1.
- **Compare** (`compare`, default `AT_LEAST`): Whether the measure has to be at least or at most the threshold.
- **Window** (`window`, default `100`): How many episodes the goal averages over (updates, for a metric). Not used by a STEPS goal.
- **Min Steps** (`min_steps`, default `0`): The fewest training steps the lesson lasts.
- **Metric** (`metric`): The metric a METRIC goal reads, by its full name (`game/<name>`). Pick it in the Inspector, or make the goal with `for_metric()`.

**Functions you call**

- `for_metric(metric: RLMetric, threshold: float, compare := AT_LEAST, window := 10) -> RLLessonGoal`: A goal on a number your game records: the mean of `metric` over the last `window` updates.
- `of(measure: RLMeasure, threshold: float, compare := AT_LEAST, window := 100) -> RLLessonGoal`: A goal on episodes: `measure` over the last `window` episodes.

**Enums**

- `RLMeasure`: What a goal measures.
  - `SUCCESS_RATE`: Share of the window's episodes that ended with RL.EpisodeResult.SUCCESS.
  - `REWARD`: Mean episode reward over the window.
  - `EPISODE_LENGTH`: Mean episode length over the window.
  - `STEPS`: Steps in the lesson (a schedule: no window).
  - `METRIC`: Mean of a game metric over the last `window` updates that recorded it.
- `RLCompare`: Which side of the threshold passes: `AT_LEAST` or `AT_MOST`.
  - `AT_LEAST`
  - `AT_MOST`
<!-- /api -->

## The node

### RLCurriculumLearning

It also has **Behaviors**, which every Academy module has: the behaviors the lessons apply to, all of them when empty.

<!-- api: RLCurriculumLearning -->
**Settings in the Inspector**

- **Curriculum** (`Curriculum`): The `RLCurriculum` with the lessons.

**Properties**

- `Lessons`: Every lesson with the values it ends up with. Null before the run, or when the curriculum has errors.
- `Lesson`: The current lesson, counting from 0; -1 without lessons or before the run.
- `Progress`: How far the current lesson's goal is, as of the last update; null before the run.
- `TableKey`: The key a module of your own watches to follow the lesson's values across processes; null before the run.
- `StageCount`: How many lessons the curriculum has. Read it once the run has started.

**Functions you call**

- `StageName(StageRef stage) -> string`: A lesson's name. Read it once the run has started.
<!-- /api -->

## Reading parameters

### RLParams

<!-- api: RLParams -->
**Functions you call**

- `of(node: Node, param_set: Script) -> Object`: An instance of `param_set` with the values of `node`'s current episode. Read it in `_on_episode_begin()` (in an `RLEnvironment`: in `_on_reset()`) or later.
- `lesson_of(node: Node) -> int`: The lesson `node`'s current episode was drawn from, counting from 0; -1 without lessons.
<!-- /api -->

## Values

### RLParamValue

The base of the four kinds. See [draw values your own way](#draw-values-your-own-way).

<!-- api: RLParamValue -->
**Functions you override**

- `kind() -> StringName` (required): The id of the C# distribution kind that draws this value.
- `args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary` (required): The numbers the C# kind reads, by key. Turn a value into the parameter's form with `flat_of()`; add what is wrong to `problems`.
- `describe() -> String` (required): What this draws, in a few words.
- `field_properties() -> Array[StringName]` (required): The names of the settings that hold a value of the parameter (not a number of steps or a weight): the Inspector limits these to the parameter's range.

**Functions you call**

- `flat_of(number: float, vector: Vector3, field: RLField, problems: Array[RLDiagnostic]) -> PackedFloat32Array`: `number` (or `vector`, for a vector parameter) in the form `args()` returns; a value the parameter cannot take is added to `problems`.
<!-- /api -->

### RLParamConstant

<!-- api: RLParamConstant -->
**Settings in the Inspector**

- **Value** (`value`, default `0.0`): The value of a number, whole number, enum or bool parameter.
- **Vector** (`vector`, default `Vector3.ZERO`): The value of a Vector2 (x, y) or Vector3 parameter.

**Functions you call**

- `of(value: float) -> RLParamConstant`: A constant for a number parameter.
<!-- /api -->

### RLParamRange

<!-- api: RLParamRange -->
**Settings in the Inspector**

- **Min** (`min`, default `0.0`): The smallest value drawn.
- **Max** (`max`, default `1.0`): The largest value drawn.
- **Min Vector** (`min_vector`, default `Vector3.ZERO`): The lower corner for a Vector2 (x, y) or Vector3 parameter; each part is drawn on its own.
- **Max Vector** (`max_vector`, default `Vector3.ONE`): The upper corner for a Vector2 or Vector3 parameter.

**Functions you call**

- `between(min: float, max: float) -> RLParamRange`: A range for a number parameter.
<!-- /api -->

### RLParamChoice

<!-- api: RLParamChoice -->
**Settings in the Inspector**

- **Options** (`options`): The values to pick from, for a number, whole number, enum or bool parameter.
- **Vector Options** (`vector_options`): The values to pick from, for a Vector2 (x, y) or Vector3 parameter.
- **Weights** (`weights`): How often each option is picked, one weight for each. Empty: all equally often.

**Functions you call**

- `among(options: PackedFloat64Array, weights := PackedFloat64Array()) -> RLParamChoice`: A choice between numbers, with optional weights.
<!-- /api -->

### RLParamRamp

<!-- api: RLParamRamp -->
**Settings in the Inspector**

- **From** (`from`, default `0.0`): The value at the start.
- **To** (`to`, default `1.0`): The value at the end.
- **From Vector** (`from_vector`, default `Vector3.ZERO`): The start for a Vector2 (x, y) or Vector3 parameter.
- **To Vector** (`to_vector`, default `Vector3.ONE`): The end for a Vector2 or Vector3 parameter.
- **Steps** (`steps`, default `100000`): How many training steps the way from the start to the end takes.

**Functions you call**

- `over(from: float, to: float, steps: int) -> RLParamRamp`: A ramp for a number parameter.
<!-- /api -->

## The complete example

<details>
<summary>The parameters and the lessons built in code</summary>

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
	return RLLessonGoal.of(RLLessonGoal.RLMeasure.SUCCESS_RATE, 0.8, RLLessonGoal.RLCompare.AT_LEAST, 100)
```
<!-- /snippet -->

<!-- snippet: curriculum.save -->
```gdscript
static func save_to(path: String) -> Error:
	return ResourceSaver.save(build(), path)
```
<!-- /snippet -->

</details>

<details>
<summary>The agent, under the player</summary>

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

<details>
<summary>A value drawn your own way: the resource and the C# classes</summary>

<!-- snippet: curriculum.whole_log_range_value -->
```gdscript
@tool
class_name FlagParamLogRange
extends RLParamValue
## A draw between min and max that picks small values more often than large ones.

@warning_ignore("shadowed_global_identifier")
@export var min := 1.0
@warning_ignore("shadowed_global_identifier")
@export var max := 10.0


static func between(min_: float, max_: float) -> FlagParamLogRange:
	var value := FlagParamLogRange.new()
	value.min = min_
	value.max = max_
	return value


func kind() -> StringName:
	return &"guide.log_range"


func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"min": flat_of(min, Vector3.ZERO, field, problems),
			&"max": flat_of(max, Vector3.ZERO, field, problems)}


func field_properties() -> Array[StringName]:
	return [&"min", &"max"]


func describe() -> String:
	return "%s … %s, small values more often" % [min, max]
```
<!-- /snippet -->

<!-- snippet: curriculum.whole_log_range_param -->
```csharp
using System;
using GodotRL.Curriculum;
using GodotRL.Discovery;
using GodotRL.Seeding;
using GodotRL.State;

namespace FlagGuide;

/// <summary>Draws between two positive numbers, evenly on a logarithmic scale.</summary>
public sealed class LogRangeParam(float min, float max) : ParamDistribution
{
    public override ParamDistributionKind Kind => Catalog<ParamDistributionKind>.Of<LogRangeKind>();

    public override void Draw(Rng rng, Span<float> into) =>
        into[0] = min * MathF.Pow(max / min, (float)rng.NextDouble());

    public override string Describe() => $"{min} … {max}, small values more often";

    public override void Write(StateWriter w)
    {
        w.Floats("min", [min]);
        w.Floats("max", [max]);
    }
}
```
<!-- /snippet -->

<!-- snippet: curriculum.whole_log_range_kind -->
```csharp
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.State;

namespace FlagGuide;

/// <summary>The <c>guide.log_range</c> kind, found by the catalog: reads a <see cref="LogRangeParam"/> for one number.</summary>
public sealed class LogRangeKind : ParamDistributionKind
{
    public override string Id => "guide.log_range";
    public override bool Accepts(FieldSlot field) => field.Size == 1 && !field.Space.IsDiscrete;

    public override ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics)
    {
        float min = r.Floats("min")[0], max = r.Floats("max")[0];
        if (min <= 0 || max < min)
            diagnostics.Error(CurriculumCodes.BadValue, field.Name, $"{field.Label}: needs 0 < min <= max.");
        return new LogRangeParam(min, max);
    }
}
```
<!-- /snippet -->

</details>

---

**Next:** [Academy and training](academy-and-training.md) · [Environments and episodes](environments-and-episodes.md) ·
[Editor and debugging](editor-and-debugging.md)
