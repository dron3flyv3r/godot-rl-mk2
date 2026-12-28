# When it does not learn

Find what you see below, and fix it. Start with a **scene check** (**Train > Check scene**): it plays your scene for a
moment with random actions and finds most mistakes.

**What do you see?**

- [A message with a code in brackets](#a-message-with-a-code-in-brackets)
- [Training does not start](#training-does-not-start)
- [The check warns that a value is out of range](#the-check-warns-that-a-value-is-out-of-range)
- [The reward stays flat](#the-reward-stays-flat)
- [The charts jump, fall or stop rising](#the-charts-jump-fall-or-stop-rising)
- [Training is slow](#training-is-slow)
- [The Runs page shows no run](#the-runs-page-shows-no-run)
- [The C# project does not build](#the-c-project-does-not-build)
- [Godot wants a restart after a build](#godot-wants-a-restart-after-a-build)

## The example

The snippets come from a lane game: a runner moves left or right until it reaches a flag.

```text
Training (RLAcademy)               Default Algorithm: RLPpoConfig
└── Lane (Node2D)
    ├── Flag (Node2D)
    └── Runner (Node2D)
        └── Agent (RLAgent2D)      Max Decisions: 200
```

Each episode puts both at random places:

<!-- snippet: troubleshooting.episode_begin -->
```gdscript
func _on_episode_begin() -> void:
	runner.position.x = rng.randf_range(0.0, lane_length)
	flag.position.x = rng.randf_range(0.0, lane_length)
```
<!-- /snippet -->

## A message with a code in brackets

A message such as `[behavior.no_algorithm]` says where the problem is and what is wrong. Look the code up in
[Diagnostic codes](../reference/diagnostic-codes.md): each has its fix. The code never changes, even when the words do.

[Read a problem](../systems/editor-and-debugging.md#read-a-problem) shows where the messages appear.

<details>
<summary><b>Read more:</b> how codes are grouped</summary>

Codes are grouped by their first word: `agent` codes are about agents, `observation` codes about what they see. A fix that
ends in "(in code that extends GodotRL)" is for extension authors. One that says it points at a bug is not a problem in your
game.

</details>

## Training does not start

The message's code says why:

- `launch.no_academy`: the scene has no `RLAcademy`. Make a [training scene](../systems/academy-and-training.md#make-a-training-scene).
- `academy.needs_dotnet`: open the project in the .NET build of Godot.
- `academy.no_training_agents`: no agent's behavior has **Mode** set to **Train**.
- `behavior.no_algorithm`: set **Default Algorithm** on the academy.

## The check warns that a value is out of range

An observation has a range. The lane game's flag is at most 400 away:

<!-- snippet: troubleshooting.observation_key -->
```gdscript
const SIGHT := 400.0

static var TO_FLAG := RLObservationKey.scalar(&"to_flag", -SIGHT, SIGHT)
```
<!-- /snippet -->

The agent adds how far away the flag is under that key:

<!-- snippet: troubleshooting.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_FLAG, flag.position.x - runner.position.x)
```
<!-- /snippet -->

The lane's length is the agent's **Lane Length**, 400 here:

<!-- snippet: troubleshooting.lane_length -->
```gdscript
@export var lane_length := 400.0
```
<!-- /snippet -->

Set it to 1000 in the Inspector. The check still passes, but warns:

> The observation 'to_flag' went outside its range -400.0..400.0 in 196 of 200 steps (last -491.5499); the policy sees it
> clamped.\
> From: Training/Lane/Runner/Agent · to_flag [observation.out_of_range]\
> Fix: Widen the observation's range where its key is declared, so it holds every value the game makes, or scale the
> value into the range before adding it.

**Clamped** means that a flag 500 away and one 1000 away look the same to the agent. Set `SIGHT` to 1000, or keep the lane
at 400.

> [!NOTE]
> A warning never stops a run, so read the dialog before you click **Train anyway**.

A check may also print `agent.random_without_training` in the Output panel. The check acts at random on purpose, so ignore
it there.

## The reward stays flat

Go through these in order.

### Episodes never end

An **episode** is one attempt. End it when the task succeeds or fails:

<!-- snippet: troubleshooting.reach -->
```gdscript
if absf(flag.position.x - runner.position.x) < REACH:
	add_reward(1.0, FLAG)
	end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

Also set **Max Decisions** on the agent. It is 0 by default, which means no limit: one endless episode, and nothing to chart.
A run warns about it after 100,000 steps without one finished episode (`training.no_episode_ended`).

### The reward is too big, or too rare

Keep the reward of a whole episode roughly between -1 and 1: one reward of 100 drowns every small one. A reward that only
comes at the very end is hard to find by chance, so add a small one for progress:
see [choose your rewards](../systems/rewards.md#choose-your-rewards).

### The agent does not see what it needs

An agent that does not see the flag cannot learn to reach it. Fix every out-of-range warning, then
[play the agent yourself](../systems/editor-and-debugging.md#watch-an-agent-play) and watch what it observes and is paid for.

After a first run, check what it saw while it played. Open the run on the **Runs** page, choose **Tools**, then **Observations**, then **Record…**:

![The Observations tool: what looks wrong in sentences, a table with a row for each value and its spread, and the chosen value's histogram and its line over one episode](images/when-it-does-not-learn-observations.png)

What looks wrong comes first, with what to do about it:

- **Not a number**: NaN or infinite, which spoils everything the network works out. Look for a division by zero.
- **At the end of its range**: often at its lowest or highest. The agent cannot tell values beyond it apart. If the game goes there, give it a wider range.
- **Never changes**: always the same, so it tells the agent nothing. Look for a sensor that points at nothing, or a value you forgot to update.
- **Uses little of its range**: the range is far too wide. That only does harm when the algorithm does not scale its inputs, as SAC does not
  by default. The page knows which it is.
- **Very large**: a value without a range that is far from 0. Give it a range.
- **Same picture**: a camera that always sees the same.

Click a row to see its values in the game's own units. A mistake here is one the scene check cannot see, because it acts at random.

### It decides too often, or too rarely

**Decision Period** is the number of physics ticks between two decisions. Too short, and one decision changes almost
nothing. Too long, and the agent cannot react. Start with 4 and change it in small steps. All agents of one behavior should
use the same (`training.mixed_decision_periods`).

### An episode starts with a reward for nothing

Your reward area moved onto the spot where the body just was. See
[the rewards fix](../systems/rewards.md#an-episode-starts-with-a-reward-for-nothing).

### Nothing is training it

The check names each behavior with its algorithm. A behavior without one stops the run (`behavior.no_algorithm`). An agent
whose behavior is in **Train** mode, outside a training scene, acts at random (`agent.random_without_training`).

### The task is too hard at first

When the agent almost never reaches the reward, [teach it in lessons](teach-in-lessons.md).

## The charts jump, fall or stop rising

Open the run's [charts](../systems/editor-and-debugging.md#read-the-charts). A healthy run has a rising **Episode reward**
and **Success rate**. Then look at these:

- **The reward swings or collapses.** Lower the [learning rate](../systems/algorithms.md#change-the-learning-rate).
- **Policy loss**, **Value loss** or **Gradient norm** jump a lot. Training is unstable: lower the learning rate too.
- **The reward stops early, and Entropy is near its lowest.** The agent settled on a habit:
  [keep it trying new things](../systems/algorithms.md#keep-the-agent-trying-new-things).
- **Explained variance** stays at 0 or below. The agent cannot predict its reward. Check that it observes what the reward
  depends on.

Change one setting at a time, and train more than one [seed](../systems/academy-and-training.md#repeat-a-run) before you
believe the difference.

## Training is slow

The chip next to the **Train** menu shows the steps per second. To raise it:

- Choose **Train > Train headless**: no window.
- Raise the academy's **Time Scale**, up to 100: physics runs that many times faster.
- Raise **Copies** on [RLArenaCopies](../systems/academy-and-training.md#copy-your-game).
- When the check says `multiprocess.suggest_workers`, [use more cores](train-faster.md).
- Keep the scene light: training runs your scripts and physics at every tick.
- With a grid or a camera, the time goes into learning, which that number leaves out: [make pictures
  cheap](train-faster.md#make-pictures-cheap).

## The Runs page shows no run

See [the fix on the editor page](../systems/editor-and-debugging.md#the-runs-page-shows-no-run).

## The C# project does not build

`Duplicate 'GodotRLExtension' attribute` means your `.csproj` lacks these lines inside `<Project>`:

<!-- snippet: install.csproj_core -->
```xml
<ItemGroup>
  <Compile Remove="addons/godot_rl/core/**" />
  <ProjectReference Include="addons/godot_rl/core/GodotRL.Core.csproj" />
</ItemGroup>
```
<!-- /snippet -->

Then press **Build** (the hammer at the top right of the editor). Build again after every update of the plugin: **Train**
uses the C# code as it was last built.

## Godot wants a restart after a build

The Output panel says `Failed to unload assemblies`, and your new code only runs after a restart. Something still holds the
old code: usually a `[Tool]` class of yours that subscribes to a **static .NET event**, such as those of `AppDomain`.

Subscribe through `AssemblyUnload` (namespace `GodotRL.Discovery`), which unsubscribes before the unload:

<!-- snippet: troubleshooting.unload_subscribe -->
```csharp
public static class CrashNotes
{
    static readonly List<string> Notes = [];

    public static void Start() => AssemblyUnload.Subscribe<UnhandledExceptionEventHandler>(OnCrash,
        add: handler => AppDomain.CurrentDomain.UnhandledException += handler,
        remove: handler => AppDomain.CurrentDomain.UnhandledException -= handler);

    static void OnCrash(object sender, UnhandledExceptionEventArgs e) => Notes.Add(e.ExceptionObject.ToString()!);
}
```
<!-- /snippet -->

A running timer or thread holds your code too. Give `AssemblyUnload.Run` what stops it:

<!-- snippet: troubleshooting.unload_run -->
```csharp
public static void StartTimer()
{
    var timer = new Timer(_ => Interlocked.Increment(ref _ticks), null, dueTime: 0, period: 1000);
    AssemblyUnload.Run(timer.Dispose);
}
```
<!-- /snippet -->

Both return an `IDisposable` that cleans up earlier when you dispose it. In a `[Tool]` node, dispose it in `_ExitTree()`,
or the event keeps the node in memory. Events you declare in your own classes are fine.

Restart the editor once after the fix: the open editor still holds the old code.

---

**Next:** [Editor and debugging](../systems/editor-and-debugging.md) ·
[Diagnostic codes](../reference/diagnostic-codes.md) · [Algorithms](../systems/algorithms.md)
