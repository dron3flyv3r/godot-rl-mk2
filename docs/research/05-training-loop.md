# 5. The training loop

In this chapter you drive training from code. You train without a scene, step the training loop by hand, write a
callback that stops a run, add a section to a run's `run.json`, and resume a run from its folder. Then you see the same
pieces behind the Academy, the node a game developer uses.

In GodotRL every run, in the editor, in a scene or in a unit
test, goes through one class, `TrainingSession`. The Academy and `TrainingLoop` only feed it.

## What you'll build

A small training harness, with no Godot in it:

- **`CueEnv`**: a game for the loop to train on. A lamp lights one of three cues, and the agent presses the matching
  button.
- **`PlateauWatch`**: a callback that ends a run when the reward stops improving. It is also a run section: it writes
  its state into `run.json`, and it is saved in checkpoints.
- A run on disk: model, metrics, checkpoints and `run.json`, and a second session that resumes it.

Everything is plain C# in the `GodotRL.Core` library, so the examples run in xUnit with `dotnet test`. The last step
runs the same training through an Academy in a scene.

## Before you start

You need the plugin installed and your project building (see the
[game-dev guide, chapter 1](../gamedev/01-getting-started.md)). The snippets leave out their `using` lines: the
[namespace table](01-overview.md#namespaces) names the namespace of every GodotRL type they use, and `Math` and the
exceptions need `using System;`.

## Steps

### 1. Describe the game as a vector environment

A **vector environment** runs many copies of one game side by side and steps them together. It is the one thing a
trainer needs from a game. Implement `IVectorEnv`:

- `Observation` and `Actions` say what the policy sees and what it picks.
- `Reset` starts every copy. `Step` takes one action per copy and writes the next observation, the reward, and a
  `StepOutcome` (`Continued`, `Truncated` or `Terminated`). When a copy ends, it also writes the last observation
  into `finalObservations` and starts a new episode in `observations`.
- `Annotate` lets the game say how an episode went (`EpisodeResult.Success`).
- `TakeMetrics` hands over numbers the game wants charted, under keys it owns.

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

In a scene this class is `AgentStepper`, which collects every agent's decision into the same arrays. A game developer
never writes it.

### 2. Train in one call

`TrainingLoop.Run` builds a session, steps the environment until the session finishes, and returns the result. The
second argument is an `ITrainerFactory`: every algorithm config is one (here `PpoConfig`, the settings of the PPO
algorithm). The [Overview](01-overview.md#2-train-in-plain-c) ran the same call with a config from the Inspector.

<!-- snippet: training_loop.run -->
```csharp
var result = TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 60_000,
    callbacks: [new StopWhen(new RewardReached(7.5f))], seed: 3);
```
<!-- /snippet -->

`StopWhen` is a built-in callback that ends the run once its stop condition is met. Here the condition is
`RewardReached`: the mean reward of recent episodes reaches the target ([stop conditions](#stop-conditions)).
`TrainResult` holds the `Policy`, how the run `Finish`ed (`Kind`, `By`, `Detail`), the `Steps` taken and the last
metric frame, `FinalMetrics`. A run with no `totalSteps` runs until a callback finishes it.

### 3. Step the loop yourself

`Run` is a loop around two objects you can use directly. A `TrainingSession` is the state machine of one run. A
`TrainingLoop` plays the environment and hands the session its data. `Step()` plays one step, and returns `false` once
the session is over.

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

Use this when you need something between steps: a custom evaluation, a pause, a second environment. The session never
asks the loop for anything; it only reacts to what the loop gives it.

The settings of a session are in `SessionOptions`:

| Option | Default | Meaning |
|---|---|---|
| `TotalSteps` | none | Steps to train for. None means until a callback or the user ends it. |
| `ProgressEpisodes` | 100 | How many recent episodes make up the progress reward. |
| `KeepBest` | true | Keep the model with the best progress reward as `best.rlmodel`. |
| `KeepCheckpoints` | 5 | How many `update_<n>.rlckpt` files to keep. |
| `KeepTrainingAfterGoal` | false | Note a reached goal once and go on. |
| `EvaluateEvery` | none | Evaluate every this many updates, instead of reading progress from training episodes. |
| `Folder` | none | The run folder. None writes nothing. |
| `Curriculum` | none | A curriculum driver (see [chapter 6](06-curriculum-and-modules.md)). |

### 4. Write a callback

A callback is a class that extends `TrainingCallback` and overrides the hooks it needs. The others cost nothing. The
[Overview](01-overview.md#1-write-a-callback) wrote a first one, `UpdateBudget`.

| Hook | Called |
|---|---|
| `OnTrainingStarted` | once, when the run starts |
| `BeforeUpdate` | before each policy update; the place to change a setting |
| `OnEpisodeEnded` | for each finished episode |
| `AfterUpdate` | after each update, with the `UpdateInfo` |
| `OnMetrics` | with the update's `MetricFrame` |
| `OnProgress` | when a new progress reward is read |
| `OnStageChanged` | when a curriculum moves to another lesson |
| `OnCheckpoint` | after a checkpoint was written |
| `OnPoll` | about once a second of wall time, never during an update |
| `OnExport` | before a model file is written; add metadata to its header |
| `OnFinished` | once, with the reason the run ended |

The `TrainingContext` every hook receives lets a callback read the run (`Episodes`, `Stage`, `Elapsed`, `Folder`), change
it (`TryKnob`, `RequestCheckpoint`), end it (`Finish`), and record a metric (`Record`).

`PlateauWatch` ends a run when the progress reward has not gained for `patience` updates:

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

Three details matter:

- A session can begin with a throwaway **preflight**: `session.BeginPreflight()` runs a short, separate trial, with
  its own trainer and no run folder, and `Begin()` then starts the real run. The Academy does this for the scene check
  (a short run that reports problems before training). `TrainingLoop.Run` skips it. Both phases call the callbacks you
  gave the session, with `ctx.IsPreflight` true in the first, so a callback that keeps state returns early then.
- `ctx.Finish(FinishKind.StopCondition, detail)` ends the run, writes the model and `run.json`, and names the callback
  (`Finish.By`) and your detail text in the result.
- `OnExport` adds keys to the model file's header, so a model can say what produced it
  ([chapter 8](08-models-and-inference.md)).

Use it like any callback:

<!-- snippet: training_loop.plateau_run -->
```csharp
var options = new SessionOptions { ProgressEpisodes = 20 };
var result = TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 200_000,
    callbacks: [watch], options: options, seed: 3);
```
<!-- /snippet -->

#### Stop conditions

A callback that only ends runs can be shorter: a `StopCondition`. It answers one question, `Check`: the reason to end the
run now, or `null` to go on. It reads the run through the same `TrainingContext`. The built-ins are `RewardReached` and
`TimeElapsed`. `MinimumSteps` is met once the run has taken a number of steps:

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

`StopWhen` is the callback that asks a condition, after every progress reading and about once a second. `AllOf` is met
when every condition in it is met at the same check, and joins their reasons; `AnyOf` when any is. Groups nest. This run
stops at the reward goal, but not before 30,000 steps:

<!-- snippet: training_loop.stop_all -->
```csharp
var stop = new StopWhen(new AllOf(new RewardReached(7.5f), new MinimumSteps(30_000)));
var result = TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 100_000, callbacks: [stop], seed: 3);
```
<!-- /snippet -->

`Finish.By` names the condition (`AllOf`), and `Finish.Detail` says why ("reached reward 7.89 (target 7.5) and took at
least 30,000 steps"). A group asks every member at every check, so a condition may keep state between checks. Count
with `ctx.Clock`, not with calls, since polls ask too. That state is not saved in a checkpoint; a condition whose state
must survive a resume, or one that needs other hooks, is a callback like `PlateauWatch`.

In a scene, conditions are Academy modules ([chapter 6](06-curriculum-and-modules.md)) placed under the `RLAcademy`:
`RLStopAtReward`, `RLStopAfterTime`, the groups `RLStopWhenAll` and `RLStopWhenAny`, and `RLStopByRule`, which asks a
GDScript `RLStopRule`. A node of your own extends `RLStopCondition`: it checks its settings in
`ConfigureCondition(setup)` and returns a fresh condition from `CreateCondition()`, once per session. Neither is called
while the node's `Enabled` is off. The run's `Finish.By` is then the node's name.

### 5. Record and read metrics

A **metric** is a number charted over a run. Metrics are typed keys, never strings at the call site. A `Metric` has a
name, a `MetricGroup` (the chart it appears in), a `MetricFormat`, and a `Reduce` that says how values recorded at one
step combine.

- The built-ins are in `Std.Metrics` (`EpisodeReward`, `PolicyLoss`, and so on).
- A game's metrics are `Metric.Game("cue_hits")`. They are written as `game/cue_hits`.
- A metric of your own needs a dotted owner in its name, as `research.plateau/updates_since_best` has. Without one the
  key is reported as `key.missing_owner`, so two extensions cannot collide.

`ctx.Record(metric, value)` stores a value for the **next** update's frame. A callback reads the current frame in
`OnMetrics`:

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

`CsvMetrics` writes every frame as `step,metric,value` rows. It is the quickest way to plot a run in a spreadsheet:

<!-- snippet: training_loop.csv -->
```csharp
var callbacks = new TrainingCallback[] { new PlateauWatch(patience: 50), new CsvMetrics(path) };
TrainingLoop.Run(new CueEnv(count: 8), Config, totalSteps: 2_048, callbacks, seed: 3);
```
<!-- /snippet -->

### 6. Add a section to the run

A **run section** is a named part of what a run reports. A callback that also implements `IRunSection` is found by the
session and written into `run.json`, and into the live status the editor reads. Look back at `PlateauWatch`: it has a
`Key` (a `RunSectionKey`, also with a dotted owner) and a `Write` that fills the section's object.

<!-- snippet: training_loop.read_run_json -->
```csharp
using var json = JsonDocument.Parse(File.ReadAllText(temp.Of(RunFolder.RunJson)));
var section = json.RootElement.GetProperty(PlateauWatch.SectionKey.Name);
```
<!-- /snippet -->

The editor reads the same object with a GDScript reader ([chapter 9](09-extending-the-editor.md)).

### 7. Keep a run in a folder, and resume it

A `RunFolder` is where a run lives. Give the session one and it writes:

| File | Holds |
|---|---|
| `model.rlmodel` | The current model, rewritten after each update. |
| `best.rlmodel` | The model at the best progress reward (`KeepBest`). |
| `metrics.bin` | Every metric frame. |
| `run.json` | The run's status, its finish reason, and every run section. |
| `checkpoints/update_<n>.rlckpt` | Full training state, every `CheckpointEvery(n)` updates. |
| `checkpoints/run_state.rlckpt` | The state of the run as a whole. |

<!-- snippet: training_loop.folder -->
```csharp
var options = new SessionOptions { Folder = RunFolder.Create(temp.Path), TotalSteps = 2_048 };
var callbacks = new TrainingCallback[] { new PlateauWatch(patience: 50), new CheckpointEvery(updates: 2) };
TrainingLoop.Run(env, Config, totalSteps: 2_048, callbacks, options, seed: 3);
```
<!-- /snippet -->

A callback that implements `IStateful` (`Save` and `Load`) is stored in the checkpoints too, under
`callbacks/<type name in snake_case>`. `PlateauWatch` does, so a resumed run keeps counting from where it was.
`RunFolder.Resume` opens a folder that holds a checkpoint, and the session restores everything from it:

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

### 8. The same run through an Academy

A game developer trains with an `RLAcademy` node in the scene. It makes one `TrainingSession` per behavior, steps the
agents through `AgentStepper`, and writes the same run folder. Its signals are the Academy's version of callbacks:
`update_finished(behavior, update, reward)`, `training_finished(behavior, run_folder)` and `lesson_changed`. Its
`status()` reports each session, and `stop_training()` and `request_checkpoint()` act on all of them.

The scene is a line the agent walks along to reach a target (`LineAgent`, shown in [chapter 6](06-curriculum-and-modules.md)),
eight copies under one Academy. This script trains it and listens:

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

An Academy has no list of callbacks to fill. A callback joins it through an **Academy module**, a node you add under
the Academy. That is the next chapter.

## What you see

- `TrainingLoop.Run` returns well before its 60,000 step budget, with `Finish.Kind` of `StopCondition`.
- The run folder holds the files in the table in step 7. `run.json` has the keys `progress`, `shape` and
  `research.plateau`, next to the status.
- The Academy run finishes the same way, and `run_folder` points at a folder with the same files.

Every snippet here is run by `tests/GodotRL.Core.Tests/Research/TrainingLoop/TrainingLoopGuideTests.cs` (the C# parts) and
`tests/godot/guide/research/training_loop/test_training_loop.gd` (the Academy part).

## Next

- [6. Curriculum and modules](06-curriculum-and-modules.md): put your callback in an Academy, and teach in lessons.
- [8. Models and inference](08-models-and-inference.md): read and play the model file the run wrote.
- [9. Extending the editor](09-extending-the-editor.md): show the run section on a run's Overview tab.
