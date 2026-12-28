# Training loop and modules

Run your own code while training runs: print a number, change a setting, or start a run from a script.

<!-- snippet: training_loop_and_modules.callback -->
```csharp
public sealed class RewardPrinter : TrainingCallback
{
    public override void OnProgress(in ProgressReading progress, TrainingContext ctx) =>
        GD.Print($"step {ctx.Clock.Steps}: reward {progress.Reward:0.00}");
}
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [run code during training](#run-code-during-training) · [add it to your scene](#add-it-to-your-scene) · [start training from a script](#start-training-from-a-script) · [check or play a scene](#check-or-play-a-scene) · [resume a run](#resume-a-run) · [train from the command line](#train-from-the-command-line)
- **Advanced:** [end a run](#end-a-run) · [record a number](#record-a-number) · [add a section to the run](#add-a-section-to-the-run) · [change a setting while training](#change-a-setting-while-training) · [keep state across a resume](#keep-state-across-a-resume) · [train without Godot](#train-without-godot) · [follow the loop](#follow-the-loop) · [add a launch mode](#add-a-launch-mode) · [add an extension](#add-an-extension) · [test an extension](#test-an-extension)
- **Fix a problem:** [the callback never runs](#the-callback-never-runs) · [the launchers pile up](#the-launchers-pile-up)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Run code during training

Write a C# class that extends `TrainingCallback` (in `GodotRL.Training`) and override the moments you care about:

<!-- snippet: training_loop_and_modules.callback -->
```csharp
public sealed class RewardPrinter : TrainingCallback
{
    public override void OnProgress(in ProgressReading progress, TrainingContext ctx) =>
        GD.Print($"step {ctx.Clock.Steps}: reward {progress.Reward:0.00}");
}
```
<!-- /snippet -->

`OnProgress` runs each time there is a new **progress reward**, the mean reward of the recent episodes.

> [!NOTE]
> The first progress reward comes only after enough episodes have ended (**Progress Episodes** on the `RLAcademy`, 100 by
> default).

<details>
<summary><b>Read more:</b> the other moments</summary>

A callback can also run when training starts and ends, before and after each update, when an episode ends, when a curriculum
changes lesson and after a [checkpoint](academy-and-training.md#resume-a-run), a saved point a run can go on from. All of them are listed under [TrainingCallback](#trainingcallback).

An **update** is one round of learning: the **policy**, the part of the agent that picks its actions, changes from the steps collected since the last one.

</details>

## Add it to your scene

A **module** is a node that hands your callback to training. Extend `RLAcademyModule` (in `GodotRL`) and return the
callback:

<!-- snippet: training_loop_and_modules.module -->
```csharp
[GlobalClass]
public partial class RewardPrinterModule : RLAcademyModule
{
    protected internal override TrainingCallback CreateCallback() => new RewardPrinter();
}
```
<!-- /snippet -->

Build the C# project, then add the node **directly under** your `RLAcademy`:

```text
World (Node2D)
├── RLAcademy
│   └── RewardPrinterModule   ← your module
└── Agent
```

To give the module settings, export them like on any node:

<!-- snippet: research_overview.module -->
```csharp
[GlobalClass]
public partial class UpdateBudgetModule : RLAcademyModule
{
    [Export(PropertyHint.Range, "1,1000,1")]
    public int Updates { get; set; } = 10;

    protected internal override TrainingCallback CreateCallback() => new UpdateBudget(Updates);
}
```
<!-- /snippet -->

> [!NOTE]
> A module's **Behaviors** list limits it to those [behaviors](behaviors-and-models.md), the settings that agents of one
> kind share. Leave it empty for all of them.

## Start training from a script

Make an `RLLaunchRequest` that says what to do, and change the settings you want for this run:

<!-- snippet: training_loop_and_modules.start -->
```gdscript
func train(scene: String) -> RLLauncher:
	var request := RLLaunchRequest.train(scene)
	request.time_scale = 8.0
	request.total_steps = 200_000
	return launch(request)
```
<!-- /snippet -->

Hand the request to `RLLauncher.start()`, which runs the scene under the node you give it:

<!-- snippet: training_loop_and_modules.launch -->
```gdscript
func launch(request: RLLaunchRequest) -> RLLauncher:
	var launcher := RLLauncher.start(request, self)
	launcher.ended.connect(
			func(_check: RLSceneCheckReport) -> void: launcher.queue_free())
	if not launcher.problems.is_empty():
		launcher.queue_free()
	return launcher
```
<!-- /snippet -->

`ended` fires when the run is over. The launcher stays in the tree until you free it.

> [!NOTE]
> Stop conditions on the scene's `RLAcademy` still apply. See [Academy and training](academy-and-training.md).

## Check or play a scene

A **scene check** is a short run with random actions that reports problems before you train:

<!-- snippet: training_loop_and_modules.check -->
```gdscript
func check(scene: String) -> void:
	var launcher := launch(RLLaunchRequest.preflight(scene))
	for problem in launcher.problems:
		print(problem.message)
	launcher.ended.connect(func(report: RLSceneCheckReport) -> void:
		for problem in report.diagnostics:
			print(problem.message))
```
<!-- /snippet -->

A scene that cannot run, for example one without an `RLAcademy`, ends inside `start()`, before you can connect
`ended`. Read `launcher.problems` right after the call.

To run the scene without training, so agents play their model or their
[heuristic](behaviors-and-models.md#play-with-your-keyboard), your own code:

<!-- snippet: training_loop_and_modules.play -->
```gdscript
func play(scene: String) -> RLLauncher:
	return launch(RLLaunchRequest.play(scene))
```
<!-- /snippet -->

Neither writes a run folder.

To let one model file play every agent it fits, whatever their behaviors say, set the request's `model`. The file may lie
in a run folder.

## Record a game

A **recording** is a file with what the agents saw, did and earned at every decision. Nothing trains, and the game ends
after the last step:

<!-- snippet: training_loop_and_modules.recording -->
```gdscript
func record(scene: String) -> RLLauncher:
	var options := RLRecordOptions.new()
	options.steps = 500
	options.file = "user://first_try.rlrec"
	return launch(RLLaunchRequest.record(scene, options))
```
<!-- /snippet -->

Without a `file` the recording goes to `_recordings` in the runs folder.

To [compare models](../guides/compare-two-models.md), set `episodes` instead of `steps`. Every agent then records its share of whole
episodes. The first ones to end would mostly be the short ones.

## Resume a run

Pass the run folder, the one named after the date and time:

<!-- snippet: training_loop_and_modules.resume -->
```gdscript
func resume(scene: String, run_folder: String) -> RLLauncher:
	return launch(RLLaunchRequest.resume(scene, run_folder))
```
<!-- /snippet -->

Training continues from the newest checkpoint and writes into the same folder.

> [!WARNING]
> `RLAcademy.training_finished` gives you the folder of one behavior, inside the run folder. Pass its parent:
> `folder.get_base_dir()`.

## Train from the command line

Run the launcher scene and name your scene after `--`:

```sh
godot --headless --fixed-fps 60 --path . res://addons/godot_rl/training/Launch/rl_launcher.tscn -- --rl-scene=res://train.tscn
```

The process quits when the run ends, with exit code 0 when it went well.

---

# Advanced

## End a run

A callback ends the run with `ctx.Finish()`, giving the reason that is saved with the run:

<!-- snippet: research_overview.callback -->
```csharp
public sealed class UpdateBudget(int updates) : TrainingCallback
{
    public int Updates { get; } = updates > 0 ? updates : throw new ArgumentOutOfRangeException(nameof(updates));

    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        if (update.Update >= Updates)
            ctx.Finish(FinishKind.StopCondition, string.Create(CultureInfo.InvariantCulture, $"used its {Updates} updates"));
    }
}
```
<!-- /snippet -->

When all you need is a yes or no question, extend `StopCondition` (in `GodotRL.Training.Stopping`) instead and wrap
it in `StopWhen`:

<!-- snippet: training_loop.minimum_steps -->
```csharp
/// <summary>Met once the session has taken <paramref name="steps"/> steps: in an <see cref="AllOf"/>, a floor under the other conditions.</summary>
public sealed class MinimumSteps(long steps) : StopCondition
{
    public override string? Check(TrainingContext ctx) =>
        ctx.Clock.Steps >= steps ? string.Create(CultureInfo.InvariantCulture, $"took at least {steps:N0} steps") : null;
}
```
<!-- /snippet -->

`RewardReached` and `TimeElapsed` are built in. `AllOf` and `AnyOf` combine conditions, and nest. In plain C#, pass them to the
loop. `CueEnv` is the game from [Train without Godot](#train-without-godot) and `Config` is a `PpoConfig`:

<!-- snippet: training_loop.stop_all -->
```csharp
var stop = new StopWhen(new AllOf(new RewardReached(7.5f), new MinimumSteps(30_000)));
var result = TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 100_000, callbacks: [stop], seed: 3);
```
<!-- /snippet -->

Under an `RLAcademy` a node creates the condition: see
[Write a stop condition in C#](academy-and-training.md#write-a-stop-condition-in-c).

<details>
<summary><b>Read more:</b> goals, scene checks and errors</summary>

A scene check builds your callbacks too, with `ctx.IsPreflight` set, so a callback that keeps state returns early then.
`ctx.Finish()` there only leaves a note.

In plain C#, `SessionOptions.KeepTrainingAfterGoal` only logs a finish for a reached goal, and training goes on.

A group asks every member at every check, about once a second as well as after each progress reading, so count with
`ctx.Clock`, not with calls. `Finish.By` names what ended the run (`AllOf`), and `Finish.Detail` says why.

A callback that throws is reported as `training.callback_failed`, with the callback's name. In the game the run goes
on. In `TrainingLoop.Run` the run ends as failed.

</details>

## Record a number

`ctx.Record()` adds your own metric to the next update, and so to the run's charts. `Metric` is in `GodotRL.Keys`:

<!-- snippet: training_loop_and_modules.record -->
```csharp
public sealed class LongestEpisode : TrainingCallback
{
    public static readonly Metric Length = Metric.Game("longest_episode", Reduce.Max);

    public override void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx) =>
        ctx.Record(Length, episode.Length);
}
```
<!-- /snippet -->

The second argument of `Metric.Game` says how several values of one update become one. The value goes into the **next**
update's numbers, which a callback reads in `OnMetrics`:

<!-- snippet: training_loop.reward_tape -->
```csharp
sealed class RewardTape(List<float> rewards) : TrainingCallback
{
    public override void OnMetrics(MetricFrame frame, TrainingContext ctx)
    {
        if (frame.TryGet(Std.Metrics.EpisodeReward, out float reward)) rewards.Add(reward);
    }
}
```
<!-- /snippet -->

`CsvMetrics` writes them all as `step,metric,value` rows, the quickest way into a spreadsheet:

<!-- snippet: training_loop.csv -->
```csharp
var callbacks = new TrainingCallback[] { new PlateauWatch(patience: 50), new CsvMetrics(path) };
TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 2_048, callbacks, seed: 3);
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> metric names</summary>

A `Metric` is a name, a `MetricGroup` (its chart), a `MetricFormat` and a `Reduce`. The built-ins are in `Std.Metrics`.
`Metric.Game("cue_hits")` is written as `game/cue_hits`. A metric of your own needs an owner and a dot in its name, as
`research.plateau/updates_since_best` has: without one it is reported as `key.missing_owner`.

</details>

## Add a section to the run

A **run section** is a named part of what a run reports. A callback that is also an `IRunSection` is written into
`run.json` and into the live status the editor reads. `PlateauWatch` ends a run whose reward has stopped improving, and reports how close it is:

<!-- snippet: training_loop.plateau_class -->
```csharp
public sealed class PlateauWatch(int patience, float minGain = 0.01f) : TrainingCallback, IRunSection, IStateful
```
<!-- /snippet -->

`Write` fills its section, under a `Key` with an owner and a dot (`research.plateau`):

<!-- snippet: training_loop.plateau_section -->
```csharp
public void Write(Utf8JsonWriter json)
{
    json.WriteNumber(Keys.Patience, patience);
    json.WriteNumber(Keys.UpdatesSinceBest, _updatesSinceBest);
    if (Best is { } best) json.WriteNumber(Keys.BestReward, best);
}
```
<!-- /snippet -->

Pass it to a run like any callback:

<!-- snippet: training_loop.plateau_run -->
```csharp
var options = new SessionOptions { ProgressEpisodes = 20 };
var result = TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 200_000,
    callbacks: [watch], options: options, seed: 3);
```
<!-- /snippet -->

Read the section back from the run folder:

<!-- snippet: training_loop.read_run_json -->
```csharp
using var json = JsonDocument.Parse(File.ReadAllText(temp.Of(RunFolder.RunJson)));
var section = json.RootElement.GetProperty(PlateauWatch.SectionKey.Name);
```
<!-- /snippet -->

To add something to the model file's header, override `OnExport`:

<!-- snippet: training_loop.plateau_export -->
```csharp
public override void OnExport(IDictionary<string, string> metadata, TrainingContext ctx)
{
    if (Best is { } best) metadata[BestRewardMetadata] = best.ToString("R", CultureInfo.InvariantCulture);
}
```
<!-- /snippet -->

To show the section in the editor, see [Extend the editor](../guides/extend-the-editor.md).

<details>
<summary>The whole callback</summary>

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

## Change a setting while training

A **knob** is a training setting that may change during a run. `AnnealKnob` (in `GodotRL.Training.Callbacks`) moves one
along a `Schedule` (in `GodotRL.Config`):

<!-- snippet: training_loop_and_modules.anneal -->
```csharp
var schedule = Schedule.Linear(3e-4, 0.0);
var anneal = new AnnealKnob<float>(Std.Knobs.LearningRate, schedule);
var result = TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 4_096, callbacks: [anneal]);
```
<!-- /snippet -->

In your own callback, `ctx.Knob()` hands you the knob. Change it in `BeforeUpdate`.

## Keep state across a resume

A callback that implements `IStateful` is saved in every checkpoint:

<!-- snippet: training_loop.plateau_state -->
```csharp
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
```
<!-- /snippet -->

Open the folder with `RunFolder.Resume`, and the session restores everything from its checkpoint:

<!-- snippet: training_loop.resume -->
```csharp
var resumed = new PlateauWatch(patience: 50);
var env = new CueEnv(count: 8);
var context = new TrainerContext(env.Observation, env.Actions, SeedSequence.Root(3).Spawn("behavior")) { TotalSteps = 4_096 };
var options = new SessionOptions { Folder = RunFolder.Resume(temp.Path), TotalSteps = 4_096 };
var callbacks = new CallbackList(ErrorPolicy.Throw);
callbacks.Add(resumed);
using var session = new TrainingSession(context, Config, options, callbacks);
session.Begin();
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> what is not saved</summary>

The state is stored under `callbacks/<type name in snake_case>`. A `StopCondition` is not saved: it starts fresh. One whose
state must survive is a callback.

</details>

## Train without Godot

Implement `IVectorEnv` (in `GodotRL.Training`): many copies of your game, stepped together. The example, `CueEnv`,
lights one of three cues and pays 1 for pressing the matching button. First say what the policy sees and picks:

<!-- snippet: training_loop_and_modules.env_shape -->
```csharp
public int Count => count;
public ObservationSpec Observation { get; } = ObservationSpec.Vector(Cues);
public ActionSpec Actions { get; } = new(ActionBranch.Discrete("button", Cues));
```
<!-- /snippet -->

In `Step`, write one reward, one outcome and the next observation for each copy:

<!-- snippet: training_loop_and_modules.env_step -->
```csharp
for (int i = 0; i < count; i++)
{
    bool right = (int)actions[i] == _cue[i];
    rewards[i] = right ? 1f : 0f;
    _hits[i] = rewards[i];
    outcomes[i] = ++_presses[i] >= Length ? StepOutcome.Truncated : StepOutcome.Continued;
    Light(i, observations);
    if (outcomes[i] == StepOutcome.Continued) continue;
    observations.Slice(i * Cues, Cues).CopyTo(finalObservations.Slice(i * Cues, Cues));
    _presses[i] = 0;
    Light(i, observations);
}
```
<!-- /snippet -->

`Light()` picks a copy's next cue and writes its observation, and an episode is `Length` presses long. A copy whose
episode ended starts the next one in the same call. Write the last observation to `finalObservations` before you start
the next episode. Then train:

<!-- snippet: training_loop.run -->
```csharp
var result = TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 60_000,
    callbacks: [new StopWhen(new RewardReached(7.5f))], seed: 3);
```
<!-- /snippet -->

`TrainingLoop.Run` returns when the run ends. With `totalSteps: null` only a callback can end it.

> [!WARNING]
> The `totalSteps` argument replaces `SessionOptions.TotalSteps`.

A run that cannot start throws. A run that fails later returns, and `result.Finish` says why.

<details>
<summary><b>Read more:</b> step the loop yourself, save a run, use the Inspector's settings</summary>

To do something between steps, make the session and the loop yourself. A **session** is one behavior's training run:

<!-- snippet: training_loop.step -->
```csharp
var env = new CueEnv(count: 8);
var context = new TrainerContext(env.Observation, env.Actions, SeedSequence.Root(3).Spawn("behavior"))
{
    Behavior = "cue_presser",
};
var options = new SessionOptions { TotalSteps = 4_096, ProgressEpisodes = 20 };
using var session = new TrainingSession(context, Config, options, new CallbackList(ErrorPolicy.Throw));
var loop = new TrainingLoop(env, session);
while (loop.Step()) { }
```
<!-- /snippet -->

Nothing is written to disk until you give the session a run folder:

<!-- snippet: training_loop.folder -->
```csharp
var options = new SessionOptions { Folder = RunFolder.Create(temp.Path), TotalSteps = 2_048 };
var callbacks = new TrainingCallback[] { new PlateauWatch(patience: 50), new CheckpointEvery(updates: 2) };
TrainingLoop.Run(env, Config, totalSteps: 2_048, callbacks, options, seed: 3);
```
<!-- /snippet -->

The folder gets `model.rlmodel` (rewritten after each update), `best.rlmodel` (the best progress reward), `metrics.bin`,
`run.json` (status, finish reason, sections) and `checkpoints/update_<n>.rlckpt` (every `CheckpointEvery` updates). An
Academy run also writes `checkpoints/run_state.rlckpt` (the run as a whole), in the folder above its behaviors' folders.

An algorithm resource from the Inspector converts into the plain C# config:

<!-- snippet: training_loop_and_modules.inspector -->
```csharp
public static TrainResult TrainFromInspector(RLAlgorithmConfig inspectorConfig)
{
    var diagnostics = new DiagnosticList();
    var config = inspectorConfig.ToCore(diagnostics);
    if (diagnostics.HasErrors) throw new DiagnosticException(diagnostics);
    return TrainingLoop.Run(new CueEnv(count: 8), config, totalSteps: 4_096);
}
```
<!-- /snippet -->

</details>

## Follow the loop

The `RLAcademy` in Godot and `TrainingLoop` in plain C# drive the same `TrainingSession`. After each update the session does
these things, in this order:

1. Reads a progress candidate and lets the curriculum advance.
2. Builds the update's metrics and calls `OnMetrics`.
3. Writes the run folder.
4. Calls `AfterUpdate`, then `OnProgress`.
5. Checks the step budget, evaluates and writes a checkpoint, unless the run has ended.

<details>
<summary><b>Read more:</b> states, and where a module's parts run</summary>

A session is `Created`, then `Running`, then `Finished` or `Failed`. A scene check is a run of its own: its sessions are
in `Preflight` instead of `Running`, with a throwaway trainer and no folder. In plain C#, `session.BeginPreflight()` starts
one; `TrainingLoop.Run` skips it.

The Academy asks each module for a callback once per behavior in each run. Make your random streams in `ConfigureRun`,
from `setup.Seeds`.

With several processes, `Placement` says where a module runs: where training happens (the default), where the game runs, or
both. See [Multi-process](multi-process.md).

A module can supply more than a callback. In `ConfigureRun()` it can hand the run a [curriculum](curriculum.md), a way to
rank models or the parameters of each episode, listed under [RunSetup](#runsetup).

</details>

<details>
<summary><b>Read more:</b> the same run under an Academy, from a script</summary>

The Academy makes one session per behavior, collects every agent's decision into the arrays an `IVectorEnv` would fill
(`AgentStepper`), and writes the same run folder. Its [signals](academy-and-training.md#act-on-training-from-a-script) are
its version of callbacks. This script
trains a scene and listens:

<!-- snippet: training_loop.academy_run -->
```gdscript
func train(parent: Node, runs_folder: String) -> RLAcademy:
	var academy: RLAcademy = (load(SCENE) as PackedScene).instantiate()
	academy.runs_folder = runs_folder
	academy.update_finished.connect(_on_update_finished)
	academy.training_finished.connect(_on_training_finished)
	parent.add_child(academy)
	return academy


func _on_update_finished(_behavior: RLBehavior, _update: int, reward: float) -> void:
	rewards.append(reward)


func _on_training_finished(_behavior: RLBehavior, folder: String) -> void:
	run_folder = folder
```
<!-- /snippet -->

</details>

## Add a launch mode

A **launch mode** is what a request does with a scene. To add one, add a script that extends `RLLaunchMode`:

<!-- snippet: training_loop_and_modules.mode -->
```gdscript
class_name GuideDryRunMode
extends RLLaunchMode


func id() -> StringName:
	return &"guide.dry_run"


func label() -> String:
	return "Dry run"
```
<!-- /snippet -->

Set it on a request. This one builds the training sessions and writes no run folder, which is the default:

<!-- snippet: training_loop_and_modules.dry_run -->
```gdscript
func dry_run(scene: String) -> RLLauncher:
	var request := RLLaunchRequest.train(scene)
	request.mode = GuideDryRunMode.new()
	return launch(request)
```
<!-- /snippet -->

`writes_run()`, `builds_sessions()`, `is_check()` and `needs_academy()` change what a launch does. In `prepare()` a mode adds
nodes of its own to the scene before it runs.

Settings of your mode go in a class that extends `RLLaunchOptions`, with a typed variable for each. Return a new one from
`new_options()`, and every request of the mode has it in `options`.

## Add an extension

To add an op, a layer or a similar part, declare it in your game's C#. There is no list to add it to. This is a whole
op, an activation function:

<!-- snippet: research_testing.op -->
```csharp
public static class Softsign
{
    public static readonly OpKind Op = OpKind.Map("guide.softsign", "Softsign", Forward, Backward, OpTraits.Activation);

    static void Forward(ReadOnlySpan<float> x, Span<float> output, in OpArgs args)
    {
        for (int i = 0; i < x.Length; i++) output[i] = x[i] / (1f + MathF.Abs(x[i]));
    }

    static void Backward(in BackwardContext c, Span<Tensor?> inputGrads)
    {
        var slope = 1f - c.Output.Abs();
        inputGrads[0] = c.Grad * slope * slope;
    }
}
```
<!-- /snippet -->

`Forward` computes the values and `Backward` the gradient, and `Softsign.Op` is what you give a network. A layer is
declared the same way: see [Add a layer of your own](networks-and-layers.md#add-a-layer-of-your-own). For an algorithm,
see [Write your own algorithm](algorithms.md#write-your-own-algorithm).

Ids from outside the plugin start with an owner and a dot, such as `guide.softsign`.

<details>
<summary><b>Read more:</b> what is found, and how</summary>

A **catalog** is the list of one kind of part, which GodotRL builds by scanning every assembly marked
`[assembly: GodotRLExtension]`. Your game's assembly counts as marked, because the plugin's C# compiles into it. It picks
up public static readonly fields, classes with a parameterless constructor, and descriptor sources. Problems, such as two
parts with one id, are in the catalog's `Problems`.

GDScript parts, launch modes among them, are found by their `class_name`. A launch mode's `id()` is snake_case, and one from
outside the plugin starts with its owner (`lab.benchmark`). A check mode (`is_check()`) acts randomly for a number of ticks
and writes nothing. [How GodotRL works](../guides/how-godotrl-works.md) lists every place you can add to.

</details>

## Test an extension

A **conformance kit** (in `GodotRL.Testing`) checks your part against what GodotRL expects. For an op, give it a
reference to compare with:

<!-- snippet: research_testing.op_conformance -->
```csharp
public static void CheckSoftsign() => OpConformance.Check(SoftsignCase(SoftsignOf), Tolerance.Gradient);

static OpCase SoftsignCase(Func<double, double> reference) =>
    new(Softsign.Op, InputShapes: [[3, 4]], Domains: [InputDomain.Smooth],
        Run: x => x[0].Map(Softsign.Op), Reference: x => x[0].Select(v => reference(v)).ToArray());

static double SoftsignOf(double x) => x / (1.0 + Math.Abs(x));
```
<!-- /snippet -->

For a layer, give it settings and an input shape. `LearnedScale` is the name of the example's layer:

<!-- snippet: research_testing.layer_conformance -->
```csharp
public static void CheckLearnedScale()
{
    var settings = new LearnedScaleSettings();
    LayerConformance.Check(LayerType.Of(settings), settings, new ShapeList(Shape.Of(4)), Tolerance.Gradient);
}
```
<!-- /snippet -->

A failed check throws `ConformanceFailure`, which names what differed. `HeadConformance` does the same for action heads.
[Test an extension](../guides/test-an-extension.md) walks through all of it.

Then run the part for real: train with it. The run folder gets a model you can play:

<!-- snippet: training_loop_and_modules.real_path -->
```csharp
public static TrainResult TrainWithSoftsign(string folder)
{
    var config = new PpoConfig { Policy = new MlpNetwork([16], Softsign.Op), StepsPerUpdate = 1024, Epochs = 4 };
    var options = new SessionOptions { Folder = RunFolder.Create(folder) };
    return TrainingLoop.Run(new CueEnv(count: 8), config, totalSteps: 8_192, options: options);
}
```
<!-- /snippet -->

---

# Fix a problem

## The callback never runs

- The module is not a **direct** child of `RLAcademy`.
- The C# project was not built, or the class has no `[GlobalClass]`.
- Its **Behaviors** list names other behaviors.
- You overrode `OnProgress` and too few episodes have ended.

## The launchers pile up

`RLLauncher.start()` adds a node that stays after the run. Free it when `ended` fires:

<!-- snippet: training_loop_and_modules.launch -->
```gdscript
func launch(request: RLLaunchRequest) -> RLLauncher:
	var launcher := RLLauncher.start(request, self)
	launcher.ended.connect(
			func(_check: RLSceneCheckReport) -> void: launcher.queue_free())
	if not launcher.problems.is_empty():
		launcher.queue_free()
	return launcher
```
<!-- /snippet -->

---

# Reference

## Launching

### RLLauncher

Runs a scene as a request asks.

<!-- api: RLLauncher -->
**Properties**

- `request`: What this launcher was asked to do.
- `scene_root`: The running scene, once started: its `RLAcademy` is it or lies below it.
- `problems`: Problems that kept the scene from running.

**Functions you call**

- `start(request: RLLaunchRequest, parent: Node, channel: RefCounted = null) -> RLLauncher`: Runs `request` under `parent`, in this process. The launcher stays in the tree after `ended`: free it yourself. A scene that cannot run ends inside this call, before you can connect `ended`: read `problems` after it.

**Signals**

- `ended(check: RLSceneCheckReport)`: The run ended. `check` is the report of a scene check, else null.
<!-- /api -->

### RLLaunchRequest

What to do with a scene, and with which settings.

<!-- api: RLLaunchRequest -->
**Properties**

- `mode`: What the launch does with the scene: an `RLTrainMode` unless you set another. Setting it gives `options` the mode's own.
- `options`: The settings of the mode, of the class the mode names (`RLLaunchMode.new_options()`); null for a mode without any.
- `scene`: The scene to run (res:// path).
- `resume_from`: A run folder to continue from its newest checkpoint; empty: a new run.
- `run_name`: The run's name in run.json; empty: the run folder's name.
- `preflight_ticks`: How many physics ticks a scene check runs.
- `time_scale`: Replaces the Academy's Time Scale when not null.
- `total_steps`: Replaces the Academy's Total Steps when not null.
- `runs_folder`: Replaces the Academy's Runs Folder when not empty.
- `workers`: How many worker processes this launch uses, over the `RLMultiProcess` node's own layout: 0 for one process. null keeps the node's.
- `recalibrate`: Measure the worker layout again before the run.
- `side_players`: Who plays which side of a match (`RLSidePlayer.side`), when the launch does not train. Other sides play as their behaviors say.
- `model`: A model file that plays every agent it fits, whatever their behaviors say, when the launch does not train. Empty: the agents play as their behaviors say.

**Functions you call**

- `train(scene: String) -> RLLaunchRequest`: A request that trains `scene_`.
- `preflight(scene: String, ticks := 200) -> RLLaunchRequest`: A request that checks `scene_` with `ticks` physics ticks of random actions and writes nothing.
- `play(scene: String) -> RLLaunchRequest`: A request that runs `scene_` without training: the agents play their model or heuristic.
- `resume(scene: String, run_folder: String) -> RLLaunchRequest`: A request that continues a run from its newest checkpoint. `run_folder` is the timestamped folder under the runs folder, the one that holds a folder for each behavior. The folder of a long-term checkpoint (checkpoints/long_term/&lt;seconds> in a run folder) starts a new run from it instead.
- `record(scene: String, options := RLRecordOptions.new()) -> RLLaunchRequest`: A request that plays `scene_` and records what its agents saw, did and earned, for the tools of the Tools page. Without `options_` it records with the defaults of `RLRecordOptions`.
- `play_sides(scene: String, players: Array[RLSidePlayer]) -> RLLaunchRequest`: A request that plays the matches of `scene_` at normal speed with `players` on the sides they name.
- `to_args() -> PackedStringArray`: The request as command-line arguments, for after the "--" of a Godot command line.
- `from_args(args: PackedStringArray) -> RLLaunchRequest`: The request in `args`; null when they name no scene.
- `from_command_line() -> RLLaunchRequest`: The request this process was started with, or null.
<!-- /api -->

### RLLaunchMode

The base class of launch modes. `RLTrainMode`, checking and playing are built on it.

<!-- api: RLLaunchMode -->
**Functions you override**

- `id() -> StringName` (required): Override to name the mode: `snake_case` and unique; outside the plugin it starts with its owner ("lab.benchmark").
- `label() -> String` (required): Override with the mode's name in menus and status lines ("Training").
- `builds_sessions() -> bool`: Override to say whether the Academy builds a training session for each behavior. True unless overridden.
- `writes_run() -> bool`: Override to say whether the sessions write a run folder (models, checkpoints, metrics). False unless overridden.
- `is_check() -> bool`: Override to make the run a scene check: the agents act randomly for the request's ticks, then a report is made.
- `expected_codes() -> Array[StringName]`: Override to leave out of a scene check the diagnostic codes this mode causes on purpose.
- `needs_academy() -> bool`: Override to run scenes without an `RLAcademy`. True unless overridden.
- `new_options() -> RLLaunchOptions`: Override to give the mode settings of its own: a new `RLLaunchOptions` of your class. None unless overridden.
- `prepare(scene_root: Node, request: RLLaunchRequest)`: Override to add nodes to the scene before it runs. Nothing is added unless overridden.
<!-- /api -->

### RLLaunchOptions

The base class of a launch mode's settings. It has nothing to call: a class that extends it declares a typed variable with a
default for each setting.

<!-- api: RLLaunchOptions -->
Everything it has comes from `RefCounted`.
<!-- /api -->

### RLRecordOptions

What to record.

<!-- api: RLRecordOptions -->
**Properties**

- `steps`: How many steps to record, all agents together. A step is one decision of one agent. The game ends after the last one.
- `episodes`: How many whole episodes to record instead of a number of steps, all agents together; 0: `steps` decides.
- `file`: The file to write (.rlrec). Empty: a new one in `_recordings` below the runs folder.
- `real_time`: Runs the game at normal speed, to watch it. Off: as fast as the computer can.
- `behavior`: The name of the behavior whose agents are recorded. Empty: the agents that play the request's model, or without one those of the behavior that decides first.
<!-- /api -->

## Modules

### RLAcademyModule

The base class of modules.

<!-- api: RLAcademyModule -->
**Settings in the Inspector**

- **Behaviors** (`Behaviors`): The behaviors this module applies to; empty means all of them.

**Functions you override**

- `Placement`: Where the module runs when training uses several processes.
- `CreateRoute(RouteSetup setup) -> IUpdateRoute?`: Decides how the sessions' updates are made; return null to leave it to others.
- `SpreadsOverProcesses`: True for a module that may spread the run over processes, so a scene check does not advise adding one.
- `ConfigureRun(RunSetup setup)`: Sets up the run once, before any agent is ready: supply a curriculum, a ranking or a parameter provider.
- `CreateCallback() -> TrainingCallback?`: Returns a callback for one training session, or null. Called for each behavior's session.
- `CreateTransform() -> StepTransform?`: Returns a step transform for one training session, or null.
<!-- /api -->

### RunSetup

What a module gets in `ConfigureRun()`.

<!-- api: RunSetup -->
**Properties**

- `Seeds`: The run's root seeds; spawn your own stream (`Seeds.Spawn("curriculum")`).
- `Route`: How this run's sessions update.
- `Role`: What this process is: the only one, a learner or a worker.
- `Synced`: Values decided where training happens and read where the scene runs.
- `IsPreflight`: True in the setup of a scene check's short trial run.
- `Diagnostics`: Report problems here; an error keeps the module's behaviors from training.
- `Behaviors`: The behaviors this setup applies to; empty means all of them.
- `State`: The module's own saved state: register parts here to keep them in checkpoints.
- `Curriculum`: The curriculum of this setup's behaviors.
- `Ranking`: How the best model is chosen for this setup's behaviors.
- `Evaluation`: How this setup's behaviors are evaluated; null: progress comes from training episodes.
- `Start`: The trained model this setup's behaviors begin with; null: they begin untrained.
- `SelfPlay`: How this setup's behaviors play against themselves; null: every side plays the newest policy.
- `Rating`: How a self-play run turns match results into ratings; null: Elo with its default settings. One module per run may set it.

**Functions you call**

- `RegisterParamProvider(ParamProvider provider)`: Gives the game's parameters for each new episode of this setup's agents, in GDScript and C#.
- `RegisterParamProvider<T>(SyncedKey<T> decidedBy, SyncedParamProvider<T> provider)`: As above, drawing from a value published where training happens (`Synced.Publish`).
<!-- /api -->

## Callbacks

### TrainingCallback

The base class of callbacks.

<!-- api: TrainingCallback -->
**Functions you override**

- `Label`: The name the run's record uses when this callback ends the run.
- `OnTrainingStarted(TrainingContext ctx)`: Once, when the run starts.
- `BeforeUpdate(TrainingContext ctx)`: Before each update; the place to change a training setting.
- `AfterUpdate(UpdateInfo update, TrainingContext ctx)`: After each update, with its counts and metrics.
- `OnEpisodeEnded(EpisodeSummary episode, TrainingContext ctx)`: For each finished episode.
- `OnMetrics(MetricFrame frame, TrainingContext ctx)`: With the numbers of each update.
- `OnProgress(ProgressReading progress, TrainingContext ctx)`: When a new progress reward is read.
- `OnStageChanged(StageRef stage, TrainingContext ctx)`: When a curriculum moves to another lesson.
- `OnCheckpoint(int update, string path, TrainingContext ctx)`: After a checkpoint file was written.
- `OnPoll(TrainingContext ctx)`: About once a second of real time, never during an update.
- `OnExport(IDictionary<string, string> metadata, TrainingContext ctx)`: Before a model file is written: add your own entries to its header.
- `OnFinished(FinishReason why, TrainingContext ctx)`: Once, with the reason the run ended.
<!-- /api -->

### TrainingContext

What a callback reads and changes.

<!-- api: TrainingContext -->
**Properties**

- `Behavior`: The name of the behavior this session trains.
- `Clock`: Steps taken, the step budget and updates made.
- `StepBudget`: The run's step budget; `long.MaxValue` when it has none.
- `Elapsed`: Real time since the run started.
- `IsPreflight`: True in a scene check's short trial run; a callback that keeps state returns early then.
- `Stage`: The current lesson of the curriculum.
- `StageCount`: The number of lessons; 0 without a curriculum.
- `LessonGoal`: Where the current lesson's goal stands; null without a curriculum.
- `Episodes`: The recent episodes of the current lesson.
- `LastProgress`: The newest progress reward; null before the first.
- `BestProgress`: The reward the best model so far was saved at; null before one.
- `Policy`: The policy being trained: snapshot or export it.
- `Messages`: Sends and receives messages between processes.
- `Folder`: The run folder; null when the run writes nothing.

**Functions you call**

- `IsInFinalStage(StageRef stage) -> bool`: Whether `stage` is the last lesson; always true without a curriculum.
- `Knob<T>(Knob<T> knob) -> KnobControl<T>`: A training setting to change while training; fails when the trainer does not offer it.
- `TryKnob<T>(Knob<T> knob) -> KnobControl<T>?`: As `Knob`, but null when the trainer does not offer it.
- `TryLossGroup(LossGroupKey key) -> LossGroup?`: A group of the algorithm's loss terms, to add your own; null when there is none.
- `Get<T>() -> T?`: Something else the trainer offers, by its type; null when it does not.
- `Record(Metric metric, float value)`: Adds a number to the next update's metrics.
- `Finish(FinishKind kind, string detail = "")`: Ends the run; the record names your callback.
- `RequestCheckpoint()`: Writes a checkpoint after the current update.
<!-- /api -->

### UpdateInfo

What `AfterUpdate()` gets.

<!-- api: UpdateInfo -->
**Properties**

- `Update`: The update's number, from 1.
- `TotalSteps`: Steps taken so far.
- `StepsUsed`: Steps this update learned from.
- `Metrics`: The update's numbers; valid during the call only.
<!-- /api -->

### CallbackList

The callbacks of one session, when you make the session yourself.

<!-- api: CallbackList -->
**Properties**

- `Policy`: What happens when a callback throws.
- `Collected`: The problems gathered instead of failing the run.

**Functions you call**

- `Add(TrainingCallback callback, string? label = null)`: Adds a callback; `label` is its name in the run's record.
- `Check(DiagnosticList diagnostics)`: Reports two callbacks that want the same exclusive job.
- `GetEnumerator() -> IEnumerator<TrainingCallback>`: Enumerates the callbacks in order.
<!-- /api -->

## Built-in callbacks

### CheckpointEvery

Writes a checkpoint every few updates.

<!-- api: CheckpointEvery -->
**Properties**

- `Updates`: Updates between checkpoints.
<!-- /api -->

### AnnealKnob

Moves a knob along a schedule.

<!-- api: AnnealKnob -->
**Properties**

- `Knob`: The setting that changes.
- `Schedule`: The value over the run.
<!-- /api -->

### ConsoleProgress

Prints one line per update.

<!-- api: ConsoleProgress -->
**Properties**

- `EveryUpdates`: Updates between lines.
<!-- /api -->

### CsvMetrics

Writes every metric to a CSV file.

<!-- api: CsvMetrics -->
**Properties**

- `Path`: The file written.

**Functions you call**

- `Dispose()`: Closes the file; the run's end does it too.
<!-- /api -->

## Stop conditions

### StopCondition

The base class of stop conditions.

<!-- api: StopCondition -->
**Functions you override**

- `Name`: The name the run's record uses: the type's name unless overridden.
- `Check(TrainingContext ctx) -> string?` (required): The reason to end training now, or null to go on.
<!-- /api -->

### StopWhen

The callback that ends a run when its condition is met.

<!-- api: StopWhen -->
**Properties**

- `Condition`: The condition asked.
<!-- /api -->

### StopConditionGroup

The base class of `AllOf` (every condition is met) and `AnyOf` (one is).

<!-- api: StopConditionGroup -->
**Properties**

- `Members`: The combined conditions.

**Functions you override**

- `Answer(ReadOnlySpan<string?> answers) -> string?` (required): The group's answer from its members' answers (null: that member is not met), in member order.
<!-- /api -->

### RewardReached

Met when the reward reaches a target.

<!-- api: RewardReached -->
**Properties**

- `Target`: The mean reward to reach.
- `AnyStage`: True: any lesson counts; false: only the last one.
<!-- /api -->

### TimeElapsed

Met after some minutes.

<!-- api: TimeElapsed -->
**Properties**

- `Minutes`: The minutes.
<!-- /api -->

## Plain C# training

### TrainingLoop

Trains or plays an `IVectorEnv`.

<!-- api: TrainingLoop -->
**Properties**

- `Steps`: Steps taken so far, over all the copies of the game.
- `Episodes`: The most recent finished episodes.

**Functions you call**

- `Step() -> bool`: Plays one step in every copy; false once the run has ended.
- `Run(IVectorEnv env, ITrainerFactory trainer, long? totalSteps, IEnumerable<TrainingCallback>? callbacks = null, SessionOptions? options = null, long seed = 0) -> TrainResult`: Trains until the run ends and returns the result. `totalSteps` null: until a callback ends it.
- `Evaluate(IVectorEnv env, IDecider decider, int episodes, SeedSequence seeds) -> EvaluationResult`: Plays until `episodes` episodes ended; returns their mean reward and length.
<!-- /api -->

### IVectorEnv

Your game in plain C#.

<!-- api: IVectorEnv -->
**Functions you override**

- `Count` (required): How many copies of the game there are. Required.
- `Observation` (required): What the policy sees. Required.
- `Actions` (required): What the policy picks. Required.
- `Reset(long seed, Span<float> observations)` (required): Starts a new episode in every copy and writes its first observation. Required.
- `Step(ReadOnlySpan<float> actions, Span<float> observations, Span<float> rewards, Span<StepOutcome> outcomes, Span<float> finalObservations)` (required): Takes one action per copy and writes observation, reward and outcome. A copy whose episode ended starts the next by itself. Required.
- `WriteMasks(Span<byte> masks)`: Marks which choices each copy may pick now (0 is off). All are allowed unless implemented.
- `UseParams(EpisodeParams parameters)`: Receives a curriculum's parameters; call `Draw` at each reset. Ignored unless implemented.
- `Annotate(int env, EpisodeSummary episode) -> EpisodeSummary`: Adds how an episode went (success or failure) and its reward sources. Nothing is added unless implemented.
- `TakeMetrics(EnvMetrics into)`: Hands over the game's own numbers after each step. None unless implemented.
<!-- /api -->

### TrainingSession

One behavior's training run.

<!-- api: TrainingSession -->
**Properties**

- `State`: Created, preflight, running, finished or failed.
- `IsActive`: True while the run is in preflight or running.
- `Options`: The options the session was made with.
- `Finished`: Why the run ended; null while it goes on.
- `Trainer`: The algorithm at work; null when it could not be built.
- `Policy`: The policy being trained.
- `Context`: What the session's callbacks receive.
- `Ranking`: What decides which model is the best.
- `Sections`: What the run reports in `run.json` and to the editor.
- `Behavior`: The name of the behavior.
- `IsUpdating`: True while an update runs in the background.

**Functions you call**

- `BeginPreflight()`: Starts a short throwaway run that finds problems before the real one.
- `Begin()`: Starts the run, or resumes it when the run folder holds a checkpoint.
- `TryBeginUpdate() -> bool`: Opens an update: callbacks run first. False when the run ended or updates run in another process.
- `EndUpdate(UpdateInfo info)`: Closes an update: metrics, files, callbacks, stop checks.
- `UpdateNow()`: Makes one update now.
- `UpdateIfReady()`: Makes an update when the trainer has enough steps.
- `OnEpisodeEnded(EpisodeSummary episode)`: Tells the session an episode ended.
- `Record(Metric metric, float value, TableVersion version)`: Records a game metric from an agent whose parameters had `version`.
- `OnEvaluated(EvaluationResult result)`: Takes an evaluation's result as the progress reward.
- `Poll()`: Call often: runs `OnPoll` about once a second and finishes background updates.
- `Finish(FinishReason reason)`: Ends the run: saves the model and tells the callbacks. Does nothing once ended.
- `FailOnSteps(DiagnosticException problem)`: Ends the run because its trainer refused the game's steps: an image on another scale, a mask that allows no choice.
- `EndTogetherWith(TrainingSession other)`: Links this run and `other`, and every run either is linked to: their behaviors need each other to learn.
- `RewriteRunJson()`: Writes `run.json` again after the end, for a section that changed since.
- `Dispose()`: Frees the trainer and stops any running update.
- `CurrentModel() -> ModelFile?`: The policy as it is now, as a model file; null when its export does not act like it.
<!-- /api -->

### SessionOptions

How a run goes and what it keeps.

<!-- api: SessionOptions -->
**Properties**

- `TotalSteps`: Steps to train for; null: until a stop condition or the user ends the run.
- `ProgressEpisodes`: How many recent episodes make up the progress reward (100).
- `KeepTrainingAfterGoal`: A reached goal is noted once and training goes on.
- `KeepBest`: Keep the model with the best progress reward as `best.rlmodel` (on).
- `KeepCheckpoints`: How many checkpoint files to keep (5).
- `EvaluateEvery`: Evaluate every this many updates; null: progress comes from training episodes.
- `EvaluationEpisodes`: Episodes per evaluation (10).
- `Folder`: The run folder; null: nothing is written.
- `Evaluation`: Plays the evaluation episodes.
- `Curriculum`: The curriculum; null: none.
- `SaveCurriculum`: Whether the session saves the curriculum itself (on).
- `Ranking`: What decides which model is the best; null: the default.
- `Rating`: What rates the policy against its opponents; null: the run is judged by its reward.
- `Messages`: Messages between processes; null: one process.
- `UpdateRunner`: Where updates run; null: on the calling thread. One per session.
<!-- /api -->

### TrainerContext

What a session is built for.

<!-- api: TrainerContext -->
**Properties**

- `Observation`: What the policy sees.
- `Actions`: What the policy picks.
- `Seeds`: Where the trainer's random numbers come from.
- `Behavior`: The behavior's name.
- `Role`: What this process is: the only one, a learner or a worker.
- `Device`: The device that does the math.
- `Transforms`: Changes made to the steps before they are learned from.
- `Network`: Your own network; null: the config's.
- `TotalSteps`: The run's length in steps; null: no budget.
- `Start`: The trained model the run begins with; null: from nothing. Leave it out for a run that resumes.
- `Team`: The teams the behavior's agents play in, when the scene records them; null: each agent plays for itself.
- `Conditions`: How the game runs (decision period), written into each model.
<!-- /api -->

### TrainResult

What `TrainingLoop.Run` returns.

<!-- api: TrainResult -->
**Properties**

- `Policy`: The trained policy.
- `Finish`: Why the run ended and who ended it.
- `Steps`: Steps taken.
- `FinalMetrics`: The numbers of the last update.
<!-- /api -->

### FinishReason

Why a run ended.

<!-- api: FinishReason -->
**Properties**

- `Kind`: How it ended: completed, stop condition, user, failed, diverged or preflight failed.
- `Detail`: The reason in words.
- `By`: The label of the callback that ended it; null when none did.
- `ByType`: The type of what ended it; null when unknown.
- `Status`: Finished, stopped or failed, as `run.json` says it.
- `TrainerIntact`: True when the run failed but the training done so far is sound, so it is saved.
- `Problems`: The problems that stopped a run before it trained, or that its trainer found in the game's steps; empty otherwise.
- `KeepsTraining`: Whether the model and a checkpoint are written for this end.

**Functions you call**

- `Describe() -> string`: The reason as one line: "stopped by StopAtGoal: reached reward 0.95 (target 0.9)".
<!-- /api -->

## Conformance kits

### OpConformance

The kit for ops.

<!-- api: OpConformance -->
**Functions you call**

- `Check(OpKind op, Tolerance tolerance)`: Checks a built-in op against its reference case: the forward pass within `Inference`, the gradient of every input against finite differences within `tolerance`.
- `Check(OpCase c, Tolerance tolerance)`: Checks `c` on `Current`.
- `CaseFor(OpKind op) -> OpCase?`: The built-in reference case of `op`, or null.
<!-- /api -->

### LayerConformance

The kit for layers.

<!-- api: LayerConformance -->
**Functions you call**

- `Check(LayerType layer, LayerSettings settings, ShapeList inputs, Tolerance tolerance, InputDomain domain = Smooth)`: Checks a layer's shapes, parameter count and gradients; throws `ConformanceFailure` when one is wrong.
<!-- /api -->

### HeadConformance

The kit for action heads.

<!-- api: HeadConformance -->
**Functions you call**

- `Check(ActionHeadKind head, ActionBranch branch, Tolerance tolerance)`: Runs every check of `head` on `branch` with fixed seeds. Exact comparisons (greedy actions) use `tolerance`; sampled statistics `Statistical`; gradients `Gradient`.
<!-- /api -->

## The complete example

<details>
<summary>The callback</summary>

<!-- snippet: training_loop_and_modules.callback -->
```csharp
public sealed class RewardPrinter : TrainingCallback
{
    public override void OnProgress(in ProgressReading progress, TrainingContext ctx) =>
        GD.Print($"step {ctx.Clock.Steps}: reward {progress.Reward:0.00}");
}
```
<!-- /snippet -->

</details>

<details>
<summary>The module, under the RLAcademy</summary>

<!-- snippet: training_loop_and_modules.module -->
```csharp
[GlobalClass]
public partial class RewardPrinterModule : RLAcademyModule
{
    protected internal override TrainingCallback CreateCallback() => new RewardPrinter();
}
```
<!-- /snippet -->

</details>

<details>
<summary>A game in plain C#</summary>

<!-- snippet: training_loop.env -->
```csharp
/// <summary>
/// A lamp lights one of three cues. The agent presses the matching button to earn 1. An episode lasts
/// <see cref="Length"/> presses; an episode with at most one miss counts as a success.
/// </summary>
public sealed class CueEnv(int count) : IVectorEnv
{
    public const int Cues = 3, Length = 8;
    public static readonly Metric Hits = Metric.Game("cue_hits");

    readonly int[] _cue = new int[count];
    readonly int[] _presses = new int[count];
    readonly float[] _hits = new float[count];
    Rng _rng = new(0);

    public int Count => count;
    public ObservationSpec Observation { get; } = ObservationSpec.Vector(Cues);
    public ActionSpec Actions { get; } = new(ActionBranch.Discrete("button", Cues));

    public void Reset(long seed, Span<float> observations)
    {
        _rng = new Rng((ulong)seed);
        for (int i = 0; i < count; i++) Light(i, observations);
    }

    public void Step(ReadOnlySpan<float> actions, Span<float> observations, Span<float> rewards,
                     Span<StepOutcome> outcomes, Span<float> finalObservations)
    {
        for (int i = 0; i < count; i++)
        {
            bool right = (int)actions[i] == _cue[i];
            rewards[i] = right ? 1f : 0f;
            _hits[i] = rewards[i];
            outcomes[i] = ++_presses[i] >= Length ? StepOutcome.Truncated : StepOutcome.Continued;
            Light(i, observations);
            if (outcomes[i] == StepOutcome.Continued) continue;
            observations.Slice(i * Cues, Cues).CopyTo(finalObservations.Slice(i * Cues, Cues));
            _presses[i] = 0;
            Light(i, observations);
        }
    }

    public EpisodeSummary Annotate(int env, in EpisodeSummary episode) =>
        episode with { Result = episode.Reward >= Length - 1 ? EpisodeResult.Success : EpisodeResult.Failure };

    public void TakeMetrics(EnvMetrics into)
    {
        for (int i = 0; i < count; i++) into.Add(i, Hits, _hits[i]);
    }

    void Light(int env, Span<float> observations)
    {
        _cue[env] = _rng.NextInt(Cues);
        var row = observations.Slice(env * Cues, Cues);
        row.Clear();
        row[_cue[env]] = 1f;
    }
}
```
<!-- /snippet -->

</details>

---

**Next:** [Academy and training](academy-and-training.md) · [Multi-process](multi-process.md) ·
[Editor and debugging](editor-and-debugging.md)
