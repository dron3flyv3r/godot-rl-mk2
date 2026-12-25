# Write an Academy module

An **Academy module** is a node under `RLAcademy` that steers a whole training run, with no change to the plugin:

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

**Steps:** [declare the parameters](#declare-what-the-lessons-change) · [write the controller](#write-the-controller) · [make a source](#make-a-source) · [write the module](#write-the-module) · [add the plateau watch](#add-the-plateau-watch) · [build the scene](#build-the-scene) · [test the controller](#test-the-controller)

## What you'll build

Eight agents walk a line to a target. A [curriculum](../systems/curriculum.md) of your own starts the target 1 away, then
moves it to 2, 4, 6 and 8 as the agents succeed. A second module ends a run that stops improving.

```text
StaircaseChase (RLAcademy)
├── Staircase (StaircaseModule)
├── Plateau (PlateauModule)
├── Agent1 (LineAgent)
├── ...
├── Agent8 (LineAgent)
└── StopAtReward (RLStopAtReward)
```

You write these files. The C# snippets leave out their `using` lines: see [Namespaces](how-godotrl-works.md#namespaces).

```text
line_agent.gd            the agent
StaircaseParams.cs       what the lessons change
StaircaseController.cs   when to move on
Staircase.cs             the lessons
StaircaseModule.cs       puts them into the run
PlateauWatch.cs          ends a run that stops improving
PlateauModule.cs         puts it into the run
```

## Declare what the lessons change

The game says what may change, and the range a value may be drawn from:

<!-- snippet: line_chase.params -->
```gdscript
class LineParams:
	@export_range(1.0, 8.0) var distance := 3.0
```
<!-- /snippet -->

The agent reads the current values when an episode begins:

<!-- snippet: line_chase.episode_begin -->
```gdscript
func _on_episode_begin() -> void:
	var params: LineParams = RLParams.of(self, LineParams)
	position.x = 0.0
	target = params.distance if rng.randf() < 0.5 else -params.distance
```
<!-- /snippet -->

Without a curriculum `RLParams.of()` returns the defaults, so the game still plays on its own. The rest of the agent is
ordinary:

<!-- snippet: line_chase.step -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_TARGET, target - position.x)


func _on_actions() -> void:
	position.x = clampf(position.x + STEPS[act.move.value], -HALF_FIELD, HALF_FIELD)
	if absf(target - position.x) < REACH:
		add_reward(1.0, REACHED)
		end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

<details>
<summary>The whole agent</summary>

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

</details>

In C# the same values are a struct. The field `Distance` fills the var `distance`:

<!-- snippet: academy_modules.params -->
```csharp
/// <summary>The task parameters the staircase draws; the game reads them with <c>RLParams.of(self, LineParams)</c>.</summary>
public struct StaircaseParams
{
    [Range(1f, 8f)] public float Distance;
}
```
<!-- /snippet -->

## Write the controller

A **controller** says what the next episodes draw. Extend `ParamController` and move on in `OnUpdate`:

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

`OnUpdate` runs after each update. `ctx.Episodes` holds only episodes drawn from the current values, so a step never
counts the results of the one before. Publish the values, and save the step so a resumed run goes on from it:

<!-- snippet: academy_modules.controller_state -->
```csharp
protected override void SaveState(StateWriter w) => w.Ints("step", [_step]);

protected override void LoadState(StateReader r)
{
    _step = Math.Clamp(r.Ints("step")[0], 0, _distances.Count - 1);
    PublishStep(keepVersion: true);
}

bool PublishStep(bool keepVersion) =>
    Publish(new StageRef(_step), $"distance {_distances[_step]}", [new ConstantParam(_distances[_step])], keepVersion: keepVersion);
```
<!-- /snippet -->

`Publish` takes the lesson's index (`StageRef`), a label and one distribution per field: `ConstantParam` always draws the
same number, `RangeParam` draws from a range. Call it in the constructor too, so there are values from the start. After a
load, pass `keepVersion: true`.

<details>
<summary><b>Read more:</b> what ParamController does for you</summary>

It gives the values a new version only when their content changes, keeps the fields you override with `Set()` above
whatever you publish, and saves both in checkpoints next to your own state. `GoalProgress` says where a goal stands
(`Value`, `Count`, `Met`); override it if your rule has one.

</details>

<details>
<summary>The whole controller</summary>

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

</details>

## Make a source

An `IParameterSource` names the lessons and makes a controller for each run:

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

> [!NOTE]
> If lessons with goals are all you need, use the built-in
> [`LessonPlan`](../systems/curriculum.md#drive-it-from-c) and write no controller.

## Write the module

`ConfigureRun` runs once, before any agent is ready. Give the run your curriculum there. The built-in module to read
beside yours is `RLCurriculumLearning`:

<!-- snippet: academy_modules.module_configure -->
```csharp
var fields = FieldSchema.For<StaircaseParams>();
var staircase = new Staircase(Distances, SuccessRate, MinEpisodes);
var driver = CurriculumDriver.Own(staircase, new CurriculumSetup(fields, setup.Seeds.Spawn("curriculum"), setup.Diagnostics));
setup.Curriculum = driver;
setup.State.Add("staircase", driver);
setup.RegisterParamProvider((agent, reset, values) => Draw(driver, values));
```
<!-- /snippet -->

- `setup.Curriculum` is what the sessions of the module's behaviors follow.
- `setup.State` is saved in each checkpoint, so a resumed run continues on its step.
- The parameter provider turns a draw into the values `RLParams.of()` reads.

<details>
<summary>The whole module</summary>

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

</details>

## Add the plateau watch

`PlateauWatch` is a callback that ends the run when the reward has not gained for a number of updates. Copy it into your
project. [The training loop page](../systems/training-loop-and-modules.md#add-a-section-to-the-run) explains it.

<details>
<summary>The whole callback: <code>PlateauWatch</code></summary>

<!-- snippet: training_loop.plateau -->
```csharp
/// <summary>Ends the run when the reward has not gained for <paramref name="patience"/> updates in a row.</summary>
public sealed class PlateauWatch(int patience, float minGain = 0.01f) : TrainingCallback, IRunSection, IStateful
{
    public static readonly RunSectionKey SectionKey = new("research.plateau");
    public static readonly Metric SinceBest = new("research.plateau/updates_since_best", MetricGroup.Learning, MetricFormat.Count, Reduce.Last);

    public const string BestRewardMetadata = "research_best_reward";

    float _best = float.NegativeInfinity;
    int _updatesSinceBest;

    public RunSectionKey Key => SectionKey;
    public float? Best => float.IsFinite(_best) ? _best : null;
    public int UpdatesSinceBest => _updatesSinceBest;

    public override void OnProgress(in ProgressReading progress, TrainingContext ctx)
    {
        if (ctx.IsPreflight) return;
        if (progress.Reward > _best + minGain)
        {
            _best = progress.Reward;
            _updatesSinceBest = 0;
        }
        else _updatesSinceBest++;
        ctx.Record(SinceBest, _updatesSinceBest);
        if (_updatesSinceBest >= patience)
            ctx.Finish(FinishKind.StopCondition, string.Create(CultureInfo.InvariantCulture, $"no gain of {minGain} in {patience} updates (best {_best:0.###})"));
    }

    public override void OnExport(IDictionary<string, string> metadata, TrainingContext ctx)
    {
        if (Best is { } best) metadata[BestRewardMetadata] = best.ToString("R", CultureInfo.InvariantCulture);
    }

    public void Write(Utf8JsonWriter json)
    {
        json.WriteNumber(Keys.Patience, patience);
        json.WriteNumber(Keys.UpdatesSinceBest, _updatesSinceBest);
        if (Best is { } best) json.WriteNumber(Keys.BestReward, best);
    }

    public void Save(StateWriter w)
    {
        w.Floats(Keys.BestReward, [_best]);
        w.Ints(Keys.UpdatesSinceBest, [_updatesSinceBest]);
    }

    public void Load(StateReader r)
    {
        _best = r.Floats(Keys.BestReward)[0];
        _updatesSinceBest = r.Ints(Keys.UpdatesSinceBest)[0];
    }

    public static class Keys
    {
        public const string Patience = "patience", UpdatesSinceBest = "updates_since_best", BestReward = "best_reward";
    }
}
```
<!-- /snippet -->

</details>

Its module only hands every session one watch:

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

All a module can supply is under [RLAcademyModule](../systems/training-loop-and-modules.md#rlacademymodule).

## Build the scene

1. Build the C# project, or your classes are not in the list.
2. Make a scene with an `RLAcademy` at the root. Set **Progress Episodes** to 50, **Time Scale** to 16 and, on an
   `RLPpoConfig` in **Default Algorithm**, **Steps Per Update** 512, **Batch Size** 64 and **Epochs** 4.
3. Add eight `LineAgent` nodes, each with **Max Decisions** 30 and the same [behavior](../systems/behaviors-and-models.md).
4. Add **StaircaseModule** and **PlateauModule** under the academy. `[GlobalClass]` puts them in the **Create New Node** dialog.
5. Set **Patience** to 40 on the plateau module. Leave **Behaviors** empty on both: they then apply to every behavior.
6. Add an `RLStopAtReward` with **Reward** 0.9.

The staircase already has **Distances** 1, 2, 4, 6, 8, **Success Rate** 0.9 and **Min Episodes** 10.

## Test the controller

A controller is a plain object. Feed it episodes and ask if it moved:

<!-- snippet: academy_modules.feed_controller -->
```csharp
var controller = new StaircaseController(Fields, Distances, successRate: 0.8f, minEpisodes: 5);
var context = new CurriculumContext();
Finish(context, controller.Current, successes: 4, failures: 1);
bool changed = controller.OnUpdate(context);
```
<!-- /snippet -->

Check that it survives a save:

<!-- snippet: academy_modules.save_load -->
```csharp
var saved = new StateWriter();
controller.Save(saved);
var resumed = new StaircaseController(Fields, Distances, 0.8f, 5);
resumed.Load(StateReader.FromBytes(saved.ToBytes(), new DiagnosticList()));
```
<!-- /snippet -->

And run it through the `CurriculumDriver`, which is what a session does:

<!-- snippet: academy_modules.driver -->
```csharp
var driver = CurriculumDriver.Own(new Staircase(Distances, successRate: 0.8f, minEpisodes: 5), setup);
var table = driver.Table!;
for (int i = 0; i < 5; i++) driver.OnEpisodeEnded("chaser", Episode(EpisodeResult.Success, table));
var changed = driver.AfterUpdate("chaser", totalSteps: 512);
```
<!-- /snippet -->

## What you see

Train the scene. Each update's line names the lesson (`stage 1 of 5`), and the targets move farther out. The run ends in
lesson 5 when the mean reward reaches 0.9. The run's **Overview** tab shows the built-in **Curriculum** card, because
your staircase is a curriculum like any other. `run.json` has a `curriculum` section and `research.plateau`.

To run your module on several processes, see [where a module runs](../reference/multiple-processes.md#place-a-module).

**Next:** [Extend the editor](extend-the-editor.md) (show the plateau watch there) ·
[Test an extension](test-an-extension.md)
