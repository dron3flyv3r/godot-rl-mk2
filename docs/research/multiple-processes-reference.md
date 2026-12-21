# Reference: multiple processes

The pages of the [Multiple processes](07-multiple-processes.md) chapter that a reader looks things up in rather than
follows: a run in plain C# without Godot, the messages on the wire, the layout calibration and the evaluation. The chapter
explains how a run is split and what the words below mean; read it first.

## Run a learner and its workers in plain C#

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

After each step `TrainingLoop.Step` lets the session update when its trainer is ready, and the session asks the update
runner its route made (`IUpdateRoute.CreateUpdateRunner`) whether updates run in this process. A `WorkerRoute` makes a
`RemoteUpdateRunner`, whose `UpdatesLocally` is false, so a worker never updates, however large its share; it ships the
steps instead. A session built with no runner gets a `RemoteUpdateRunner` too when its role joins a learner.

With 2 workers of 2 copies each, `FixedHorizonRollouts(32)` and a budget of 512 steps, the run makes 4 updates of 128
steps in well under a second. Every worker watched the update clock change to 1, 2 and 3, each at the start of the
round collected with that version, and to 4 when the learner stopped it: the end of a run is a version boundary too.
Every worker answered a round trip.

## The wire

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
| 6 | `Fragment` | worker | handle, version, round, agents, steps, statistic deltas, episodes and game metrics, extension blocks |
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

## Calibration

When a layout number is Auto, the learner gets its layout from an `ILayoutSource` (namespace
`GodotRL.Distributed.Layout`). `LearnerRoute` asks it every tick with a `LayoutRequest` (a `LayoutKey` of scene, policy
signatures, cores and plugin version, and the strictest `CalibrationBudget` of the behaviors) until it answers; null
means not known yet. Its `Origin` (`Fixed`, `Auto` or `Mixed`) is what the Workers tab of a run shows. In plain C#, pass a source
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

## Evaluation

`RLEvaluation` fills `RunSetup.Evaluation` with an `EvaluationPlan`: `Every` updates, `Episodes` episodes, and a `Cap`
(an `EvaluationCap` of `MaxEpisodeSteps` and `MaxSeconds`, zero for none). By default the episodes are played where the
scene runs, split over the live workers in id order (`EvaluationOnWorkers`), and merged in id order. A plan's `Runner`
(a factory from an `EvaluationRunnerSetup`, the session and its route, to an `IEvaluationRunner`) plays them another
way. Hand each result to `TrainingSession.OnEvaluated`.

## Next

- [Multiple processes](07-multiple-processes.md): the chapter this page belongs to.
- [Testing extensions](10-testing-extensions.md): test a strategy or a launcher on the real path.
