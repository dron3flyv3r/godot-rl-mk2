# Training on more cores

`RLMultiProcess` runs extra copies of your game on the other cores of your machine, so training collects experience faster.

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)
└── MultiProcess (RLMultiProcess)   ← one node: training now uses your cores
```

**On this page you will learn how to:**

- **Basic:** [add the node](#add-the-node) · [let Auto pick the layout](#let-auto-pick-the-layout) · [choose the numbers yourself](#choose-the-numbers-yourself) · [repeat a run](#repeat-a-run-with-workers) · [train several behaviors](#train-several-behaviors) · [skip sounds in workers](#skip-sounds-in-workers) · [watch the workers](#watch-the-workers)
- **Advanced:** [tell the processes apart](#tell-the-processes-apart) · [change how steps are collected](#change-how-steps-are-collected) · [change the transport](#change-the-transport) · [change how workers start](#change-how-workers-start) · [write a sync strategy](#write-a-sync-strategy) · [write a launcher](#write-a-launcher)
- **Fix a problem:** [training is not faster](#training-is-not-faster) · [the run stays in one process](#the-run-stays-in-one-process) · [a worker keeps stopping](#a-worker-keeps-stopping) · [a worker is refused](#a-worker-is-refused)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Add the node

Add an `RLMultiProcess` node under your `RLAcademy` and press **Train** or **Train headless** as before:

```text
Training (RLAcademy)
└── MultiProcess (RLMultiProcess)
```

The same happens when you [train from a terminal](academy-and-training.md#start-a-run). The run now has one **learner**, which trains, and several **workers**: copies of Godot without a window that only play your
game and send what happened to the learner. The learner improves the agent and sends the new version back to them.

**Check scene** always runs in one process and does not measure a layout, so it stays quick.

> [!NOTE]
> With **Train**, the game in the learner's window is a preview. It plays with the newest version of the agent, and nothing it does is
> trained on.

<details>
<summary><b>Read more:</b> when does this help?</summary>

It helps when the game itself takes the time: physics, scripts, many bodies. A very light game trains in seconds in one
process, and starting workers takes longer than that. A machine with few cores gains little, because the learner needs one.

**Train > Check scene** tells you when to try: if most of each step is spent in the game while cores are idle, it says
that training with workers could be faster.

</details>

## Let Auto pick the layout

Leave **Workers** and **Copies Per Worker** on **Auto**, as a new node has them:

```text
MultiProcess (RLMultiProcess)
    Workers             Auto
    Copies Per Worker   Auto
```

The **layout** is how many workers run and how many copies of the game each one holds. The first run measures a few layouts,
which takes about half a minute on a machine with many cores, and trains with the fastest. Later runs start at once.

This measuring is called **calibration**. It tries one worker, then more workers and more copies, about a second each, and
never more workers than your cores minus one. The run's **Workers** tab shows the trials.

> [!NOTE]
> Copies per worker come from `RLArenaCopies`. A scene without it runs one copy in each worker.

<details>
<summary><b>Read more:</b> when is it measured again?</summary>

The layout is remembered for this scene on this machine. It is measured again when the observations, the actions or the
network change, when the machine has another number of cores or GodotRL another version, when the algorithm's update size
or step floor changes, or when **Allow Larger Updates** changes. A change to your game's code alone does not: press
**Recalibrate** under the node's **Layout** block, or pick **Train > Workers > Recalibrate before the next run**. The switch
turns off again after that run.

Auto also checks that copies of your game do not affect each other. If they do, it does not pick a layout with several
copies.
The **Workers** tab then says `Copies checked: they do not affect each other.`

The result is kept in `user://godot_rl/layouts.json`. The node's **Layout** block shows it, for example
`16 workers × 2 copies. Measured today 17:36 · 13.5× one process.` The block does not notice every change: after you change
your agents, it shows the old layout until the next run has measured again. When two layouts are close in speed, two
measurements can pick differently.

</details>

<details>
<summary><b>Read more:</b> why does Auto stop before all cores are used?</summary>

With many agents, the [step floor](algorithms.md#know-how-many-steps-an-update-uses) of PPO, A2C and the team algorithms makes each update bigger
than **Steps Per Update**. Auto stays below that. Turn on **Allow Larger Updates** to let it go further.

The **Workers** tab then says so: `Auto stopped at 16 × 2. More agents would make each update bigger than Steps per update:
…`. You have three ways on:

- Raise **Steps Per Update** of the algorithm.
- Turn on **Allow Larger Updates**. Each update then grows with the layout.
- Use fewer copies.

</details>

## Choose the numbers yourself

Set both to **Fixed** to skip the measuring:

```text
MultiProcess (RLMultiProcess)
    Workers             Fixed
    Worker Count        2
    Copies Per Worker   Fixed
    Copy Count          2
```

This runs two workers with two copies of the game each. After a measured run, **Fix this layout** fills these in for you.
**Undo** puts the earlier settings back. A number you fix is held, and calibration measures only the other one.

> [!NOTE]
> To [repeat a run](#repeat-a-run-with-workers), fix both numbers and set the Academy's **Seed**.

For one launch only, the **Train > Workers** menu picks **One process** or a number of workers and leaves the node alone.
The menu also has **Auto**, **Recalibrate before the next run** and a count of your cores minus one. Counts that do not fit
your machine are left out.

## Repeat a run with workers

Fix both numbers, and set the academy's **Seed**:

```text
Training (RLAcademy)              Seed: 1234
└── MultiProcess (RLMultiProcess)
        Workers             Fixed
        Copies Per Worker   Fixed
```

With PPO or A2C, two such runs write the same `model.rlmodel`, byte for byte.

> [!IMPORTANT]
> Fix **both** numbers. **Auto** measures your machine, and may pick another number of copies the next time it measures. Other copies
> play other games, so the model comes out different. **Train > Workers** fixes only the workers.

To repeat a run that used **Auto**, press **Fix this layout** on its **Workers** tab, and set **Seed** to the seed the run shows.

A run is not expected to repeat when:

- **Workers** or **Copies Per Worker** is **Auto**,
- an `RLEvaluation` has a **Time Limit**,
- **Sync** streams the steps,
- it runs on another operating system or processor, whose math functions round the last digit differently,
- a worker was lost. The **Workers** tab then marks the run as not reproducible.

## Train several behaviors

Nothing changes: a scene with several behaviors trains them all on the same workers.

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)         ← a scene with hiders and a seeker
└── MultiProcess (RLMultiProcess)
```

With five hiders and one seeker, the hiders collect steps five times as fast, so they also improve more often. The seeker
keeps its steps until it has enough for an update of its own size.

Behaviors whose agents share an environment [end together](matches-and-teams.md#train-several-roles). One that has an
environment of its own stops learning when it reaches its goal, and its agents keep playing with their final model while the
others train on.

Every behavior must be in the training scene from the start. A worker is refused, by name, when it adds an agent whose
behavior the main process has never seen.

## Skip sounds in workers

Ask `RL.is_worker()` before you do something only a person would notice:

<!-- snippet: multi_process.skip_in_workers -->
```gdscript
extends AudioStreamPlayer


func play_pickup() -> void:
	if not RL.is_worker():
		play()
```
<!-- /snippet -->

Workers run your whole game, so their sounds, effects and saved files happen too. C# code reads `RL.IsWorker`.

## Watch the workers

Connect to the node's signals to hear when a worker joins or stops:

<!-- snippet: more_cores.worker_log -->
```gdscript
@export var multi_process: RLMultiProcess


func _ready() -> void:
	multi_process.WorkerJoined.connect(func(id: int) -> void: print("worker %d is in" % id))
	multi_process.WorkerLost.connect(func(id: int, reason: String) -> void: print("worker %d was lost: %s" % [id, reason]))
```
<!-- /snippet -->

The **Runs** page shows the same while a run trains: its **Workers** tab has the layout and a row for each worker.

![The Workers tab of a run with 27 workers: the Layout card with Recalibrate and Fix this layout, the stacked Steps per second by worker chart, and the Workers table](images/multi-process-workers-tab.png)

- **Layout**: how many workers and copies, whether **Auto** or **Fixed** chose them, and when.
- **Steps per second by worker**: a stacked chart.
- **Workers**: a row per worker with its copies, state, speed, **Policy** (`v26`: it plays the agent after 26 updates) and
  **Restarts**.

The chip next to the **Train** menu says how many workers run, such as `5/6 workers` while one of six is out.

A round ends when every worker has sent its share, so a run is as fast as its slowest worker and its learner.

<details>
<summary><b>Read more:</b> the states of a worker</summary>

- **Starting**, **Collecting**, **Streaming**: it is playing or about to.
- **Sent · waiting**: it sent its share and waits for the learner. While the learner updates it says which version it waits
  for, such as **Waiting for v26**.
- **Evaluating**: it plays [evaluation](academy-and-training.md#test-the-agent-while-it-trains) episodes.
- **Restarting**, **Gave up**, **Stopped**.

</details>

With **Train**, the learner's window shows a preview. **Preview During Update** says what it does while the learner learns:
**Keep Running** (the default) or **Pause**.

> [!NOTE]
> A worker that stops is started again, **Restarts** times at most, and training goes on. Its unsent steps are lost, so the
> run cannot be repeated.

---

# Advanced

## Tell the processes apart

`RL.role()` says which process your script runs in. This label shows only in the learner's window:

<!-- snippet: multi_process.preview_label -->
```gdscript
func _ready() -> void:
	visible = RL.role() == RL.ProcessRole.LEARNER
```
<!-- /snippet -->

The roles are `LOCAL` (one process, no workers), `LEARNER`, `WORKER`, `CALIBRATE` (a short trial worker of Auto) and `NONE`
(no Academy). `RL.is_worker()` is true for `WORKER` and `CALIBRATE`. In C# read `RL.Role`.

> [!NOTE]
> The Academy sets the role when it enters the tree. Read it in `_ready()` of nodes under the Academy, or later.

## Change how steps are collected

Put an `RLSyncRollouts` resource in **Sync** and set **Policy Lag** to 1, so workers go on while the learner updates:

```text
MultiProcess (RLMultiProcess)
    Sync   RLSyncRollouts
               Policy Lag   1
```

With **Sync** empty, the algorithm decides. PPO, A2C, MA-POCA and MAPPO run in **rounds**: each worker sends its share, the learner updates,
and the workers wait for the new policy. SAC **streams**: workers never wait. `RLStreamSteps` tunes the streaming of
off-policy algorithms, and `RLSyncRollouts` makes SAC run in rounds too.

<details>
<summary><b>Read more:</b> rounds, streams and repeating a run</summary>

In a round the learner merges the shares in the order of the worker ids, not in the order they arrive. So a fixed seed and a
fixed layout should give the same model again, with a **Policy Lag** of 0 or 1. There is a
[known problem](#repeat-a-run-with-workers) with this.

A stream trains on steps as they come, so arrival order decides the result and a run does not repeat. Steps taken with a
policy more than **Max Policy Lag** updates old are thrown away.

</details>

## Change the transport

The learner and its workers talk over TCP inside your machine. Add an `RLTcpTransport` to **Transport**, under
**Advanced**, to choose the address:

```text
MultiProcess (RLMultiProcess)
    Transport   RLTcpTransport
                    Host   127.0.0.1
                    Port   0
```

Port 0 takes a free port. To talk another way, subclass `RLTransport` and return your own `ITransport`.

## Change how workers start

Add an `RLLocalWorkerLauncher` to **Launcher** to pass Godot arguments to every worker:

```text
MultiProcess (RLMultiProcess)
    Launcher   RLLocalWorkerLauncher
                   Extra Arguments   --verbose
```

The built-in launcher starts headless Godot processes on this machine. A worker's output appears in the learner's output with
`worker 1:` before each line. A launcher for other machines is not built in.

## Write a sync strategy

To add a sync strategy, add two files. The built-in pair to read beside them is `SynchronousRollouts` and `RLSyncRollouts`.

```text
FixedHorizonRollouts.cs     the rule, extends SyncStrategy
RLFixedHorizonRollouts.cs   the Inspector resource, extends RLSyncStrategy
```

The resource creates the rule:

<!-- snippet: research_multiple_processes.strategy_leaf -->
```csharp
[GlobalClass]
public partial class RLFixedHorizonRollouts : RLSyncStrategy
{
    [Export(PropertyHint.Range, "1,4096,1,or_greater")]
    public int StepsPerAgent { get; set; } = 64;

    protected internal override SyncStrategy CreateStrategy() => new FixedHorizonRollouts(StepsPerAgent);
}
```
<!-- /snippet -->

The strategy decides how many steps each agent takes in a round and when the learner updates. This one gives every agent a
fixed number:

<!-- snippet: multi_process.plan -->
```csharp
public override FragmentPlan PlanFragments(WorkerLayout layout, int agentsPerCopy, int stepsPerUpdate, int minStepsPerAgent) =>
    new(StepsPerAgent, layout.Agents(Math.Max(1, agentsPerCopy)));
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> the whole strategy</summary>

<!-- snippet: research_multiple_processes.strategy -->
```csharp
public sealed class FixedHorizonRollouts : SyncStrategy
{
    readonly SynchronousRollouts _rounds = new(policyLag: 0);

    public FixedHorizonRollouts(int stepsPerAgent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stepsPerAgent, 1);
        StepsPerAgent = stepsPerAgent;
    }

    public int StepsPerAgent { get; }
    public override SyncKind Kind => SyncKind.Rollouts;
    public override int MaxPolicyLag => _rounds.MaxPolicyLag;
    public override SyncTerms Terms => new(Kind, MaxPolicyLag, StepsPerAgent);

    public override bool AcceptFragment(int fragmentVersion, int learnerVersion) => _rounds.AcceptFragment(fragmentVersion, learnerVersion);

    public override bool ReadyToUpdate(SyncRound round) => _rounds.ReadyToUpdate(round);

    public override FragmentPlan PlanFragments(WorkerLayout layout, int agentsPerCopy, int stepsPerUpdate, int minStepsPerAgent) =>
        new(StepsPerAgent, layout.Agents(Math.Max(1, agentsPerCopy)));
}
```
<!-- /snippet -->

</details>

The learner and every worker build their own strategy from the node's resource. If a strategy of yours has settings that
workers plan by, carry them in its `Terms`, so a worker that disagrees is refused. The
[reference for multiple processes](../reference/multiple-processes.md) shows a learner and workers in plain C# and
lists the messages they send.

## Write a launcher

To add a launcher, add two files. The built-in pair to read beside them is `LocalWorkerLauncher` and
`RLLocalWorkerLauncher`.

```text
LowPriorityWorkerLauncher.cs     starts the workers, implements IWorkerLauncher
RLLowPriorityWorkerLauncher.cs   the Inspector resource, extends RLWorkerLauncher
```

`Launch` starts one worker. This one starts a Godot process below normal priority:

<!-- snippet: multi_process.start_process -->
```csharp
public IWorkerProcess Launch(WorkerArgs args)
{
    ArgumentNullException.ThrowIfNull(args);
    var start = new ProcessStartInfo(executable)
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    foreach (string argument in WorkerCommandLine.Build(context, args, [], headless: true)) start.ArgumentList.Add(argument);
    var process = Process.Start(start) ?? throw new InvalidOperationException($"'{executable}' did not start.");
    process.PriorityClass = ProcessPriorityClass.BelowNormal;
    return new LocalWorkerProcess(args.Worker, process);
}
```
<!-- /snippet -->

Return it from a subclass of `RLWorkerLauncher`:

<!-- snippet: research_multiple_processes.launcher_leaf -->
```csharp
[GlobalClass]
public partial class RLLowPriorityWorkerLauncher : RLWorkerLauncher
{
    protected internal override IWorkerLauncher CreateLauncher(WorkerLaunchContext context) =>
        new LowPriorityWorkerLauncher(context, OS.GetExecutablePath());
}
```
<!-- /snippet -->

Workers connect to the learner by themselves, so a launcher only has to start them.

<details>
<summary><b>Read more:</b> the whole launcher</summary>

<!-- snippet: research_multiple_processes.low_priority_launcher -->
```csharp
public sealed class LowPriorityWorkerLauncher(WorkerLaunchContext context, string executable) : IWorkerLauncher
{
    public bool CanRender => false;

    public IWorkerProcess Launch(WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in WorkerCommandLine.Build(context, args, [], headless: true)) start.ArgumentList.Add(argument);
        var process = Process.Start(start) ?? throw new InvalidOperationException($"'{executable}' did not start.");
        process.PriorityClass = ProcessPriorityClass.BelowNormal;
        return new LocalWorkerProcess(args.Worker, process);
    }
}
```
<!-- /snippet -->

</details>

---

# Fix a problem

## Training is not faster

The game is probably too light: the time goes into learning, not into playing. Compare with **Train > Workers > One
process**. With workers on **Auto**, the first run also includes the measuring.

## The run stays in one process

A [camera sensor](sensors.md#train-with-a-camera), or another that reads drawn pixels, needs a window, and the built-in
launcher starts workers without one. The log says `multiprocess.needs_rendering`. Train that scene without the node, or use a
[grid sensor](sensors.md#add-a-grid-sensor), which works in workers.

A scene check always runs in one process. That is normal.

## A worker keeps stopping

The **Workers** tab says `Worker 4 stopped answering and is restarting (1 of 3). Its steps from that round were
dropped.` Read the lines that start with its name, such as `worker 4:`, in the **Output** panel (**Show Output** opens it): a
worker runs the same game, so its errors are yours. When it has used up its **Restarts**, the run goes on without it. When every worker has, the run fails,
and still saves what it learned.

## A worker is refused

`multiprocess.worker_refused` means a worker runs other code or another scene than the learner. Build the project again.
If you set **Sync** or another setting from code, do it in the training scene, so workers do it too.

A worker that prints `multiprocess.learner_lost` lost the learner. A worker never trains alone.

---

# Reference

## RLMultiProcess

<!-- api: RLMultiProcess -->
**Settings in the Inspector**

- **Workers** (`Workers`): How many workers: Auto (the default) measures your machine and picks, Fixed uses Worker Count.
- **Worker Count** (`WorkerCount`, default `4`): The number of workers when Workers is Fixed.
- **Copies Per Worker** (`CopiesPerWorker`): How many copies of the game each worker runs: Auto (the default) measures and picks, Fixed uses Copy Count. A scene without an `RLArenaCopies` has one.
- **Copy Count** (`CopyCount`, default `1`): Copies per worker when Copies Per Worker is Fixed. Workers use it in place of the Copies of `RLArenaCopies`.
- **Sync** (`Sync`): How workers and the learner take turns. Empty chooses by the algorithm: PPO and A2C wait for each other in rounds, SAC streams steps.
- **Restarts** (`Restarts`, default `3`): How often a worker that stops is started again before it is given up.
- **Preview During Update** (`PreviewDuringUpdate`, default `KeepRunning`): What the game window does while an update runs: Keep Running goes on playing with the previous policy, Pause freezes it. Without a window it does nothing.
- **Allow Larger Updates** (`AllowLargerUpdates`, default `false`): Lets Auto use so many agents that each update gets bigger than Steps Per Update. Each agent gives at least the algorithm's step floor to an update.
- **Transport** (`Transport`): How the learner and its workers talk. Empty is TCP inside this machine, on a free port.
- **Launcher** (`Launcher`): How workers are started. Empty starts headless Godot processes on this machine.

**Signals**

- `WorkerJoined(int id)`: A worker connected to the run, the first time or after it was started again.
- `WorkerLost(int id, string reason)`: A worker stopped: it is being started again, or was given up after too many restarts. The reason says which.
<!-- /api -->

## Sync strategies

### RLSyncStrategy

<!-- api: RLSyncStrategy -->
**Functions you override**

- `CreateStrategy() -> SyncStrategy` (required): Return a new strategy with this resource's settings. It is asked once for each behavior.
- `Serves(LearningMode mode) -> bool`: Whether on-policy or off-policy behaviors use this strategy. Both do unless you override it; the others keep their algorithm's own.
<!-- /api -->

### RLSyncRollouts

<!-- api: RLSyncRollouts -->
**Settings in the Inspector**

- **Policy Lag** (`PolicyLag`): 0 (the default): workers wait for the new policy, as in one process. 1: they collect the next round while the learner updates, with a policy one update old. In both, the order in which steps arrive does not matter.
<!-- /api -->

### RLStreamSteps

<!-- api: RLStreamSteps -->
**Settings in the Inspector**

- **Max Policy Lag** (`MaxPolicyLag`, default `8`): Steps taken with a policy more than this many updates old are thrown away.
- **Fragment Steps** (`FragmentSteps`): Steps a worker collects before it sends them; 0 (the default) lets the number of workers decide.
<!-- /api -->

## Transports

### RLTransport

<!-- api: RLTransport -->
**Functions you override**

- `CreateTransport() -> ITransport` (required): Return the `ITransport` the learner listens with and workers connect with.
- `ListenEndpoint` (required): The address the learner listens on, in the form your transport reads.
- `TrialEndpoint`: The address Auto's trial runs listen on while the learner holds its own. The same as `ListenEndpoint` unless you override it.
<!-- /api -->

### RLTcpTransport

<!-- api: RLTcpTransport -->
**Settings in the Inspector**

- **Host** (`Host`, default `"127.0.0.1"`): The address the learner listens on and workers connect to.
- **Port** (`Port`): The port to use; 0 (the default) takes a free one.
<!-- /api -->

## Launchers

### RLWorkerLauncher

<!-- api: RLWorkerLauncher -->
**Functions you override**

- `CreateLauncher(WorkerLaunchContext context) -> IWorkerLauncher` (required): Return the `IWorkerLauncher` that starts this run's workers. The context says which scene, project and physics rate to run.
<!-- /api -->

### RLLocalWorkerLauncher

<!-- api: RLLocalWorkerLauncher -->
**Settings in the Inspector**

- **Executable** (`Executable`, default `""`): The Godot program workers run; empty uses the one that runs the learner.
- **Extra Arguments** (`ExtraArguments`): Extra Godot command line arguments for every worker, such as `--verbose`.
<!-- /api -->

## RL

<!-- api: RL: ProcessRole role is_worker -->
**Functions you call**

- `role() -> ProcessRole`: What this process does in a training run; NONE without an Academy, as when you just play the game.
- `is_worker() -> bool`: True in a process that only runs the game for a learner (a worker or an Auto trial). Use it to skip sounds and effects nobody sees or hears.

**Enums**

- `ProcessRole`: What a process of a training run does. LOCAL trains in one process. With workers, LEARNER trains and shows the game, WORKER only runs it, and CALIBRATE is a short trial worker of Auto. NONE means there is no Academy.
  - `NONE`
  - `LOCAL`
  - `LEARNER`
  - `WORKER`
  - `CALIBRATE`
<!-- /api -->

## The complete example

The two scripts, in a training scene with a fixed layout of two workers:

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)
├── MultiProcess (RLMultiProcess)
├── Sound (AudioStreamPlayer)    ← MultiProcessPickupSound
└── PreviewLabel (Label)         ← MultiProcessPreviewLabel
```

<details>
<summary>The sound</summary>

<!-- snippet: multi_process.whole_sound -->
```gdscript
## A game sound that nobody would hear in a worker.
class_name MultiProcessPickupSound
extends AudioStreamPlayer


func play_pickup() -> void:
	if not RL.is_worker():
		play()
```
<!-- /snippet -->

</details>

<details>
<summary>The label</summary>

<!-- snippet: multi_process.whole_label -->
```gdscript
class_name MultiProcessPreviewLabel
extends Label
## "Preview only", shown in the learner's window: what plays there is not trained on.


func _ready() -> void:
	visible = RL.role() == RL.ProcessRole.LEARNER
```
<!-- /snippet -->

</details>

---

**Next:** [Academy and training](academy-and-training.md) · [The training loop and modules](training-loop-and-modules.md) ·
[Editor and debugging](editor-and-debugging.md)
