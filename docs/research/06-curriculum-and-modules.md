# 6. Curriculum and modules

In this chapter you add your own behavior to an Academy, and write your own curriculum. An **Academy module** is a node
you drop under the `RLAcademy`; it can add a callback, a parameter source, a curriculum and more to training, with no
change to the plugin. You build two: one gives every run a plateau watch (the callback from
[chapter 5](05-training-loop.md)), and one trains in a staircase of distances, with its own rule for when to take the
next step.

A **curriculum** teaches a hard task in easy lessons first. A **lesson** is one set of game settings, the **parameters**
of the task, that the agent must master before the next. The agent reads the parameters at the start of each episode.

## What you'll build

A scene of eight agents on a line (`LineAgent`) under one Academy, with two modules:

```text
StaircaseChase (RLAcademy)
├── Staircase (StaircaseModule)
├── Plateau (PlateauModule)
├── Agent1 (LineAgent)
├── ...
└── Agent8 (LineAgent)
```

Each agent starts in the middle of a line and must walk to a target. The target is `distance` away, to the left or
the right. The staircase starts at distance 1 and moves to 2, 4, 6 and 8 as the agents succeed.

## Before you start

You need [chapter 5](05-training-loop.md) and the game-dev chapter on curriculum
([7. Curriculum](../gamedev/07-curriculum.md)). The built-in curriculum, the `RLCurriculumLearning` node with an
`RLCurriculum` resource, is the reference implementation for everything below. Read it when this chapter is not enough.

## Steps

### 1. Declare the parameters in the game

The game says what a curriculum may change with a small class of exported properties. The range on a property is
the range a lesson may draw from. The agent reads it at the start of each episode with `RLParams.of`:

<!-- snippet: line_chase.agent -->
```gdscript
class_name LineAgent
extends RLAgent2D

enum Move { LEFT, STAY, RIGHT }

const HALF_FIELD := 10.0
const REACH := 0.75
const STEPS: Dictionary[Move, float] = {Move.LEFT: -1.0, Move.STAY: 0.0, Move.RIGHT: 1.0}

static var TO_TARGET := RLObservationKey.scalar(&"to_target", -HALF_FIELD, HALF_FIELD)
static var REACHED := RLRewardSource.named(&"reached")
static var FINAL_DISTANCE := RLMetric.game(&"final_distance")


class LineParams:
	@export_range(1.0, 8.0) var distance := 3.0


class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()
var target := 0.0
@onready var rng := RL.rng_for(self)


func _on_episode_begin() -> void:
	var params: LineParams = RLParams.of(self, LineParams)
	position.x = 0.0
	target = params.distance if rng.randf() < 0.5 else -params.distance


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_TARGET, target - position.x)


func _on_actions() -> void:
	position.x = clampf(position.x + STEPS[act.move.value], -HALF_FIELD, HALF_FIELD)
	if absf(target - position.x) < REACH:
		add_reward(1.0, REACHED)
		end_episode(RL.EpisodeResult.SUCCESS)


func _on_episode_ended(_summary: RLEpisodeSummary) -> void:
	record(FINAL_DISTANCE, absf(target - position.x))
```
<!-- /snippet -->

`RLParams.of(self, LineParams)` returns a `LineParams` filled with the current draw. Without a curriculum it holds the
defaults, so the game plays on its own. The `LineParams` class alone:

<!-- snippet: line_chase.params -->
```gdscript
class LineParams:
	@export_range(1.0, 8.0) var distance := 3.0
```
<!-- /snippet -->

On the C# side the same fields are a struct. `FieldSchema.For<T>()` turns it into named slots, with the names in
snake_case (`Distance` becomes `distance`), which is how the GDScript class finds them:

<!-- snippet: academy_modules.params -->
```csharp
/// <summary>The task parameters the staircase draws; the game reads them with <c>RLParams.of(self, LineParams)</c>.</summary>
public struct StaircaseParams
{
    [Range(1f, 8f)] public float Distance;
}
```
<!-- /snippet -->

### 2. Use the built-in lessons from code

Before you write a controller, know what the built-in one gives you. A `LessonPlan` is a base set of values and a
list of `Lesson`s. Each lesson has values and, optionally, a `LessonGoal`. `LessonSource.From` checks the plan against
the fields and `CurriculumDriver.Own` wraps the source in the object a session drives:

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

A `LessonGoal` has these parts:

| Part | Meaning |
|---|---|
| `Measure` | `SuccessRate`, `Reward`, `EpisodeLength`, `Steps` or `Metric` (the mean of a game metric). |
| `Threshold` | The value to reach. |
| `Compare` | `AtLeast` (default) or `AtMost`. |
| `Window` | How many episodes count (100 by default). The window starts empty in every lesson and must be full. |
| `MinSteps` | Steps the lesson lasts at least (0 by default). |
| `Metric` | The metric a `Metric` goal reads. |

Only episodes drawn from the current lesson count. The driver checks the goal after every update. When it is met, the
driver moves to the next lesson and tells you:

<!-- snippet: academy_modules.goal_met -->
```csharp
driver.OnEpisodeEnded("chaser", episode);
var next = driver.AfterUpdate("chaser", totalSteps: 1_024);
```
<!-- /snippet -->

`GoalProgress` says where the goal stands (`Value`, `Count`, `Met`). The editor shows it on the Overview tab of the run, in the Curriculum card.

### 3. Write a controller

A lesson goal is one rule. To use another, write a controller. `IParamController` has one job: own the current
`ParamTable` (what the next episodes draw) and say, after each update, whether it changed. `ParamController` is the base
that does the rest: it versions the tables (a table gets a new version only when its content changes), keeps overrides,
and saves its state.

`StaircaseController` draws one distance until enough recent episodes succeeded, then the next distance:

<!-- snippet: academy_modules.controller -->
```csharp
/// <summary>Draws one distance until enough of the recent episodes succeed, then the next distance.</summary>
public sealed class StaircaseController : ParamController
{
    readonly IReadOnlyList<float> _distances;
    readonly float _successRate;
    readonly int _minEpisodes;
    int _step;

    public StaircaseController(FieldSchema fields, IReadOnlyList<float> distances, float successRate, int minEpisodes) : base(fields)
    {
        _distances = distances;
        _successRate = successRate;
        _minEpisodes = minEpisodes;
        PublishStep(keepVersion: false);
    }

    public int Step => _step;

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

    protected override void SaveState(StateWriter w) => w.Ints("step", [_step]);

    protected override void LoadState(StateReader r)
    {
        _step = Math.Clamp(r.Ints("step")[0], 0, _distances.Count - 1);
        PublishStep(keepVersion: true);
    }

    bool PublishStep(bool keepVersion) =>
        Publish(new StageRef(_step), $"distance {_distances[_step]}", [new ConstantParam(_distances[_step])], keepVersion: keepVersion);
}
```
<!-- /snippet -->

What each part does:

- `Publish(stage, label, values)` makes a table current. `StageRef` is the lesson's index. The values are one
  `ParamDistribution` per field: `ConstantParam` always draws the same number, `RangeParam` draws from a range.
- `OnUpdate(ctx)` runs after each update. `ctx.Episodes` holds the recent episodes of the current table only: episodes
  drawn from an older table never arrive, so a lesson never counts the last one's results.
- `SaveState` and `LoadState` keep the controller's own state in checkpoints. On load, publish the table again with
  `keepVersion: true`, so the run continues with the same table version.

A controller is a plain object, so you test it without a game. Feed it episodes and read the table:

<!-- snippet: academy_modules.feed_controller -->
```csharp
var controller = new StaircaseController(Fields, Distances, successRate: 0.8f, minEpisodes: 5);
var context = new CurriculumContext();
Finish(context, controller.Current, successes: 4, failures: 1);
bool changed = controller.OnUpdate(context);
```
<!-- /snippet -->

And check it survives a save:

<!-- snippet: academy_modules.save_load -->
```csharp
var saved = new StateWriter();
controller.Save(saved);
var resumed = new StaircaseController(Fields, Distances, 0.8f, 5);
resumed.Load(StateReader.FromBytes(saved.ToBytes(), new DiagnosticList()));
```
<!-- /snippet -->

### 4. Wrap the controller in a source

An `IParameterSource` makes controllers. It is the object a curriculum node gives the driver: how many lessons there
are, what each is called, and how to make a controller for one run.

<!-- snippet: academy_modules.source -->
```csharp
/// <summary>The parameter source of a staircase of distances: one stage per distance.</summary>
public sealed class Staircase(IReadOnlyList<float> distances, float successRate, int minEpisodes) : IParameterSource
{
    public int StageCount => distances.Count;

    public IParamController CreateController(CurriculumSetup setup) =>
        new StaircaseController(setup.Fields, distances, successRate, minEpisodes);

    public string StageName(StageRef stage) => $"distance {distances[stage.Index]}";
}
```
<!-- /snippet -->

The `CurriculumDriver` is what a session runs. It passes the controller only the episodes of its current table, calls
it after every update, and reports a lesson change:

<!-- snippet: academy_modules.driver -->
```csharp
var driver = CurriculumDriver.Own(new Staircase(Distances, successRate: 0.8f, minEpisodes: 5), setup);
var table = driver.Table!;
for (int i = 0; i < 5; i++) driver.OnEpisodeEnded("chaser", Episode(EpisodeResult.Success, table));
var changed = driver.AfterUpdate("chaser", totalSteps: 512);
```
<!-- /snippet -->

### 5. Write the module

A module is a node that extends `RLAcademyModule` (the [Overview](01-overview.md#3-add-it-under-the-academy) added a
first one). Its hooks are all optional:

| Hook | Use |
|---|---|
| `ConfigureRun(RunSetup)` | Once per run, before any agent is ready. Supply a curriculum, a ranking and a parameter provider. |
| `CreateCallback()` | One callback for each session, and one more for the scene check. |
| `CreateTransform()` | A step transform for each session. |
| `CreateRoute(diagnostics)` | How a session's updates are made (one process is the default). |

`Behaviors` (a list in the Inspector) limits a module to some behaviors. Empty means all.

The staircase module builds the source and driver, and hands them to the run setup. `setup.Curriculum` is what every
session of its behaviors drives. `setup.State` is saved with each checkpoint, so a resumed run continues on its step.
The parameter provider turns a draw into the values the game reads:

<!-- snippet: academy_modules.staircase_module -->
```csharp
/// <summary>An Academy module that trains in a staircase of distances: add it under the <c>RLAcademy</c>.</summary>
[GlobalClass]
public partial class StaircaseModule : RLAcademyModule
{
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

    static ParamDraw Draw(CurriculumDriver driver, Godot.Collections.Dictionary values)
    {
        var flat = new float[driver.Fields.Size];
        var draw = driver.Draw(flat);
        foreach (var slot in driver.Fields.Slots) values[slot.Name] = flat.AsSpan(slot.Offset, slot.Size).ToArray();
        return draw;
    }
}
```
<!-- /snippet -->

The plateau module is shorter. It only has a callback:

<!-- snippet: academy_modules.plateau_module -->
```csharp
/// <summary>An Academy module that gives every session a <see cref="PlateauWatch"/>.</summary>
[GlobalClass]
public partial class PlateauModule : RLAcademyModule
{
    [Export] public int Patience { get; set; } = 10;

    protected internal override TrainingCallback? CreateCallback() => new PlateauWatch(Patience);
}
```
<!-- /snippet -->

### 6. Add the modules to the scene

In the scene, select the `RLAcademy` and add the two nodes as children. Godot lists your module classes, because
`[GlobalClass]` registers them. Build first (**Build** at the top right of the editor), or the classes are missing.

On the **Staircase** node the Inspector shows **Distances** (1, 2, 4, 6, 8), **Success Rate** (0.9) and **Min Episodes**
(10), and **Behaviors** from the base class. On **Plateau** it shows **Patience** (40).

## What you see

Start training the scene. The console line of each update names the lesson (`stage 1 of 5`). The agents' targets
move farther out each lesson. In this example the first lesson passes in a couple of updates, and the run ends in
lesson 5 when the mean reward reaches its **RLStopAtReward** (0.9).

The run folder's `run.json` holds a `curriculum` section and your `research.plateau` section. The Overview tab shows the
lessons with the built-in Curriculum card, because the staircase is a curriculum like any other
([chapter 9](09-extending-the-editor.md) adds the plateau).

GodotRL's own tests run the C# examples and train the module scene for real: the lessons go up one at a time, the
agents draw only the distances of the staircase, and the run ends at the goal.

## Next

- [7. Multiple processes](07-multiple-processes.md): run a module on workers and train on more cores.
- [8. Models and inference](08-models-and-inference.md): read and play the model the run wrote.
- [9. Extending the editor](09-extending-the-editor.md): show the plateau section in the editor.
- [5. The training loop](05-training-loop.md): the callback underneath the module.
