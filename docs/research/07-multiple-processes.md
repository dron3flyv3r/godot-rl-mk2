# 7. Multiple processes

This chapter shows how a training run is split over processes and how to extend that split. After it you can write an
Academy module that runs where you place it and shares a value with every worker, send messages of your own between
processes, write a sync strategy and a worker launcher with their Inspector resources, run a learner and its workers
from plain C#, and keep such a run reproducible.

## What you'll build

Five small extensions, used on the coin chase of the [overview](01-overview.md):

- `UpdateClockModule`: a module that publishes the update count where training happens and reads it in every process
  that runs the scene.
- `RoundTrips`: a callback that times a message to each worker and back, on module channels of its own.
- `FixedHorizonRollouts`: a sync strategy in which every agent takes a fixed number of steps per round, with its
  Inspector resource `RLFixedHorizonRollouts`.
- `RLLowPriorityWorkerLauncher`: an Inspector launcher that starts workers below the editor's priority.
- `ThreadWorkerLauncher` and `ThreadedRun`: a learner and its workers on threads of one process, with no Godot.

The training scene is the coin chase's training scene with three more nodes:

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)            copies of coin_chase.tscn
├── Workers (RLMultiProcess)          Workers Fixed, Worker Count 2; Copies Per Worker Fixed, Copy Count 1;
│                                     Sync: RLFixedHorizonRollouts (Steps Per Agent 32);
│                                     Launcher: RLLowPriorityWorkerLauncher
├── UpdateBudget (UpdateBudgetModule) Updates 3
└── UpdateClock (UpdateClockModule)
```

## Before you start

Read the [overview](01-overview.md) (its `UpdateBudgetModule` and `CoinLine` are reused here) and
[Curriculum and modules](06-curriculum-and-modules.md) for Academy modules. The node that turns multi-process training
on, and every Inspector setting it has, is the game-dev chapter [Training on more cores](../gamedev/09-training-on-more-cores.md).

## How a run is split

A run with workers has one **learner** process and several **worker** processes. The learner trains and writes the run
folder; it never collects steps of its own. Each worker runs the game headless, decides with the learner's newest
weights, and sends its steps to the learner. Workers always connect to the learner.

A process's **role** is a `ProcessRole` (namespace `GodotRL.Distributed`): `Local` (one process, as without workers),
`Learner`, `Worker`, or `Calibrate` (a short trial process of the layout calibration). `ProcessRole.JoinsLearner()` is
true for `Worker` and `Calibrate`. Game code reads the role with `RL.role()` in GDScript (`RL.ProcessRole`) and
`RL.Role` in C#; `RL.is_worker()` and `RL.IsWorker` are true in a worker or a trial, for example to skip audio there.

The two sides are two classes, both usable without a scene:

- `Learner` listens on a transport, admits workers, answers each behavior's policy signature, takes the workers' steps
  by its sync strategy, updates, and sends weights and synced values back. Its options are a `LearnerOptions` record.
- `WorkerClient` connects with a `WorkerArgs` record (the learner's endpoint, the run's token, its worker id, seed and
  copies), says hello, links each behavior's session, loads weights and sends fragments of steps. It ends with a
  `WorkerExitCode`: 0 when the learner stopped it, 1 on an error, 3 when it was refused.

Neither blocks: each has a `Poll()` that does everything due, once per tick. A **route** (an `IUpdateRoute`, namespace
`GodotRL.Training`) connects a process's sessions to one of them: `LocalRoute` trains in place, `LearnerRoute` wraps a
`Learner`, `WorkerRoute` wraps a `WorkerClient`. The Academy asks its modules for the route once per run, then calls it
for every session; a route's `Scene` (a `SceneDrive`) says whether the process's scene collects steps (`Collect`), shows
the newest weights in a window (`Preview`), or does nothing (`Idle`).

**Rounds.** For an on-policy algorithm the steps travel in synchronous rounds. Each `Weights` message a worker gets is
the grant of one round. The worker collects its share of one update (a `FragmentPlan`), sends it as one `Fragment`, and
waits. The learner trains once every worker of the round has sent its share, merged in worker-id order, then sends the
next weights. **Policy lag** is how many versions a worker may act behind the learner: 0 (strict, the default) means
every round uses the newest weights; 1 means workers collect the next round while the learner updates. An off-policy
algorithm (SAC) streams instead: workers send fragments as they fill and never wait, and the learner drops fragments
more versions old than its lag.

**The wire.** Messages travel over an `ITransport` (`TcpTransport` on this machine's loopback address, or
`LoopbackTransport` within one process), framed by a `FramedChannel`. The [reference](#the-wire) below lists them.

### The two API levels

The sugar is one node: `RLMultiProcess` under the `RLAcademy`, set up in the Inspector (**Workers**, **Copies Per
Worker**, **Sync**, **Restarts**, **Preview During Update**, **Allow Larger Updates**, and **Transport** and **Launcher**
under **Advanced**). [Training on more cores](../gamedev/09-training-on-more-cores.md) explains each. The node answers
the Academy's `CreateRoute` with a `LearnerRoute` around a `Learner` made from its settings, or, in a process the learner
started, with a `WorkerRoute`. Its three resources turn into primitives: an `RLSyncStrategy` makes a `SyncStrategy`, an
`RLWorkerLauncher` makes an `IWorkerLauncher`, an `RLTransport` makes an `ITransport`. A resource of your own is one
subclass, and the Inspector offers it in the resource's create menu.

The primitives are the core types under `GodotRL.Distributed`: the learner, the worker client and the routes, plus
synced values, module channels, sync strategies, launchers, layout sources and the calibration search. Most modules
need only steps 1 and 2 below; the node builds the rest.

## Steps

### 1. Place a module where it runs

An Academy module says where it runs with `Placement`, a `ModulePlacement`:

| Placement | Runs in | Built-in examples |
|---|---|---|
| `Training` (the default) | one process, the learner | stop conditions such as `RLStopAtReward`, `RLEvaluation` |
| `Scene` | one process, workers, the learner's preview | none built in: a module that only shapes the game |
| `Everywhere` | every process | `RLCurriculumLearning` |

In one process every placement runs, so a module written for workers runs unchanged without them. A module that is
not placed in a process is neither configured nor asked for a callback there.

A **synced value** is a value decided where training happens and read where the scene runs. Its name is a
`SyncedKey<T>` (namespace `GodotRL.Distributed.Sync`), declared once beside the module, with the codec that carries it
(`SyncCodecs` has the plain kinds; a kind of your own brings an `ISyncCodec<T>`). The name has the owner `guide.`:

<!-- snippet: research_multiple_processes.synced_key -->
```csharp
public static class UpdateClock
{
    public static readonly SyncedKey<int> Updates = new("guide.update_clock/updates", SyncCodecs.Int32);
}
```
<!-- /snippet -->

A callback publishes it after each update of the real run:

<!-- snippet: research_multiple_processes.publish -->
```csharp
public sealed class PublishUpdates(SyncedValues synced) : TrainingCallback
{
    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        if (!ctx.IsPreflight) synced.Publish(UpdateClock.Updates, update.Update);
    }
}
```
<!-- /snippet -->

The module places itself everywhere. In every process it watches the value; where training happens (not in a process
that joins a learner) it also publishes it:

<!-- snippet: research_multiple_processes.module -->
```csharp
[GlobalClass]
public partial class UpdateClockModule : RLAcademyModule
{
    SyncedValues? _publishTo;
    IDisposable? _watch;

    public int Updates { get; private set; }

    protected internal override ModulePlacement Placement => ModulePlacement.Everywhere;

    protected internal override void ConfigureRun(RunSetup setup)
    {
        _watch?.Dispose();
        _watch = setup.Synced.Watch(UpdateClock.Updates, updates => Updates = updates);
        _publishTo = setup.Role.JoinsLearner() ? null : setup.Synced;
    }

    protected internal override TrainingCallback? CreateCallback() => _publishTo is { } synced ? new PublishUpdates(synced) : null;
}
```
<!-- /snippet -->

`RunSetup.Synced` is the route's `SyncedValues`. A value changes only at a **version boundary**: the learner applies
what was published once an update has ended, sends it to every worker just before the weights of the next round, and
each worker applies it when it loads those weights, before any agent acts. So every step of a round is taken under one
known set of values. In one process the boundary is every tick. A worker that joins late, or is started again, gets
every value in its welcome. Publishing on a worker throws.

In the coin chase's training scene without workers (`train_with_clock.tscn`), a run of 3 updates ends with
**Updates** at 2: the count of the last update is published, but the run ends before another boundary applies it.

### 2. Send messages of your own

When a value at a boundary is not enough, a module talks on channels of its own through the route's `ModuleRouter`
(`RunSetup.Route.Messages`, or `TrainingContext.Messages` in a callback). A channel is a `ModuleChannel` key, declared
once:

<!-- snippet: research_multiple_processes.channel -->
```csharp
public sealed class RoundTrips : TrainingCallback
{
    public static readonly ModuleChannel Ping = new("guide.round_trips/ping");
    public static readonly ModuleChannel Pong = new("guide.round_trips/pong");

    readonly ModuleRouter _router;
    readonly Dictionary<int, TimeSpan> _latest = new();

    public RoundTrips(ModuleRouter router)
    {
        _router = router;
        if (router.Role != ProcessRole.Learner) router.On(Ping, Answer);
        if (router.Role != ProcessRole.Worker) router.On(Pong, Time);
    }

    public IReadOnlyDictionary<int, TimeSpan> Latest => _latest;

    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
    {
        Span<byte> sent = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(sent, Stopwatch.GetTimestamp());
        _router.Broadcast(Ping, sent);
    }

    void Answer(ModuleMessage ping) => _router.Send(Pong, ping.Payload.Span);

    void Time(ModuleMessage pong) =>
        _latest[pong.From] = Stopwatch.GetElapsedTime(BinaryPrimitives.ReadInt64LittleEndian(pong.Payload.Span));
}
```
<!-- /snippet -->

The router's rules:

- `On(channel, handler)` handles a channel; dispose the result to stop.
- On a worker, `Send` goes to the learner. On the learner, `Send(channel, payload, to)` goes to worker `to`, and
  `Broadcast` to every worker. In one process both come back to the same router's handlers.
- A message's `From` is 0 from the learner (or from this process) and the worker's id from a worker.
- Messages are delivered when the session polls, never inside `Send`.
- A message from another process on a channel nobody handles is dropped with one `multiprocess.unhandled_module_channel`
  warning per channel, since modules may run in different processes.

In the threaded run of step 5 every worker answers the learner's pings.

### 3. Write a sync strategy

A `SyncStrategy` decides when the learner takes a worker's steps and when it updates. The built-ins are
`SynchronousRollouts` (any algorithm; the default on-policy) and `StreamedSteps` (off-policy only; the default for
SAC). To add a strategy, add a subclass and, for the Inspector, an `RLSyncStrategy` leaf.

`FixedHorizonRollouts` keeps the built-in strict rounds and changes only the plan: every agent takes exactly
`StepsPerAgent` steps per round, so an update holds agents × that many steps, whatever **Steps Per Update** says:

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

What each member answers:

| Member | Asked by | Answers |
|---|---|---|
| `Kind` | both sides | `Rollouts` (a worker waits at the end of its share) or `Streamed` |
| `MaxPolicyLag` | the learner, the status | the oldest version a fragment may come from |
| `AcceptFragment` | the learner | whether a fragment taken with a version is trained on |
| `ReadyToUpdate` | the learner, every tick | whether to update, from the `SyncRound` (expected workers, fragments in, steps by worker) |
| `PlanFragments` | each worker, at each boundary | the steps per agent and the agents of one round, from the layout and the update size |
| `Terms` | the learner, then each worker | a `SyncTerms` (kind, lag, fragment steps) the two sides compare |

The Inspector leaf holds the setting and makes the strategy:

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

`CreateStrategy` is `protected internal`, as `CreateCallback` is. Set the resource on the node's **Sync**. A leaf's
`Serves(mode)` says which behaviors use it (every one by default; `RLStreamSteps` serves off-policy ones only).

**One rule on both sides.** Each behavior's strategy is `SyncStrategy.Choose(chooser, mode)`: the chooser's answer for
the behavior's `LearningMode`, or the built-in for that mode. The node passes one chooser to the learner
(`LearnerOptions.Sync`) and to every worker (`WorkerClient.Sync`); in plain C# pass the same one. The learner sends its
strategy's `Terms` with its answer to each behavior. A worker whose own strategy has other terms is refused: it sends
`Refused` with the reason `Sync`, exits with code 3, and the learner gives that worker up without restarts. That is why
`FixedHorizonRollouts` overrides `Terms` to carry `StepsPerAgent`: a worker planning another horizon would otherwise pass
the check and collect rounds of the wrong size. In the example's test, workers that plan 16 steps against the learner's
32 end the run with "every worker was given up", and the reason ends with "give both the same sync strategy".

With 2 workers of one coin chase each and Steps Per Agent 32, each update of `train_on_workers.tscn` holds 64 steps, and
3 updates hold 192.

### 4. Start workers your own way

A learner starts its workers through an `IWorkerLauncher` (namespace `GodotRL.Distributed.Launch`):

- `Launch(WorkerArgs)` starts one worker and returns its `IWorkerProcess` (`Worker`, `IsRunning`, `ExitCode`,
  `TryReadLine` for its output, `Kill`). It must not block.
- `CanRender` says whether it can start workers that render, for sensors that read pixels.

The learner calls it for workers 1 to n once the layout is known, and again for a lost worker it starts once more. A
worker always connects to the learner, so a launcher only starts the process. The built-in `LocalWorkerLauncher`
(namespace `GodotRL.MultiProcess.Launcher`) starts this machine's Godot headless, with the command line
`WorkerCommandLine.Build` writes, and wraps the process in a `LocalWorkerProcess` that reads its output.

To add a launcher, add an `IWorkerLauncher` and, for the Inspector, an `RLWorkerLauncher` leaf. This one starts the same
command line below normal priority:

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

Set it on the node's **Launcher** (under **Advanced**). The `WorkerLaunchContext` carries the scene, the project folder
and the physics rate. The example's test trains `train_on_workers.tscn` with it: two worker processes join, the run
stops after its 3 updates, and both workers stop.

A launcher does not have to start processes at all. This one runs each worker on a thread of the learner's process; the
learner watches and restarts the threads as it would processes:

<!-- snippet: research_multiple_processes.launcher -->
```csharp
public sealed class ThreadWorkerLauncher(Func<WorkerArgs, CancellationToken, int> run) : IWorkerLauncher
{
    public bool CanRender => false;

    public IWorkerProcess Launch(WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return new ThreadWorkerProcess(args.Worker, token => run(args, token));
    }
}
```
<!-- /snippet -->

`ThreadWorkerProcess` reports the thread as running until the worker's function returns, gives what it returned as the
exit code, and cancels the function's token on `Kill`.

### 5. Run a learner and its workers in plain C#

`ThreadedRun` is a whole multi-process run without Godot: a `Learner` on the calling thread, its workers on threads
started by `ThreadWorkerLauncher`, over a `LoopbackTransport` that carries the same framed bytes as TCP. The learner
gets a fixed layout, a `LearnerRoute` whose scene idles, and one session that publishes the update clock and times the
round trips:

<!-- snippet: research_multiple_processes.learner -->
```csharp
public ThreadedRunResult Train(WorkerLayout layout, long totalSteps)
{
    var options = new LearnerOptions
    {
        Endpoint = Endpoint, Token = Token, BuildId = BuildId, Layout = layout, Seed = seed, Sync = Sync,
        Launcher = new ThreadWorkerLauncher(Work),
    };
    using var learner = new Learner(_transport, options);
    using var route = new LearnerRoute(learner, SceneDrive.Idle);
    var roundTrips = new RoundTrips(route.Messages);
    using var session = Session(route, seed, totalSteps, new PublishUpdates(route.Synced), roundTrips);
    route.Open(session);
    session.Begin();
    while (session.IsActive)
    {
        session.Poll();
        route.Poll(session);
    }
    route.Close(session);
    return ThreadedRunResult.Of(session, learner, roundTrips, _seen);
}
```
<!-- /snippet -->

`route.Open` hosts the session's behavior; `route.Poll` polls the learner, which starts the workers at its first poll.
`route.Close` stops the workers once the session has ended. Each worker runs `CoinLine` copies through a `TrainingLoop`
and hands its steps to its route after each step:

<!-- snippet: research_multiple_processes.worker -->
```csharp
int Work(WorkerArgs args, CancellationToken stop)
{
    var client = new WorkerClient(_transport, args) { BuildId = BuildId, Sync = WorkerSync ?? Sync };
    using var route = new WorkerRoute(client);
    using var watch = route.Synced.Watch(UpdateClock.Updates, updates => Saw(args.Worker, updates));
    using var session = Session(route, args.Seed, totalSteps: null, new RoundTrips(route.Messages));
    route.Open(session);
    var loop = new TrainingLoop(new CoinLine(args.Copies), session);
    while (!stop.IsCancellationRequested && loop.Step()) route.Poll(session);
    route.Close(session);
    return route.ExitCode ?? WorkerExitCode.Error;
}
```
<!-- /snippet -->

`route.Open` waits for the learner's first weights. In a synchronous run `route.Poll` holds the worker between rounds,
and ends its session once the learner stops it. Both sides build the session the same way, with the route's role, module
router and update runner; the policy signatures must match, or the learner refuses the worker:

<!-- snippet: research_multiple_processes.session -->
```csharp
TrainingSession Session(IUpdateRoute route, long runSeed, long? totalSteps, params TrainingCallback[] callbacks)
{
    var specs = new CoinLine(1);
    var context = new TrainerContext(specs.Observation, specs.Actions, SeedSequence.Root(runSeed).Spawn("behavior"))
    {
        Behavior = Behavior,
        Role = route.Role,
    };
    var options = new SessionOptions { TotalSteps = totalSteps, Messages = route.Messages, UpdateRunner = route.CreateUpdateRunner() };
    var list = new CallbackList(ErrorPolicy.Throw);
    foreach (var callback in callbacks) list.Add(callback);
    return new TrainingSession(context, algorithm, options, list);
}
```
<!-- /snippet -->

`TrainingLoop.Step` also asks its session to update when the trainer's store is ready. A worker's share must therefore
stay below the trainer's own update size; with the built-in plan that holds for two or more workers.

With 2 workers of 2 copies each, `FixedHorizonRollouts(32)` and a budget of 512 steps, the run makes 4 updates of 128
steps in well under a second. Every worker watched the update clock change to 1, 2 and 3, each at the start of the
round collected with that version, and answered a round trip.

### 6. Keep a run reproducible

A synchronous run with a fixed seed and a fixed layout trains the same weights, bit for bit. The example's test trains
`ThreadedRun` twice with seed 3 and 2 workers, and the weights are equal; with seed 4 they differ. What makes it so:

- Worker `n` runs with the seed `SeedSequence.Root(seed).Spawn("worker").Spawn(n)` (`WorkerArgs.Seed`) as its run seed,
  so its copies and its sessions draw the same numbers in every run.
- A round's size comes from `PlanFragments`, a pure function of the layout and the settings.
- The learner merges fragments, statistic deltas and episodes in worker-id order, never in arrival order.
- Synced values change only at boundaries.
- Rounds wait for every worker of the layout on its first start, so a worker that starts late changes nothing.

What breaks it, and how the run says so:

- A lost worker: the workers section of the run's `run.json` says `reproducible: false`, with the reason in
  `not_reproducible`, and `multiprocess.not_reproducible` warns once.
- A resumed run with another layout (marked the same way).
- Streamed steps, where arrival order decides.
- An Auto layout, which another calibration may choose differently; fix both numbers for a run that must repeat.
- An evaluation time limit (`RLEvaluation`'s **Time Limit**), and stop rules that read wall time.
- A strategy of your own whose `ReadyToUpdate` or `PlanFragments` depends on timing.
- Game code that draws from an unseeded stream (`randf()`); draw from `RL.rng_for(self)` instead.

## Reference

### The wire

A frame is a u32 little-endian length, then the message: one id byte and its payload. `FramedChannel` bounds every
read (`WireProtocol.MaxFrameBytes`, 64 MiB): a longer frame closes the channel with the reason, and so does a message
that cannot be decoded.
Each message is a `readonly record struct` implementing `IWireMessage<TSelf>` in `GodotRL.Distributed.Messages`; codegen
writes the id table (`WireDispatch`, `WireHandler`) from them. `WireProtocol.Version` is 5. `Hello` and `Refused` keep
their id and layout forever, so any two versions can refuse each other.

| Id | Message | From | Carries |
|---|---|---|---|
| 1 | `Hello` | worker | protocol version, build id, token, worker id |
| 2 | `Refused` | either | a `RefuseReason` (Protocol, Build, Token, Signature, Full, Stopping, Other, Sync) and the text |
| 3 | `Welcome` | learner | run id, worker seed, copies, every synced value |
| 4 | `Spec` | worker | request number, behavior name, policy signature |
| 5 | `Weights` | learner | behavior handle, version, policy snapshot, statistics |
| 6 | `Fragment` | worker | handle, version, fragment number, agents, steps, statistic deltas, episodes and game metrics, extension blocks |
| 7 | `Heartbeat` | either | phase, steps per second, version, copies |
| 8 | `Synced` | learner | synced key, version, value |
| 9 | `Stop` | learner | a `StopReason` and the text |
| 10 | `Module` | either | one module channel frame |
| 11 | `SpecAnswer` | learner | the request number, accepted or not, the handle, the behavior's `SyncTerms`, or the refusal |

Messages are part of the plugin: outside code talks on module channels instead. Framing one message by hand:

<!-- snippet: research_multiple_processes.wire -->
```csharp
public static Hello SendHello(Hello hello)
{
    var (workerEnd, learnerEnd) = LoopbackLink.Pair();
    using var worker = new FramedChannel(workerEnd);
    using var learner = new FramedChannel(learnerEnd);
    worker.Send(hello, new WireBuffer());
    return learner.TryReceive(out var frame) ? WireMessages.Decode<Hello>(frame) : throw new InvalidOperationException("Nothing arrived.");
}
```
<!-- /snippet -->

### Calibration

When a layout number is Auto, the learner gets its layout from an `ILayoutSource` (namespace
`GodotRL.Distributed.Layout`). `LearnerRoute` asks it every tick with a `LayoutRequest` (a `LayoutKey` of scene, policy
signatures, cores and plugin version, and the strictest `CalibrationBudget` of the behaviors) until it answers; null
means not known yet. Its `Origin` (`Fixed`, `Auto` or `Mixed`) is what the Live page shows. In plain C#, pass a source
of your own to `new LearnerRoute(learner, scene, layouts)` with a `Learner` built without a layout. The node always uses
the built-in sources: `ChosenLayouts` keeps the numbers set by hand, and `CalibratingLayoutSource` answers from the
cache (`LayoutCache`) or measures with a `LayoutCalibrator`.

The search itself, `LayoutSearch` (namespace `GodotRL.Distributed.Calibration`), is a state machine without time or
processes: `Next` is the layout to measure, `Report` takes a `TrialResult`, and `Outcome` decides. Its settings are a
`CalibrationSettings` record (cores, `MaxCopiesPerWorker`, `MinGain` 5%, the budget, fixed numbers, trial timing).
Driven by a model of a machine instead of trials:

<!-- snippet: research_multiple_processes.search -->
```csharp
public static CalibrationOutcome Search(CalibrationSettings settings, Func<WorkerLayout, float> stepsPerSecond)
{
    var search = new LayoutSearch(settings);
    while (search.Next is { } layout)
        search.Report(new TrialResult(layout, stepsPerSecond(layout), AgentsPerCopy: 1, Trace: null, Failure: null));
    return search.Outcome(DateTimeOffset.UnixEpoch);
}
```
<!-- /snippet -->

On the example's model of 8 cores (workers help up to 6, copies up to 4), the search measures 8 layouts and picks
`7 × 4`, 12 times as fast as one process. Before a trial with many copies measures, an `ICopyProbe` (implemented by the
trial's route) plays scripted actions and traces copy 0, and `IsolationJudge` compares the traces to find copies that
reach each other.

### Evaluation

`RLEvaluation` fills `RunSetup.Evaluation` with an `EvaluationPlan`: `Every` updates, `Episodes` episodes, and a `Cap`
(an `EvaluationCap` of `MaxEpisodeSteps` and `MaxSeconds`, zero for none). By default the episodes are played where the
scene runs, split over the live workers in id order (`EvaluationOnWorkers`), and merged in id order. A plan's `Runner`
(a factory from an `EvaluationRunnerSetup`, the session and its route, to an `IEvaluationRunner`) plays them another
way. Hand each result to `TrainingSession.OnEvaluated`.

### Every seam

The overview's [seam table](01-overview.md#every-seam) lists each seam of this chapter with the built-in to copy.

## What you see

The coin chase trains on two worker processes started below normal priority, with updates of exactly 64 steps, and
stops after 3 updates with `stopped by UpdateBudget: used its 3 updates`. In plain C#, two worker threads train the coin
line, watch the update clock, answer the round trips and repeat bit for bit; workers that plan another horizon are
refused.

## Next

- [Models and inference](08-models-and-inference.md): read and play the model the learner wrote.
- [Training on more cores](../gamedev/09-training-on-more-cores.md): the node and its settings, from the game side.
- [Testing extensions](10-testing-extensions.md): test a strategy or a launcher on the real path.
