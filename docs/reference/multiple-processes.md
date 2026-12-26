# Multiple processes

How a learner and its workers talk, and the C# you need to run, extend or repeat such a run. To train on more cores, read
[Training on more cores](../systems/multi-process.md) first.

<!-- snippet: research_multiple_processes.learner_setup -->
```csharp
var options = new LearnerOptions
{
    Endpoint = Endpoint, Token = Token, BuildId = BuildId, Layout = layout, Seed = seed, Sync = Sync,
    Launcher = new ThreadWorkerLauncher(Work),
};
using var learner = new Learner(_transport, options);
using var route = new LearnerRoute(learner, SceneDrive.Idle);
```
<!-- /snippet -->

**On this page:** [who does what](#who-does-what) · [run it in plain C#](#run-it-in-plain-c) · [place a module](#place-a-module) · [sync a value](#sync-a-value) · [send messages](#send-messages) · [sync strategies](#sync-strategies) · [launchers](#launchers) · [repeat a run](#repeat-a-run) · [the wire](#the-wire) · [calibration](#calibration) · [evaluation](#evaluation) · [namespaces](#namespaces)

---

## Who does what

One **learner** trains and writes the run folder. It collects no steps. Each **worker** runs the game headless, decides with
the learner's newest weights and sends its steps back. Workers connect to the learner.

A process's role is a `ProcessRole` (in `GodotRL.Distributed`): `None`, `Local`, `Learner`, `Worker` or `Calibrate` (a
short trial worker of Auto). `ProcessRole.JoinsLearner()` is true for the last two.

- `Learner` listens, admits workers, answers each behavior's policy signature, takes steps by its sync strategy, updates, and sends weights and synced values.
- `WorkerClient` connects with `WorkerArgs` (endpoint, token, worker id, seed, copies), loads weights and sends **fragments**: its share of one round.
- A **route** (`IUpdateRoute`, in `GodotRL.Training`) connects a process's sessions to them: `LocalRoute`, `LearnerRoute` or `WorkerRoute`.

Neither side blocks. Each has a `Poll()` that does what is due, once a tick. A learner's settings are a `LearnerOptions`.
The Academy asks its modules for the route once per run, then uses it for every session.

<details>
<summary><b>Read more:</b> rounds, lag and streaming</summary>

On-policy steps travel in rounds. Each `Weights` message grants one round: the worker collects its share (a
`FragmentPlan`), sends one `Fragment` and waits. The learner trains once every worker of the round has sent, merges in
worker-id order, and sends the next weights.

Behaviors that travel in rounds share them. A worker's round ends when its first behavior has its share, and it sends one
`Fragment` per behavior, whole share or not. The learner updates the behaviors with enough steps and keeps the steps of the
others, whose policy did not change.

**Policy lag** is how many versions a worker may act behind: 0 (the default) always uses the newest weights, 1 lets
workers collect the next round while the learner updates.

An off-policy algorithm streams instead: workers send as fragments fill and never wait, and the learner drops fragments
older than its lag.

A route's `Scene` (a `SceneDrive`) says whether the process's scene collects steps (`Collect`), shows the newest weights in
a window (`Preview`) or does nothing (`Idle`).

</details>

<details>
<summary><b>Read more:</b> how a worker ends</summary>

A worker exits with a `WorkerExitCode`: 0 when the learner stopped it, 1 on an error, 3 when it was refused.

</details>

The node `RLMultiProcess` builds all of this: it answers the Academy's `CreateRoute` with a `LearnerRoute`, or a
`WorkerRoute` in a process the learner started. Its resources make the primitives: `RLSyncStrategy` a `SyncStrategy`,
`RLWorkerLauncher` an `IWorkerLauncher`, `RLTransport` an `ITransport`.

## Run it in plain C#

A whole run works without Godot: a learner on the calling thread, workers on threads, over a `LoopbackTransport` that
carries the same framed bytes as TCP. The learner above then drives its session and its route:

<!-- snippet: research_multiple_processes.learner_loop -->
```csharp
route.Open(session);
session.Begin();
while (session.IsActive)
{
    session.Poll();
    route.Poll(session);
}
route.Close(session);
```
<!-- /snippet -->

<details>
<summary>The whole method</summary>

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
    learner.Dispose(); // Waits until the workers have read the last values and stopped.
    return ThreadedRunResult.Of(session, learner, roundTrips, _seen);
}
```
<!-- /snippet -->

</details>

Each worker plays `CoinLine` copies:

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

Both sides build their sessions the same way, with the route's role, messages and update runner:

<!-- snippet: research_multiple_processes.session_options -->
```csharp
var options = new SessionOptions { TotalSteps = totalSteps, Messages = route.Messages, UpdateRunner = route.CreateUpdateRunner() };
var list = new CallbackList(ErrorPolicy.Throw);
foreach (var callback in callbacks) list.Add(callback);
return new TrainingSession(context, algorithm, options, list);
```
<!-- /snippet -->

<details>
<summary>The whole method</summary>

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

</details>

`route.Open` hosts the behavior (on a worker it waits for the first weights), `route.Poll` moves it along and `route.Close`
ends it. The policy signatures must match, or the learner refuses the worker.

<details>
<summary><b>Read more:</b> why a worker never updates</summary>

A `WorkerRoute` makes a `RemoteUpdateRunner`, whose `UpdatesLocally` is false: the session ships its steps instead of
updating, however large its share. A session with no runner gets one too when its role joins a learner.

</details>

With 2 workers of 2 copies, [`FixedHorizonRollouts(32)`](../systems/multi-process.md#write-a-sync-strategy) and 512 steps,
the run makes 4 updates of 128 steps.

## Place a module

A module says where it runs with its `Placement`:

<!-- snippet: research_multiple_processes.module_watch -->
```csharp
protected internal override ModulePlacement Placement => ModulePlacement.Everywhere;

protected internal override void ConfigureRun(RunSetup setup)
{
    _watch?.Dispose();
    _watch = setup.Synced.Watch(UpdateClock.Updates, updates => Updates = updates);
    _publishTo = setup.Role.JoinsLearner() ? null : setup.Synced;
}

protected internal override TrainingCallback? CreateCallback() => _publishTo is { } synced ? new PublishUpdates(synced) : null;
```
<!-- /snippet -->

<details>
<summary>The whole module</summary>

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

</details>

- `Training` (the default): the learner only. Stop conditions and `RLEvaluation`.
- `Scene`: where steps are collected, which is the workers. For a module that only shapes the game.
- `Everywhere`: every process. `RLCurriculumLearning`.

In one process every module runs in full, so a module written for workers runs unchanged without them. A module absent from
a process is neither configured nor asked for a callback there.

<details>
<summary><b>Read more:</b> a learner that previews</summary>

`Scene` and `Everywhere` differ only on the learner. With a preview window, a `Scene` module is configured, so its
parameter provider and synced watches keep the preview playing as the workers do, but its callback, step transform,
curriculum, ranking and evaluation do not join the sessions: it cannot see the learner's updates. On a headless learner it
is absent. `ModulePlacements.PresenceIn` is the rule, answering `Full`, `SceneSide` or `Absent`.

</details>

## Sync a value

A **synced value** is decided where training happens and read where the scene runs. Declare its key once:

<!-- snippet: research_multiple_processes.synced_key -->
```csharp
public static class UpdateClock
{
    public static readonly SyncedKey<int> Updates = new("guide.update_clock/updates", SyncCodecs.Int32);
}
```
<!-- /snippet -->

Publish it on the training side:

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

Watch it anywhere with `setup.Synced.Watch()`, as the module above does. `SyncCodecs` has codecs for the plain types; a
type of your own brings an `ISyncCodec<T>`. Publishing on a worker throws.

A value changes only at a **version boundary**, so every step of a round is taken under one known set of values.

<details>
<summary><b>Read more:</b> when a boundary is</summary>

The learner applies what was published once an update ends, sends it to each worker just before the next weights, and the
worker applies it when it loads them, before any agent acts. In one process every tick is a boundary.

The end of a run is a boundary too: the last published value reaches every worker the learner stops. A worker that lost its
learner or was refused applies nothing more. A late or restarted worker gets every value when it is welcomed.

Put the `UpdateBudgetModule` of [How GodotRL works](../guides/how-godotrl-works.md#add-it-under-the-academy), set to 3
updates, above the clock module. The clock then ends at 2: the budget's callback ends the run in the third `AfterUpdate`,
and callbacks after it are not called.

</details>

## Send messages

Give each kind of message a `ModuleChannel` key, and handle it on the route's `ModuleRouter`
(`RunSetup.Route.Messages`, or `TrainingContext.Messages` in a callback):

<!-- snippet: research_multiple_processes.channel_keys -->
```csharp
public static readonly ModuleChannel Ping = new("guide.round_trips/ping");
public static readonly ModuleChannel Pong = new("guide.round_trips/pong");
```
<!-- /snippet -->

<!-- snippet: research_multiple_processes.channel_on -->
```csharp
public RoundTrips(ModuleRouter router)
{
    _router = router;
    if (router.Role != ProcessRole.Learner) router.On(Ping, Answer);
    if (router.Role != ProcessRole.Worker) router.On(Pong, Time);
}
```
<!-- /snippet -->

<!-- snippet: research_multiple_processes.channel_ping -->
```csharp
public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx)
{
    Span<byte> sent = stackalloc byte[sizeof(long)];
    BinaryPrimitives.WriteInt64LittleEndian(sent, Stopwatch.GetTimestamp());
    _router.Broadcast(Ping, sent);
}
```
<!-- /snippet -->

The other side answers, and the sender times the answer:

<!-- snippet: research_multiple_processes.channel_reply -->
```csharp
void Answer(ModuleMessage ping) => _router.Send(Pong, ping.Payload.Span);

void Time(ModuleMessage pong) =>
    _latest[pong.From] = Stopwatch.GetElapsedTime(BinaryPrimitives.ReadInt64LittleEndian(pong.Payload.Span));
```
<!-- /snippet -->

<details>
<summary>The whole callback</summary>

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

</details>

- `On(channel, handler)` handles a channel; dispose the result to stop.
- `Send` goes from a worker to the learner. The learner's `Send(channel, payload, to)` goes to one worker, `Broadcast` to all. In one process both come back to you.
- `From` is 0 for the learner (or this process), else the worker's id.
- Messages arrive when the session polls, never inside `Send`.

> [!NOTE]
> A message from another process on a channel nobody handles is dropped, with one `multiprocess.unhandled_module_channel`
> warning per channel.

## Sync strategies

A `SyncStrategy` decides when the learner takes a worker's steps and when it updates. Built in: `SynchronousRollouts` (the
default on-policy) and `StreamedSteps` (off-policy only, the default for SAC). Writing one is on
[the system page](../systems/multi-process.md#write-a-sync-strategy). Its members:

- `Kind`: `Rollouts` (a worker waits at the end of its share) or `Streamed`.
- `MaxPolicyLag`: the oldest version a fragment may come from.
- `AcceptFragment`: the learner asks whether to train on a fragment.
- `ReadyToUpdate`: the learner asks each tick, with the `SyncRound` (expected workers, fragments in, steps by worker).
- `PlanFragments`: each worker asks at each boundary for the steps per agent and the agents of a round.
- `Terms`: a `SyncTerms` (kind, lag, fragment steps) both sides compare.

Both sides pick a behavior's strategy with `SyncStrategy.Choose(chooser, mode)`: your chooser's answer for the behavior's
`LearningMode`, or the built-in. In plain C#, pass the same chooser as `LearnerOptions.Sync` and `WorkerClient.Sync`.

> [!WARNING]
> A worker whose `Terms` differ is refused with the reason `Sync` ("give both the same sync strategy"), exits with code 3 and
> is not restarted. Carry every setting workers plan by in `Terms`.

In the Inspector, a resource's `Serves(mode)` says which behaviors use it: every one by default, `RLStreamSteps` off-policy
ones only.

## Launchers

An `IWorkerLauncher` (in `GodotRL.Distributed.Launch`) starts processes, or anything that acts like one:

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

This one runs each worker on a thread of the learner's process. Its `ThreadWorkerProcess` counts as running until the
worker's function returns, which gives the exit code, and `Kill` cancels the function's token.

- `Launch(WorkerArgs)` returns an `IWorkerProcess` (`Worker`, `IsRunning`, `ExitCode`, `TryReadLine`, `Kill`). It must not block.
- `CanRender` says whether it can start workers that render, for sensors that read pixels.

The learner calls it for workers 1 to n once the layout is known, and again to restart a lost one. The built-in
`LocalWorkerLauncher` starts headless Godot with the command line `WorkerCommandLine.Build` writes. An Inspector resource is
on [the system page](../systems/multi-process.md#write-a-launcher).

## Repeat a run

A synchronous run with a fixed seed and a fixed layout (workers **and** copies) trains the same weights, bit for bit.
`reproducible` in `run.json` speaks of the layout the run used: a rerun on **Auto** may measure another one.

- Worker `n` runs with the seed `SeedSequence.Root(seed).Spawn("worker").Spawn(n)`.
- A round's size comes from `PlanFragments`, a pure function of the layout and settings.
- Fragments, statistics and episodes are merged in worker-id order, never arrival order.
- Synced values change only at boundaries.
- Rounds wait for every worker on its first start.

What breaks it:

- A lost worker. The workers section of `run.json` then says `reproducible: false`, with the reason in `not_reproducible`, and `multiprocess.not_reproducible` warns once.
- A resumed run with another layout, marked the same way.
- Streamed steps, where arrival order decides.
- An Auto layout, which another measurement may choose differently.
- `RLEvaluation`'s **Time Limit**, and stop rules that read wall time.
- A strategy whose `ReadyToUpdate` or `PlanFragments` depends on timing.
- `randf()` in game code. Draw from `RL.rng_for(self)`.

## The wire

Messages travel over an `ITransport` (`TcpTransport` on the loopback address, or `LoopbackTransport` within a process). A
frame is a u32 little-endian length, then an id byte and the payload:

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

`FramedChannel` closes on a frame over `WireProtocol.MaxFrameBytes` (512 MiB) or one it cannot decode. These messages belong
to the plugin: your code talks on [module channels](#send-messages).

<details>
<summary><b>Read more:</b> every message</summary>

Each is a `readonly record struct` implementing `IWireMessage<TSelf>` in `GodotRL.Distributed.Messages`, and codegen writes
the id table (`WireDispatch`, `WireHandler`). `WireProtocol.Version` is 7. `Hello` and `Refused` keep their id and layout
forever, so any two versions can refuse each other.

| Id | Message | From | Carries |
|---|---|---|---|
| 1 | `Hello` | worker | protocol version, build id, token, worker id |
| 2 | `Refused` | either | a `RefuseReason` (Protocol, Build, Token, Signature, Full, Stopping, Other, Sync) and text |
| 3 | `Welcome` | learner | run id, worker seed, copies, every synced value |
| 4 | `Spec` | worker | request number, behavior name, policy signature |
| 5 | `Weights` | learner | behavior handle, version, policy snapshot, statistics |
| 6 | `Fragment` | worker | handle, version, round, agents, whether it is a whole share, steps, statistic deltas, episodes and game metrics, extension blocks |
| 7 | `Heartbeat` | either | phase, steps per second, version, copies |
| 8 | `Synced` | learner | synced key, version, value |
| 9 | `Stop` | learner | a `StopReason` and text |
| 10 | `Module` | either | one module channel frame |
| 11 | `SpecAnswer` | learner | request number, accepted or not, handle, the behavior's `SyncTerms`, or the refusal |
| 12 | `BehaviorEnded` | learner | behavior handle, why it ended; the `Weights` that follow are its last |
| 13 | `StepsRefused` | worker | behavior handle and the problems its trainer found in the game's steps; the learner ends the behavior |

</details>

## Calibration

When a layout number is Auto, the learner asks an `ILayoutSource` (in `GodotRL.Distributed.Layout`) every tick until it
answers. The search behind Auto, `LayoutSearch`, has no clock and no processes, so you can drive it with a model:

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

On the example's model of 8 cores (workers help up to 6, copies up to 4), it measures 8 layouts and picks `7 × 4`, 12 times
as fast as one process.

<details>
<summary><b>Read more:</b> the parts of calibration</summary>

The request is a `LayoutRequest`: a `LayoutKey` (scene, policy signatures, cores, plugin version) and the strictest
`CalibrationBudget` of the behaviors. Its `Origin` (`Fixed`, `Auto`, `Mixed`) shows on a run's **Workers** tab.

The node uses `ChosenLayouts` for numbers set by hand, and `CalibratingLayoutSource`, which answers from the `LayoutCache`
or measures with a `LayoutCalibrator`. `CalibrationSettings` holds cores, `MaxCopiesPerWorker`, `MinGain` (5%), the budget,
fixed numbers and trial timing.

Before measuring many copies, an `ICopyProbe` plays scripted actions, and `IsolationJudge` checks the copies do not reach
each other. In plain C#, pass your own source to `new LearnerRoute(learner, scene, layouts)`, with a `Learner` built
without a layout.

</details>

## Evaluation

`RLEvaluation` fills `RunSetup.Evaluation` with an `EvaluationPlan`: `Every` updates, `Episodes` episodes and a `Cap`
(`MaxEpisodeSteps`, `MaxSeconds`; zero for none). By default the live workers play them, split and merged in id order
(`EvaluationOnWorkers`). A plan's `Runner` makes an `IEvaluationRunner` that plays them another way, and hands each result
to `TrainingSession.OnEvaluated`.

## Namespaces

The C# snippets leave out their `using` lines. These are the plugin types they name:

<!-- namespaces -->
| Type | Namespace |
|---|---|
| `CalibrationOutcome` | `GodotRL.Distributed.Calibration` |
| `CalibrationSettings` | `GodotRL.Distributed.Calibration` |
| `CallbackList` | `GodotRL.Training` |
| `ErrorPolicy` | `GodotRL.Training` |
| `FramedChannel` | `GodotRL.Distributed.Wire` |
| `Hello` | `GodotRL.Distributed.Messages` |
| `IUpdateRoute` | `GodotRL.Training` |
| `IWorkerLauncher` | `GodotRL.Distributed.Launch` |
| `IWorkerProcess` | `GodotRL.Distributed.Launch` |
| `LayoutSearch` | `GodotRL.Distributed.Calibration` |
| `Learner` | `GodotRL.Distributed` |
| `LearnerOptions` | `GodotRL.Distributed` |
| `LearnerRoute` | `GodotRL.Training` |
| `LoopbackLink` | `GodotRL.Distributed.Transports` |
| `ModuleChannel` | `GodotRL.Distributed` |
| `ModuleMessage` | `GodotRL.Distributed` |
| `ModulePlacement` | `GodotRL.Distributed` |
| `ModuleRouter` | `GodotRL.Distributed` |
| `ProcessRole` | `GodotRL.Distributed` |
| `RLAcademyModule` | `GodotRL` |
| `RunSetup` | `GodotRL` |
| `SceneDrive` | `GodotRL.Training` |
| `SeedSequence` | `GodotRL.Seeding` |
| `SessionOptions` | `GodotRL.Training` |
| `SyncCodecs` | `GodotRL.Distributed.Sync` |
| `SyncedKey` | `GodotRL.Distributed.Sync` |
| `SyncedValues` | `GodotRL.Distributed.Sync` |
| `TrainerContext` | `GodotRL.Training` |
| `TrainingCallback` | `GodotRL.Training` |
| `TrainingContext` | `GodotRL.Training` |
| `TrainingLoop` | `GodotRL.Training` |
| `TrainingSession` | `GodotRL.Training` |
| `TrialResult` | `GodotRL.Distributed.Calibration` |
| `UpdateInfo` | `GodotRL.Training` |
| `WireBuffer` | `GodotRL.Distributed.Wire` |
| `WireMessages` | `GodotRL.Distributed.Wire` |
| `WorkerArgs` | `GodotRL.Distributed.Launch` |
| `WorkerClient` | `GodotRL.Distributed` |
| `WorkerExitCode` | `GodotRL.Distributed.Launch` |
| `WorkerLayout` | `GodotRL.Distributed.Layout` |
| `WorkerRoute` | `GodotRL.Training` |
<!-- /namespaces -->

---

**Next:** [Training on more cores](../systems/multi-process.md) ·
[Training loop and modules](../systems/training-loop-and-modules.md) · [Test an extension](../guides/test-an-extension.md)
