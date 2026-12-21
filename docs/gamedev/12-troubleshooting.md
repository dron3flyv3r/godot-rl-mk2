# 12. Troubleshooting

When something is wrong, GodotRL tells you in a message that ends with a code in square brackets, such as
`[behavior.no_algorithm]`. This chapter shows where those messages appear and how to act on them. It then helps with
the problems that give no message at all: an agent that trains but does not learn, training that is slow, and a Runs
page that shows no run. The last part lists every code with what it means and how to fix it.

## What you'll build

Nothing new: the examples use a small lane game. A runner stands on a line, a flag stands somewhere else on it, and the
agent moves the runner left or right until it reaches the flag. The training scene is the game itself, under an
**RLAcademy**:

```text
Training (RLAcademy)
└── Lane (Node2D)
    ├── Flag (Node2D)
    └── Runner (Node2D)
        └── Agent (RLAgent2D)
```

## Before you start

You know how to make a training scene and run **Check scene** ([Getting started](01-getting-started.md)).

## Steps

### 1. Find the message

GodotRL reports a problem where you are working when it happens:

- **In the Inspector.** Select an **RLAcademy**, an agent or a behavior. A **Check** box at the top of the Inspector
  lists what is wrong with its settings before anything runs, for example a behavior in **Inference** mode without a
  **Model** (`inspector.no_model`).
- **In the Check scene dialog.** **Train > Check scene** runs the scene for a moment and lists every warning and error
  it found, each with where it comes from and how to fix it.
- **In the Launch failed dialog.** When **Train** cannot start the scene, a dialog says why and how to fix it, for
  example a scene without an Academy (`launch.no_academy`).
- **On the Runs page.** While a run trains, its problems appear in the **Diagnostics** card of the run's **Overview** tab
  on the **GodotRL** tab.
- **In the Output panel.** When you play a scene from the editor, its messages start with `GodotRL:`.

Every message has the same parts: where the problem is (a node path or a file), what went wrong, and the code. The code
never changes, even when the words do, so it is what you search for. The [last part](#every-diagnostic-code) of this
page lists every code with its fix.

Each message has a severity:

- **Error**: something cannot work. A run does not start, a scene check fails, or a model does not play.
- **Warning**: it runs, but probably not as you meant. Training goes on.
- **Info**: a summary line, such as what the scene check counted. Nothing to fix.

### 2. Check the scene before you train

A scene check finds most problems in a few seconds. Run it after every change to the agent or the scene.

An observation is what the agent sees when it decides. In the lane example it is one value: how far the flag is from
the runner. The observation key gives that value a range, and GodotRL scales the range to -1..1 for training:

<!-- snippet: troubleshooting.observation_key -->
```gdscript
const SIGHT := 400.0

static var TO_FLAG := RLObservationKey.scalar(&"to_flag", -SIGHT, SIGHT)
```
<!-- /snippet -->

<!-- snippet: troubleshooting.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_FLAG, flag.position.x - runner.position.x)
```
<!-- /snippet -->

The lane is 400 pixels long, so the distance stays between -400 and 400:

<!-- snippet: troubleshooting.lane_length -->
```gdscript
@export var lane_length := 400.0
```
<!-- /snippet -->

With **Lane Length** at 400, **Check scene** passes with no warning. Now select **Agent** and set **Lane Length** to
1000, and check the scene again. The check still passes, but it warns:

> The observation 'to_flag' went outside its range -400.0..400.0 in 196 of 200 steps (last -491.5499); the
> policy sees it clamped.\
> From: Training/Lane/Runner/Agent · to_flag [observation.out_of_range]\
> Fix: Widen the observation's range where its key is declared, so it holds every value the game makes, or scale the
> value into the range before adding it.

The policy is the part of the agent that picks its actions. Clamped means that every distance past 400 looks the same
to it: a flag 500 pixels away and one 1000 pixels away give the same value. To fix it here, set `SIGHT` to 1000, or keep the lane at 400. Then check the scene again.

A warning never stops a run, so read the dialog before you click **Train anyway**.

The Output panel may show `agent.random_without_training` while a scene check of a training scene runs, even when the
check passes. The check plays the agents at random on purpose, so this warning means nothing there. It matters only
when you play a scene whose behavior is in **Train** mode without an Academy.

### 3. When the agent does not learn

The run gives no error, but the **Episode reward** chart on the **Runs** page stays flat. Go through this list in order.

1. **The episode never ends.** An episode is one attempt, from start to end. It ends when your code calls
   `end_episode()`, or after the agent's **Max Steps** decisions. **Max Steps** is 0 by default, which means no limit:
   an agent that never calls `end_episode()` plays one endless episode and the reward chart has nothing to show. Set
   **Max Steps** on the agent, and end the episode when the task succeeds or fails
   ([Rewards and episodes](05-rewards-and-episodes.md)).
2. **The rewards are too big or too rare.** A reward is a number that says how well things went. Keep the reward of a
   whole episode roughly between -1 and 1: one reward of 100 drowns every small one. A reward only at the very end is
   hard to find by chance: add a small reward for progress, like the reward for every move closer to the coin in
   [Getting started](01-getting-started.md).
3. **The observations leave their range, or miss something.** Run **Check scene** and fix every
   `observation.out_of_range` warning (step 2). Then ask whether the agent sees what it needs: an agent that does not
   see the flag cannot learn to reach it ([Observations and sensors](03-observations-and-sensors.md)).
4. **The decision period does not fit the game.** **Decision Period** is the number of physics ticks between two
   decisions. Too short, and one decision changes almost nothing, so the agent needs many decisions to see any result.
   Too long, and it cannot react in time. Start with 4 (15 decisions a second) and change it in small steps. Every
   agent of one behavior should decide at the same rate (`training.mixed_decision_periods`).
5. **Reward areas pay at the start of an episode.** If your `_on_episode_begin()` moves a reward area onto the spot
   where the body stood a moment ago, Godot can report the body as entering it. Keep new area spots away from the
   body's last position ([Rewards and episodes](05-rewards-and-episodes.md#6-start-the-next-episode)).
6. **The behavior does not train.** The scene check's summary names each behavior with its algorithm. A behavior with
   no algorithm stops the run (`behavior.no_algorithm`); an agent in **Train** mode outside a training session acts at
   random (`agent.random_without_training`).

### 4. When training is slow

A step is what happens between two decisions. The chip next to the **Train** menu and the **Speed** tile of the **Runs** page show how many
steps the run makes per second. To raise it:

- **Train headless.** **Train > Train headless** trains without a window, as fast as the machine allows.
- **Raise Time Scale.** The Academy's **Time Scale** runs physics that many times faster while it trains (up to 100).
- **Add copies.** More copies of the game under an **RLArenaCopies** (its **Copies**) give more experience per tick
  ([Training](06-training.md#copies-of-the-game)).
- **Use more cores.** When **Check scene** shows `multiprocess.suggest_workers`, most of each step is spent in the game
  and cores sit idle: add an **RLMultiProcess** node ([Training on more cores](09-training-on-more-cores.md)).
- **Keep the scene light.** Training runs your game's physics and scripts at every tick: heavy work in
  `_physics_process()` slows it as much as it slows the game.

### 5. When the Runs page shows no run

A run that trains is pinned under **Training now** on the **Runs** page. When the page has no run to show, its text says why:

- **No runs yet.** No run started, or the Runs Folder is empty. **Check scene** never shows here. A scene you play
  with **Run Current Scene** (F6) shows here only when it trains: it has an **RLAcademy** and a behavior in **Train**
  mode. Click **Train** on the page to start the scene to train.
- **Starting the run…** The game process started but has not reported yet. If it stays, the process may have stopped:
  the chip then reports `launch.ended_early`.
- **Training from the editor needs the .NET editor.** Open the project in the .NET build of Godot. Without .NET,
  an Academy trains nothing (`academy.needs_dotnet`).

### 6. When the C# project does not build

Training needs the C# project. If the **Build** button reports `Duplicate 'GodotRLExtension' attribute`, the `.csproj`
lacks the lines that build the training core as a library of its own. Add them as in
[Getting started](01-getting-started.md#before-you-start) and build again. Build again after every update of the
plugin: **Train** uses the C# code as it was last built.

### 7. When Godot asks for a restart after a build

After every build, Godot unloads your old C# code and loads the new code. If something still holds the old code, the
Output panel says `Failed to unload assemblies`, then `Giving up on assembly reloading`, and the new code only runs after
you restart the editor.

The usual cause is an editor tool of your own (a C# class with `[Tool]`) that subscribes to a **static .NET event**, such
as those of `AppDomain`. The event lives as long as the editor, so it holds your code until you unsubscribe. Events you
declare in your own classes are fine.

Subscribe through `AssemblyUnload` (namespace `GodotRL.Discovery`) instead. It unsubscribes right before the unload:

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

Both return an `IDisposable` that does the cleanup earlier when you dispose it. In a `[Tool]` node, keep it and dispose it
in `_ExitTree()`: until then the event keeps the node in memory.

Restart the editor once after you fix such a tool: the open editor still holds the old code.

### 8. Look up a code

Search the list below for the code in square brackets. Codes are grouped by their first part: `agent` codes are about
agents, `observation` codes about what they see, and so on. Some areas, such as `algorithm`, `catalog` or `steps`,
only appear when you write code that extends GodotRL; a fix that says it points at a bug means the problem is not in
your game.

## What you see

- The **Check scene** dialog lists each problem with its code and a **Fix:** line.
- The same fix is in the list below, next to the code.

## Every diagnostic code

<!-- generated: diagnostics -->
[academy](#academy) · [action](#action) · [actions](#actions) · [agent](#agent) · [algorithm](#algorithm) · [behavior](#behavior) · [binding](#binding) · [bridge](#bridge) · [catalog](#catalog) · [checkpoint](#checkpoint) · [codegen](#codegen) · [config](#config) · [contract](#contract) · [curriculum](#curriculum) · [data](#data) · [debug](#debug) · [device](#device) · [evaluation](#evaluation) · [export](#export) · [field](#field) · [inference](#inference) · [inspector](#inspector) · [key](#key) · [knob](#knob) · [launch](#launch) · [layer](#layer) · [metrics](#metrics) · [model](#model) · [multiprocess](#multiprocess) · [network](#network) · [nn](#nn) · [observation](#observation) · [optim](#optim) · [params](#params) · [reward](#reward) · [rl](#rl) · [run](#run) · [scene](#scene) · [scene_check](#scene_check) · [schema](#schema) · [session](#session) · [signature](#signature) · [snapshot](#snapshot) · [state](#state) · [steps](#steps) · [stop](#stop) · [training](#training) · [use_model](#use_model) · [value_kind](#value_kind)

### academy

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `academy.needs_dotnet` | Error | The scene has an RLAcademy, but this Godot build has no .NET, so nothing trains; the agents play as their behaviors say. | Train in the .NET build of Godot with the C# project built (the Build button). A game that only plays a model needs no Academy. |
| `academy.no_training_agents` | Warning | The training scene has run for a moment, but none of its agents has a behavior in Train mode, so nothing trains and the run waits. | Give each agent that should learn a Behavior (New RLBehavior, or a saved behavior file) whose Mode is Train; the message names the agents. Agents that join later still train. |

### action

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `action.unread` | Error | An agent's actions cannot be read in the editor: its script does not compile. | Fix the errors the script editor shows for the agent's script. |

### actions

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `actions.all_masked` | Error | While a model plays, the action mask allows no choice of one action. | Leave at least one choice of each action allowed when you forbid choices. |
| `actions.bad_branch` | Error | An action branch in a model or config is malformed (no kind, no positive size, or a range without numbers). | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `actions.head_kind_mismatch` | Error | An action head is set for a kind of action it does not serve (a choice head on a range action, or the other way round). | Pick an action head made for that kind of action, or leave the head to the default. |
| `actions.head_lacks_caps` | Error | The algorithm needs an action head that can do more than the one picked for an action. | Leave the action head to the default for this algorithm, or pick a head that the algorithm supports. |
| `actions.no_head` | Error | No action head serves one of the actions: the head named is not in this build, or none fits the algorithm. | Use an action kind the algorithm trains, or name a head that exists in this build (a model made with an extension needs that extension). |
| `actions.unresolved` | Error | An action branch has no action head when its layout is built. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |

### agent

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `agent.all_choices_forbidden` | Error | The agent's action mask forbids every choice of one action, so there is nothing left to pick. | Leave at least one choice of each action allowed when you forbid choices. |
| `agent.heuristic_choice_forbidden` | Warning | Your _heuristic() picked a choice the mask forbids; the nearest allowed choice is used instead. | In _heuristic(), pick only choices that are allowed in that moment. |
| `agent.no_model` | Error | The behavior's Mode is Inference, but its Model is empty, so the agent cannot act. | Set the behavior's Model to a trained .rlmodel file (Use Model… on the Runs page does it), or set Mode to Train or Heuristic. |
| `agent.no_observations` | Error | The agent's _collect_observations() wrote no values, so it has nothing to see. | Write observations in the agent's _collect_observations() (obs.add with a key), or add a sensor under the agent. |
| `agent.observation_changed` | Error | The agent wrote a different number of observation values than at its first decision. | Write the same observations at every decision: the same keys, each with the same size, in every branch of your code. |
| `agent.random_without_training` | Warning | An agent's behavior is in Train mode, but no training session runs, so it acts at random. | Train from the Train menu (or play a scene with an RLAcademy), or set the behavior's Mode to Inference or Heuristic to play. |
| `agent.reward_outside_episode` | Warning | A reward came in outside an episode (in _on_episode_begin() or during a reset) and is ignored. | Give rewards between an episode's start and its end only, for example in _on_actions(); end the previous episode before rewarding the next. |
| `agent.shape_differs` | Error | An agent sees a different number of values than the other agents of its behavior. | Agents of one behavior must observe the same values and take the same actions: give the odd agent the same observations, sensors and action set, or its own behavior. |
| `agent.unknown_choice` | Error | forbid(), forbid_if() or is_allowed() got a choice the action does not have; the call does nothing. | Pass a member of the action's own enum, or a number from 0 to one less than its number of choices. |
| `agent.unknown_in_batch` | Error | An agent group handed the training a row for an agent it never claimed; that row is skipped. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `agent.unknown_mode` | Error | A behavior's Mode holds a value that is not Train, Inference or Heuristic. | Open the behavior and pick its Mode again in the Inspector. |

### algorithm

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `algorithm.bad_loss_term` | Error | A loss term returned no value or more than one, or changed during an update. | Return one value from the loss term (call Mean() or Sum()) and change terms between updates (in code that extends GodotRL). |
| `algorithm.duplicate_loss_group` | Error | An algorithm declares a loss group twice. | Declare each loss group once (in code that extends GodotRL). |
| `algorithm.missing_column` | Error | A loss term or block reads a step column no part declares. | Declare the column in the algorithm's setup, or remove the term (in code that extends GodotRL). |
| `algorithm.missing_final_observation` | Error | An ended step reached the trainer without its final observation. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `algorithm.missing_head` | Error | A loss term needs a network head the policy does not have. | Declare the head in the algorithm's traits, or remove the term (in code that extends GodotRL). |
| `algorithm.no_allowed_action` | Error | An action mask allowed no choice of an action during training. | Leave at least one choice of each action allowed when you forbid choices. |
| `algorithm.no_memory` | Error | The algorithm cannot train a network with memory. | Pick an algorithm that supports memory, or a network without memory layers. |
| `algorithm.no_targets` | Error | A critic set made without a target update was asked for its targets. | Make the critic set with a TargetUpdate (in code that extends GodotRL). |
| `algorithm.not_a_critic` | Error | A critic set was given heads that are not critics. | Give the critic set critic heads computed in the critic branch (in code that extends GodotRL). |
| `algorithm.setup_sealed` | Error | An algorithm used its AlgorithmSetup after its constructor. | Use the setup only inside the algorithm's constructor (in code that extends GodotRL). |
| `algorithm.unknown_loss_group` | Error | A loss term adds to a loss group the algorithm does not have. | Add the term to one of the algorithm's loss groups (the algorithm's settings list them). |
| `algorithm.unknown_loss_value` | Error | A loss term reads a loss value no part provides. | Provide the value in the algorithm's setup, or remove the term (in code that extends GodotRL). |
| `algorithm.unsupported_actions` | Error | The algorithm cannot train one kind of the agent's actions (for example choices with an algorithm for ranges only). | Pick an algorithm that trains those actions (PPO and A2C train every kind; SAC trains ranges only), or change the actions. |

### behavior

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `behavior.algorithm_ignored` | Warning | The behavior has an Algorithm set, but Override Algorithm is off, so the Academy's Default Algorithm is used instead. | Turn on the behavior's Override Algorithm to use its own algorithm, or clear its Algorithm. |
| `behavior.duplicate_name` | Error | Two different behavior files in the scene have the same name. | Give each behavior its own Behavior Name (or file name), or let the agents that should share a policy share one behavior file. |
| `behavior.no_algorithm` | Error | A behavior trains, but it has no algorithm: the Academy has no Default Algorithm and the behavior overrides none. | Give the behavior an algorithm (turn on its Override Algorithm and set its Algorithm), or set Default Algorithm on the RLAcademy (New RLPpoConfig). |

### binding

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `binding.branch_count` | Error | The model was trained with a different number of actions than the agent has. | Play a model trained with this agent's actions, or train again after you changed the actions. |
| `binding.branch_kind` | Error | One of the model's actions differs from the agent's action of that name in kind or size (for example a choice with another number of options). | Play a model trained with this agent's actions, or train again after you changed the actions. |
| `binding.missing_branch` | Error | The model has an action the agent does not have (it was renamed or removed). | Play a model trained with this agent's actions, or train again after you changed the actions. |
| `binding.observation_size` | Error | The model reads a different number of observation values than the agent writes. | Play a model trained with this agent's observations, or train again after you changed what the agent observes. |
| `binding.range_rescaled` | Warning | The model was trained with another range for a range action than the agent declares; its values are rescaled to the agent's range. | Train again with the agent's range, or set the range back to the one the model was trained with. |

### bridge

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `bridge.conflicting_metric` | Warning | A metric was recorded with another way to combine or show its values than it already has; the first one wins. | Declare the metric once (a static RLMetric) and record through it. |

### catalog

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `catalog.algorithm_constructor` | Error | An algorithm class has no public constructor taking its config and an AlgorithmSetup. | Add 'public MyAlgorithm(MyConfig config, AlgorithmSetup setup)' (in code that extends GodotRL). |
| `catalog.algorithm_traits` | Error | An algorithm class has no 'static readonly AlgorithmTraits Traits' field. | Add the Traits field (in code that extends GodotRL). |
| `catalog.bad_declaration` | Error | A [Layer] or [Op] attribute sits on a class that cannot be one. | Put [Layer] on a non-abstract LayerModule or RecurrentLayerModule with a (settings, ShapeList inputs) constructor, and [Op] on a non-abstract class (in code that extends GodotRL). |
| `catalog.bad_id` | Error | A descriptor's id is not valid; outside the plugin it needs a dotted owner ('lab.my_layer'). | Give it a lowercase snake_case id, with an owner prefix outside the plugin (in code that extends GodotRL). |
| `catalog.create_failed` | Error | A descriptor could not be created; the message holds the error. | Fix the error in the descriptor's constructor or field (in code that extends GodotRL). |
| `catalog.duplicate_id` | Error | Two descriptors have the same id; both are left out. | Give each its own id (in code that extends GodotRL). |
| `catalog.no_editor_default` | Warning | A layer type has no default for the editor. | Give the layer type an editor default (in code that extends GodotRL). |
| `catalog.part_constructor` | Error | A config part has no public parameterless constructor. | Add one; it gives the part's defaults (in code that extends GodotRL). |
| `catalog.part_traits` | Error | A config part has no 'public static readonly PartTraits Traits' field. | Add the Traits field (in code that extends GodotRL). |
| `catalog.unknown_config` | Error | No algorithm takes the given config type. | Declare an Algorithm<TConfig, TStore> for it in an assembly marked [GodotRLExtension] (in code that extends GodotRL). |
| `catalog.unknown_id` | Error | A file or setting names a kind (layer, head, value kind…) that is not in this build. | Use a kind that exists; one from an extension needs that extension installed. |

### checkpoint

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `checkpoint.format` | Error | A checkpoint file cannot be read (it is damaged, or from another version). | Resume from another checkpoint of the run, or start a new run. |
| `checkpoint.none` | Error | The run has no checkpoint to resume from. | Resume a run that saved a checkpoint, or start a new run with Train. |

### codegen

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `codegen.bad_diagnostic_description` | Warning | The doc lines above a GDScript diagnostic code have a severity line without a fix, or a fix without a severity line. | Write both: '## Error: <what went wrong>' (or Info, Warning) and then '## Fix: <what to change>', right above the const. |
| `codegen.bad_leaf_line` | Error | A leaf template has a '#leaf' line that cannot be read. | Write it as '#leaf <Class> extends <Base> [key=value ...]'. |
| `codegen.bad_shown_when` | Error | A config setting is shown only for a value of another setting the Inspector cannot read that way. | Name a bool or enum setting of the same config in [ShownWhen], with a value of its type. |
| `codegen.diagnostic_described_twice` | Warning | Two declarations of one diagnostic code each carry a description, so they can disagree. | Keep the description on one declaration (the C# one when there is one) and remove it from the others. |
| `codegen.duplicate_gd_kernel` | Error | Two GDScript kernels serve the same id. | Give each kernel its own id, or remove one. |
| `codegen.duplicate_leaf` | Error | Two leaf templates make a class of the same name. | Rename the leaf in one of the templates. |
| `codegen.duplicate_wire_id` | Error | Two protocol messages have the same id, so neither can be told apart on the wire. | Give one of the messages a free id (and raise WireProtocol.Version). |
| `codegen.gd_kernel_without_id` | Warning | A GDScript kernel has no id() returning a literal, so it is not listed. | Add 'func id() -> StringName: return &"<id>"' to the kernel. |
| `codegen.generated` | Info | Generate code wrote the files the message lists. | Nothing to fix. |
| `codegen.layer_class_collision` | Error | Two layer types would get the same GDScript class, because their settings records have the same name. | Rename one of the settings records: the GDScript class is named after it. |
| `codegen.layer_name_collision` | Error | Two layer types, or a layer type and a network class, would get the same network class name. | Rename one of the settings records (the class is named after it, without 'Settings'). |
| `codegen.layer_unsupported` | Error | A layer's settings record cannot be written as a network class constructor. | Make the settings record public, with a public constructor and defaults of a number, bool, enum, string or null. |
| `codegen.leaf_keys_differ` | Error | The variants of a leaf template set different keys. | Give every '#leaf' line of the template the same keys. |
| `codegen.missing_gd_kernel` | Warning | A built-in layer or op has no GDScript kernel, so models using it need .NET. | Add the GDScript kernel, or keep such models to .NET builds. |
| `codegen.name_collision` | Error | Two settings of a config would get the same Inspector name. | Rename one of the settings. |
| `codegen.nested_slot` | Error | A config slot sits inside a part or another slot. | Put slots directly on the config. |
| `codegen.problem` | Warning | Generate code found a problem; the message says what. | Fix what the message names, then run Project > Tools > GodotRL: Generate code again. |
| `codegen.reserved_layer_setting` | Error | A layer setting's GDScript name is a GDScript keyword or a member every layer class has. | Rename the setting. |
| `codegen.schedule_default` | Error | A schedule's default cannot be shown in the Inspector. | Use a constant or a linear schedule from a non-zero start as the default. |
| `codegen.stale` | Warning | GodotRL's generated files are out of date with your C# code. | Run Project > Tools > GodotRL: Generate code. |
| `codegen.template_without_leaves` | Error | A leaf template has no '#leaf' lines. | Start the template with one '#leaf <Class> extends <Base>' line per variant. |
| `codegen.unclosed_doc_section` | Error | A guide page opens a generated section and never closes it. | Put a '<!-- /generated -->' line after the section's '<!-- generated: <id> -->' line. |
| `codegen.undescribed_diagnostic` | Warning | A diagnostic code of the plugin has no description, so the guide cannot say what it means or how to fix it. | Declare it with a description: in C# pass the severity, summary and fix to its DiagnosticCode; in GDScript put '## Error: …' and '## Fix: …' lines above its const (a code reported inline needs a const first). |
| `codegen.unknown_doc_section` | Error | A guide page marks a generated section whose id no DocSection has. | Fix the id in the page's '<!-- generated: <id> -->' line, or add the DocSection that renders it. |
| `codegen.unknown_gd_kernel` | Error | A GDScript kernel serves an id that no built-in C# descriptor has. | Fix the kernel's id, or remove the kernel. |
| `codegen.unknown_placeholder` | Error | A leaf template uses a placeholder no '#leaf' line fills. | Add the key to every '#leaf' line, or remove the placeholder. |
| `codegen.unsupported_layer_setting` | Error | A layer's settings record has a field a GDScript layer class cannot hold, so the layer has no GDScript class. | Give layer settings int, float, bool, string, enum or op (OpKind, RLOpKind in GDScript) fields. |

### config

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `config.bad_hyper_type` | Error | A config property marked [Hyper] has a type the Inspector cannot show. | Use a number, bool, enum, Schedule or config part for [Hyper] properties (in code that extends GodotRL). |
| `config.bad_value` | Error | An algorithm setting has a value it cannot take (empty, not a number, or not one of its options). | Set the setting in the algorithm's Inspector to a valid value. |
| `config.cross_field` | Error | Two algorithm settings do not fit together (for example a buffer smaller than one batch). | Change one of the two settings the message names. |
| `config.deprecated` | Warning | An algorithm setting is deprecated. | Use the setting the message names instead. |
| `config.empty_slot` | Error | An algorithm setting that holds a part (such as the optimizer) is empty. | Pick a kind for it in the Inspector. |
| `config.null_entry` | Error | A list in the algorithm config (transforms or loss terms) has an empty entry. | Fill the entry or remove it. |
| `config.out_of_range` | Error | An algorithm setting is outside its allowed range. | Set it inside the range the message gives. |
| `config.undeclared_property` | Error | A config has a settable property that is neither [Hyper] nor [CodeOnly]. | Mark the property [Hyper] (shown and saved) or [CodeOnly] (in code that extends GodotRL). |
| `config.unknown_key` | Warning | A saved config names a setting the algorithm does not have; it is ignored. | Nothing to fix if you renamed or removed the setting; save the config again to drop it. |
| `config.unknown_kind` | Error | A saved config names a kind (for example an optimizer) that does not exist; the default kind is kept. | Pick the kind again in the Inspector; a kind from an extension needs that extension. |
| `config.unlisted_kind` | Error | A config part's type is in no catalog, so a file cannot name it. | Declare the part in an assembly marked [GodotRLExtension] (in code that extends GodotRL). |

### contract

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `contract.decision_length` | Error | The training sent a different number of action values than the agents take. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |

### curriculum

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `curriculum.bad_goal` | Error | A lesson's goal cannot be used: its window is below 1, its minimum steps negative, its threshold not a number, or it measures a metric it does not name. | Fix the goal of that lesson in the curriculum resource. |
| `curriculum.bad_revisit_share` | Error | The curriculum's revisit share is outside 0 to 0.5. | Set the curriculum's Revisit Share between 0 and 0.5. |
| `curriculum.bad_value` | Error | A lesson's value does not fit its parameter (size, range or choices), or the curriculum resource is missing. | Fix the value in the lesson, or set the curriculum node's curriculum to an RLCurriculum resource. |
| `curriculum.missing_goal` | Error | A lesson other than the last has no goal, so training could never move past it. | Give every lesson but the last a goal. |
| `curriculum.param_set` | Error | The curriculum names no parameter script. | Set the curriculum's Param Set to the script whose fields the lessons set. |
| `curriculum.pin_refused` | Error | A lesson was asked to be played or pinned, but the curriculum has no table for it. | Pick a lesson the curriculum has. |
| `curriculum.resume_changed` | Warning | The run was resumed, but its curriculum changed since it was saved; training goes on from a safe point. | Nothing to fix if you meant to change the curriculum; resume with the old curriculum to continue exactly. |
| `curriculum.table_fields` | Error | The curriculum's values do not fit the parameter script's fields (they were saved for other fields, or a value kind cannot draw a field). | Set the lesson values again for the parameter script's current fields. |
| `curriculum.unknown_field` | Error | A lesson sets a parameter the parameter script does not have. | Remove the value from the lesson, or add the field to the parameter script. |
| `curriculum.unknown_kind` | Error | A lesson value names a kind of value (fixed, range, choice, ramp…) that does not exist. | Pick the value's kind again in the lesson. |
| `curriculum.unset_field` | Error | A parameter has no value in the first lesson and no default to fall back on. | Set the parameter in the curriculum's base values or in the first lesson. |

### data

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `data.few_sequences_per_batch` | Warning | A minibatch holds too few sequences for steady learning with memory. | Use shorter sequences or larger batches in the algorithm settings. |
| `data.normalize_scope` | Error | The observation normalizer was set to a scope that is not supported yet. | Set the normalizer's scope to PerValue. |

### debug

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `debug.bad_message` | Warning | The editor got a message from the game whose data does not fit; usually the game runs another plugin version. | Build the C# project and restart the game, so the game and the editor run the same plugin. |
| `debug.duplicate_message` | Error | Two debug message classes use the same id. | Give each RLDebugMessage its own id. |
| `debug.unknown_message` | Warning | The editor or game got a message no message class answers to; usually the two run different plugin versions. | Build the C# project and restart the game, so the game and the editor run the same plugin. |

### device

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `device.missing_op` | Error | The compute device has no kernel for an operation, and the operation has no fallback. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |

### evaluation

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `evaluation.bad_value` | Error | An RLEvaluation node has a setting that cannot be used (updates between evaluations or episodes below 1, or a negative cap). | Set Every and Episodes on the RLEvaluation node to 1 or more, and the cap to 0 or more. |
| `evaluation.export_failed` | Warning | An evaluation could not freeze the newest weights into a policy of its own, so it played no episodes and gave no progress. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |

### export

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `export.archive_failed` | Error | The archive of a run could not be written. | Check that the target folder exists and can be written, then export again. |
| `export.bad_fragment_weights` | Error | Exported network fragments give weights that do not fit their nodes. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `export.mismatch` | Error | The exported model acts unlike the trained policy when checked. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `export.model_not_saved` | Error | The model file could not be written. | Check that the target folder exists and can be written, then export again. |
| `export.no_gdscript_kernel` | Warning | The model uses an operation the GDScript runtime cannot run, so it plays only in .NET builds, not on the web. | To ship to the web or a build without .NET, train with layers and activations the GDScript runtime supports. |
| `export.not_lowerable` | Error | The policy cannot be exported to a model file. | Use a network built from a network template or graph; other policies do not export yet. |

### field

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `field.bad_data` | Error | A value for a field has the wrong shape (for example text where a number is expected, or the wrong number of numbers). | Give the field a value of its own type, as the field declares it. |
| `field.bad_range` | Error | A field's declared range or choices are unusable (empty, not finite, or both a range and choices). | Give a range with a low below its high, or a list of choices, not both. |
| `field.duplicate_name` | Error | Two fields of one action set, parameter set or record have the same name; the second is left out. | Rename one of the fields. |
| `field.enum_empty` | Error | An enum field's enum has no members to choose from. | Give the enum at least one member. |
| `field.no_fields` | Error | A C# action or parameter type has no public fields. | Add public fields of a supported type to it. |
| `field.out_of_range` | Error | A value is outside its field's range, or is not one of its choices. | Set a value inside the field's declared range, or one of its choices. |
| `field.readonly` | Error | A C# field that training writes is readonly. | Remove 'readonly' from the field. |
| `field.slow_access` | Info | A C# field set is read through reflection, which works but allocates at every decision. | Nothing is wrong; for speed, use a struct of public fields so the fast path is taken. |
| `field.unsupported_type` | Error | A C# field has a type no value kind supports. | Use one of the supported types the message lists. |

### inference

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `inference.bad_weights` | Error | A model file has no weights, or the wrong number of weights, for one of its layers. | Export the model again from its run. |
| `inference.mismatch` | Error | A model's network does not fit its own observations or actions. | Export the model again from its run; if it persists, this points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `inference.no_kernel` | Error | The model uses a layer or operation this runtime cannot run. | Play the model in the .NET build, or train it with layers the GDScript runtime supports (the export warns about them). |

### inspector

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `inspector.agent_without_behavior` | Warning | The agent has no behavior, so it takes no part in training or play. | Set the agent's Behavior (New RLBehavior, or a saved behavior file). |
| `inspector.no_algorithm` | Warning | A behavior trains, but there is no algorithm to train it with. | Set the Academy's Default Algorithm, or turn on the behavior's Override Algorithm and set its Algorithm. |
| `inspector.no_model` | Warning | The behavior's Mode is Inference, but no Model is set. | Set the behavior's Model to a trained .rlmodel file, or set Mode to Train or Heuristic. |
| `inspector.nothing_trains` | Warning | The scene has agents, but none of their behaviors trains. | Set a behavior's Mode to Train, or train in a training scene with RLArenaCopies (it trains a copy of its Play Behavior). |
| `inspector.override_without_algorithm` | Error | The behavior's Override Algorithm is on, but its Algorithm is empty. | Set the behavior's Algorithm (for example New RLPpoConfig), or turn Override Algorithm off. |

### key

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `key.conflicting_declaration` | Error | Two places declare a key (metric, reward source, setting…) with the same name. | Declare each key once and share it. |
| `key.generic_declaration` | Error | A key (a diagnostic code, metric or other key) is declared on a generic type, so the index cannot find it. | Declare it on a non-generic class (for example a static 'Codes' class beside the generic type) and use it from there. |
| `key.invalid_name` | Error | A key's name (a metric, reward source or other key) is not lowercase snake_case segments split by '/'. | Rename it, for example &"coin" or &"game/coins_found". |
| `key.missing_owner` | Warning | A key declared outside the plugin has no owner prefix, so it could clash with the plugin's keys. | Give it an owner, for example 'lab.my_key' (in code that extends GodotRL). |

### knob

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `knob.duplicate` | Error | A training knob is declared twice. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `knob.missing` | Error | A training knob was asked for where none is declared. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `knob.set_during_update` | Error | A training knob was changed during an update. | Change knobs between updates, for example in a module's update callback (in code that extends GodotRL). |

### launch

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `launch.bad_request` | Error | The launch request names no mode; the scene trains instead. | Start training from the Train menu, which writes a full request. |
| `launch.bad_worker_args` | Error | The process was started as a worker, but its worker arguments cannot be read, so it cannot join the learner. | Workers are started by the learner (RLMultiProcess); start training from the Train menu rather than by hand. |
| `launch.duplicate_mode` | Error | Two launch modes use the same id; the second is ignored. | Give each launch mode (RLLaunchMode) its own id. |
| `launch.ended_early` | Error | The training process ended before the run reported its end, usually because the game crashed or was closed. | Read the process output (the Output panel) for the error that stopped it, fix it, and train again. |
| `launch.no_academy` | Error | The scene to train or check has no RLAcademy. | Add an RLAcademy node to the scene. |
| `launch.no_scene` | Error | No scene was named to train or check, or the scene cannot be loaded. | Open the scene to train, or pick one with Training scene in the Train menu. |
| `launch.unknown_mode` | Warning | A launch request names a mode no launch mode answers to. | Start from the Train menu; if an extension adds the mode, check that it is installed. |

### layer

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `layer.bad_input` | Error | A network layer got inputs of a shape it does not take. | Check the network: the layer's input must have the shape it expects (the message says which). |
| `layer.failed` | Error | A network layer could not be built; the message holds the error. | Fix the layer's settings the message names. |
| `layer.unknown_settings` | Error | A network uses layer settings that no installed layer type takes. | Use settings of an installed layer type (a [Layer] class with that settings record). |

### metrics

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `metrics.bad_file` | Error | A run's metrics file cannot be read. | The run folder is damaged or from another version: train again, or remove the run. |

### model

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `model.bad_header` | Error | A model file's header is damaged or does not match its weights. | Export the model again from its run (Use Model… on the Runs page). |
| `model.bad_magic` | Error | The file is not an .rlmodel file. | Pick a model file (.rlmodel) made by GodotRL. |
| `model.decision_period_differs` | Warning | The model was trained deciding at another rate than this agent decides, so it may act poorly. | Set the agent's (or behavior's) Decision Period to the one the model was trained with, or train again. |
| `model.too_new` | Error | The model file was made by a newer GodotRL than this one. | Update the GodotRL plugin, or export the model with this version. |
| `model.too_old` | Error | The model file was made by an older GodotRL whose format this one no longer reads. | Export the model again from its run (Use Model… on the Runs page), or train again. |
| `model.truncated` | Error | The model file is cut short. | Export or copy the model again; the file was not written completely. |
| `model.unreadable` | Error | The model file cannot be read. | Check that the file exists and is a model file, then pick it again. |

### multiprocess

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `multiprocess.bad_fragment` | Error | A worker's steps could not be trained on (they do not fit the learner's trainer), so they were dropped. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `multiprocess.bad_value` | Error | A setting of the RLMultiProcess node is out of range, so the run cannot spread over workers. | Set the number named in the message to a value inside its range. |
| `multiprocess.calibration_failed` | Warning | Calibration could not measure the machine, so Auto uses one worker with one copy. | Read the reason in the message (a trial worker did not start or exited); fix it and recalibrate from the Train menu, or set the layout by hand on the RLMultiProcess node. |
| `multiprocess.copies_leak` | Warning | The game copies of one worker reach each other (copy 0 played differently next to the other copies than alone), so Auto keeps one copy per worker. | Keep each copy to itself: space the copies further apart (RLArenaCopies spacing), give each copy its own physics space (a SubViewport with its own World2D or World3D), and keep game state per copy instead of in static or autoload variables (use RL.rng_for for randomness). Or set Copies Per Worker to Fixed 1. |
| `multiprocess.isolation_inconclusive` | Info | Calibration could not check whether the game copies of one worker reach each other, so it trusted them. | Make the game replay the same from its seed (randomness through RL.rng_for, no wall-clock time in game logic), then recalibrate; or, if the copies may touch, set Copies Per Worker to Fixed 1. |
| `multiprocess.learner_lost` | Error | A worker process lost its learner (it closed, crashed, or went silent), so the worker stops. | Look at the learner's own output for why it stopped; a worker never trains alone. |
| `multiprocess.needs_rendering` | Warning | A sensor in the scene reads rendered pixels, but the RLMultiProcess launcher starts headless workers only, so the run stays in one process. | Set a Launcher that can start rendering workers, or remove the RLMultiProcess node to train this scene in one process. |
| `multiprocess.no_arena_copies` | Warning | Copies per worker is more than 1, but the scene has no RLArenaCopies node for the copies to multiply. | Add an RLArenaCopies node, or set Copies Per Worker to 1. |
| `multiprocess.not_reproducible` | Warning | A synchronous multi-process run lost a worker, so a rerun with the same seed will not give the same model. | Nothing to fix for this run; for a reproducible run, find out why the worker stopped (its output is prefixed "worker n"). |
| `multiprocess.preview_export_failed` | Warning | The learner's preview could not load the newest weights, so its agents keep acting with older ones; training is not affected. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `multiprocess.provider_not_on_workers` | Warning | An Academy module draws episode parameters, but it runs only where training happens, so the workers' episodes draw none. | Override the module's Placement with Everywhere (decide where training happens, draw where the scene runs) or Scene, and publish what it decides as a synced value. |
| `multiprocess.several_behaviors` | Error | The scene trains more than one behavior, and training several behaviors over worker processes is not supported yet, so the run stops. | Remove the RLMultiProcess node (or pick One process in the Train menu's Workers) to train this scene in one process. |
| `multiprocess.suggest_workers` | Info | Most of each step is spent in the game itself (physics and scripts) while this machine has idle cores, so training with more processes could collect steps faster. | Add an RLMultiProcess node under RLAcademy (Create Node). Workers is Auto: the first run measures a few layouts and keeps the fastest. Nothing changes until you add it. |
| `multiprocess.trial_failed` | Info | A calibration trial could not be measured, so calibration skipped its layout and chose among the others. | Read the reason in the message (a trial worker did not start, exited or went quiet); if it keeps happening, fix it and recalibrate from the Train menu, or set the layout by hand on the RLMultiProcess node. |
| `multiprocess.unhandled_module_channel` | Warning | A module message arrived from another process on a channel no module here listens to, so it was dropped. | Usually harmless (the module that listens may run only where training happens, or only where the scene runs); if a module expects it, check that it runs in this process (its Placement). |
| `multiprocess.worker_lost` | Error | A worker process was lost more often than its restarts allow, so it was given up; the run goes on with the others. | Read the worker's own output (prefixed "worker n") for why it stopped; raise RLMultiProcess.restarts if it only fails now and then. |
| `multiprocess.worker_refused` | Error | A worker process was refused by the learner (another protocol or build, a wrong run token, or a behavior whose policy differs), so it does not take part in the run. | Build the project once more so the learner and its workers run the same code and scene; the message says what differs. |

### network

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `network.bad_node` | Error | A network graph names an input or node twice, or reads an observation that does not exist. | Give every node and input its own name, and read only observations the agent writes. |
| `network.data_branch` | Error | A network script used a traced value as a number or a condition. A network is traced once, before training, so there are no values yet. | Branch on the network's settings (its exported fields) only, never on what a layer computes. |
| `network.head_size` | Error | A head of the network gives another number of values per row than the algorithm needs (a policy head: one per action parameter; a value head: one). | Make the layer that gives the head as wide as the message says. |
| `network.layer_called_twice` | Error | A network script called one layer twice in one forward(). Each call of a layer is one node with its own weights, so a layer is called once. | Make a second layer for the second call (weight sharing is not supported). |
| `network.missing_head` | Error | The network has no node for a head the algorithm needs (such as the policy or value). | Give every head the algorithm needs from heads() (RLStd.Heads / Std.Heads name them), or leave heads() out so the plugin adds them. |
| `network.no_action` | Error | A network script read the action in a part of the network that has no action input. | Read the action only where it exists (a Q critic's body); check HasAction first. |
| `network.no_call_stack` | Error | A GDScript network was traced in a build that tracks no script call stacks (a release export), which naming its ops needs. | Turn on debug/settings/gdscript/always_track_call_stacks in the Project Settings of the build that trains, or train from the editor or a debug export. |
| `network.not_a_network` | Error | A behavior's Network field holds a resource that is not a network script. | Pick a script that extends RLNetwork (GDScript) or RLCsNetwork (C#), or leave the field empty for the algorithm's default. |
| `network.not_traced` | Error | A network script used a layer outside forward() or a value from another trace. | Make layers in _build() and use them only inside forward() or heads(). |
| `network.script_error` | Error | A network script stopped on a script error while it was traced, so the network it describes is incomplete. | Fix the script error the message names, at its line. A GDScript number function (abs, clamp, max, exp) cannot take a traced value: call the value's method instead (x.abs(), x.clamp(low, high), x.maximum(y), x.exp()). |
| `network.stale_rename` | Warning | A network script renames a path that the resumed run's saved network does not have. | Remove the rename once no run you resume was saved before it. |
| `network.trace_failed` | Error | A GDScript network script stopped with a script error while it was traced, or answered something that is not a trace. | Read the script error in the Output panel (it names the line), fix the network script, and start again. |

### nn

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `nn.mutable_child` | Warning | A network module keeps a child module in a field that is not readonly. | Make the field readonly (or a get-only property) (in code that extends GodotRL). |
| `nn.params_changed` | Error | A module's parameters changed after its optimizer was made. | Make the optimizer after the module's parts are final (in code that extends GodotRL). |
| `nn.structure_mismatch` | Error | Two modules that should match (for example a network and its copy) have different parts. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |

### observation

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `observation.bad_range` | Error | An observation key's range is empty: its low is not below its high. | Give the observation key a low below its high. |
| `observation.bad_scaled` | Error | A sensor wrote a different number of value names than values. | Write one name per value from the sensor, or none. |
| `observation.bad_tensor_name` | Error | A sensor's tensor name is not lowercase snake_case segments split by '/'. | Rename the tensor, for example 'rays/hit_distance'. |
| `observation.bad_value` | Error | An observation got a value it cannot hold: the wrong number of values for its key, or a type it cannot observe. | Write a value that matches the key: a float for a scalar key, a Vector2 for a vector2 key, and so on, and as many values as the key's size. |
| `observation.key_name` | Error | An observation key's name is not lowercase snake_case segments split by '/'. | Rename the key, for example &"to_coin" or &"enemy/distance". |
| `observation.key_type` | Error | An observation key was made with a value type or range it does not take (for example only one end of a range). | Give both ends of the range or neither, and use a key kind made for the value's type. |
| `observation.not_a_sensor` | Error | A node registered as a sensor has no method to write observations. | Make the node extend RLSensor, RLSensor2D or RLSensor3D, or remove it from the agent's sensors. |
| `observation.not_finite` | Error | An observation is infinite or NaN (not a number). | Guard the computation behind the value: a division by zero or a missing node gives infinity or NaN. |
| `observation.out_of_range` | Warning | An observation went outside the range its key declares; the policy sees it clamped to the range. | Widen the observation's range where its key is declared, so it holds every value the game makes, or scale the value into the range before adding it. |
| `observation.tensor_shape` | Error | A tensor observation key has no dimensions, or a dimension below 1. | Give the tensor key at least one dimension, each at least 1. |
| `observation.tensor_size` | Error | A tensor observation got a different number of values than its key's shape holds. | Write exactly as many values as the key's dimensions multiply to. |
| `observation.undeclared` | Error | An agent writes observations that differ from what it declares: a key written but not declared, declared but not written, of another size or shape, or a sensor that declares nothing. | Declare every key the agent writes: a static RLObservationKey var on the agent or on the sensor, or a sensor's _declare() (Declare() in C#) built from its settings. Write every declared key at every decision. |
| `observation.variable_dims_unsupported` | Error | A tensor observation key has a dimension of variable size, which is not supported yet. | Give every dimension of the tensor key a fixed size. |

### optim

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `optim.device_changed` | Error | A parameter moved to another device after its optimizer was made. | Make the optimizer after moving the model (in code that extends GodotRL). |
| `optim.not_trainable` | Error | An optimizer was given a tensor that does not require gradients. | Pass Module.Parameters() to the optimizer (in code that extends GodotRL). |

### params

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `params.bad_draw` | Error | A curriculum drew a value with the wrong number of values for a parameter; the parameter keeps its declared value. | Check the lesson's value for that parameter: it must match the parameter's type. |

### reward

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `reward.not_finite` | Error | A reward is infinite or NaN (not a number). | Find the reward that gives infinity or NaN (a division by zero, or a value read from a freed node) and guard it. |

### rl

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `rl.auto_named_node` | Warning | A node on an agent's path has a name Godot made up (like @Node2D@3), so its random stream follows its position among its siblings. | Give the node a name of your own in the scene tree, so RL.rng_for() keeps the same stream when the scene changes. |

### run

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `run.duplicate_section` | Warning | Two parts of training describe a run section under the same name; the first is kept. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |

### scene

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `scene.no_agents` | Error | The scene check ran, but no agent took part. | Add agents (a node that extends RLAgent, RLAgent2D or RLAgent3D, with a behavior) to the scene, and check that they are not freed before the check starts. |

### scene_check

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `scene_check.arenas` | Info | The scene check counted the agents and the arenas they sit in. | Nothing to fix: it is a summary line. |
| `scene_check.behavior` | Info | The scene check's summary of one behavior: its algorithm, observations and actions. | Nothing to fix: it is a summary line. |
| `scene_check.curriculum` | Info | The scene check's summary of a behavior's curriculum: its lessons, and that its parameters match the parameter script. | Nothing to fix: it is a summary line. |

### schema

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `schema.ambiguous_member` | Error | The agent has more than one member holding an action set (or parameter set), so it cannot tell which one is meant. | Keep one member of that type on the agent (var act := Actions.new()). |
| `schema.enum_choice_without_enum` | Error | A choice that extends RLEnumChoice does not say which enum it chooses from. | Declare its value with the enum's type, for example 'var value: Move'. |
| `schema.incomplete_handle` | Error | An action object of your own (a class that extends RLActionHandle) does not describe itself fully. | In _rl_describe(), call field.set_discrete(), set_toggle() or set_action_range() with a kind id of RLCatalog.VALUE_KINDS. If you set field.maskable, return one byte per choice from _rl_mask(). |
| `schema.missing_member` | Error | The agent has no member holding its action set (or parameter set). | Declare one, for example 'var act := Actions.new()' where Actions extends RLActionSet. |
| `schema.missing_range` | Error | A float action has no range. | Declare the range with @export_range(low, high), or use an RLRange field. Only a Vector2 or Vector3 has a range of its own, -1 to 1. |
| `schema.unsupported_field` | Error | A field of an action set or parameter script has a type GodotRL cannot use. | Use a supported type: for actions a bool, a script enum, a float with @export_range, a Vector2, a Vector3, or an action object (RLChoice, RLEnumChoice, RLToggle, RLRange, RLRange2, RLRange3); for parameters a bool, int, float, script enum, Vector2 or Vector3. |

### session

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `session.budget_conflict` | Warning | The training session and its trainer were given different step budgets; the session's is used. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `session.export_verify_failed` | Error | The model file exported at the end of training acts unlike the trained policy, so it was not written. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `session.failed` | Error | A training session failed; the message says why. | Read the message and the Output panel of the training process, fix the cause, and train again. |

### signature

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `signature.actions` | Error | The saved policy was trained with other actions than the agents have now. | Resume only with the actions the run was trained with, or start a new run. |
| `signature.format` | Error | The saved policy is in another format version. | Start a new run; a saved policy of another format cannot be resumed. |
| `signature.network` | Error | The saved policy has another network than the behavior has now. | Resume with the network the run was trained with, or start a new run. A field you renamed or a layer you moved loads under its new name when the network lists the rename (_renames() in GDScript, Renames() in C#); the message names the one to add. |
| `signature.observations` | Error | The saved policy was trained with other observations than the agents have now. | Resume only with the observations the run was trained with, or start a new run. |
| `signature.settings` | Error | The saved policy was trained with other settings that change what it computes. | Resume with the settings the run was trained with, or start a new run. |

### snapshot

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `snapshot.format` | Error | A saved policy snapshot cannot be read (not a snapshot, another format, or cut short). | Use a snapshot made by this version of GodotRL, or start a new run. |

### state

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `state.bad_name` | Error | A saved-state name is not lowercase snake_case segments. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `state.duplicate` | Error | A saved-state entry is written or registered twice. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `state.missing` | Error | A checkpoint lacks a value the run needs (a warning when the value is optional and starts fresh). | Resume a checkpoint from the same setup, or start a new run. |
| `state.size_mismatch` | Error | A checkpoint value has another size or type than the run expects. | Resume with the setup the checkpoint was made with, or start a new run. |
| `state.unknown` | Warning | A checkpoint holds a value nothing read. | Nothing to fix if you removed a part of training since the checkpoint was saved. |
| `state.unregistered` | Warning | A part of training holds state that is not in the state tree, so it would not be saved. | Add it to the state tree, or mark the field [NotSaved] (in code that extends GodotRL). |

### steps

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `steps.bad_log` | Error | A saved step log is inconsistent. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `steps.bad_value` | Error | A step holds an outcome that is not continued, terminated or truncated. | This points at a bug in GodotRL or in an extension, not in your game: report it with the full message. |
| `steps.duplicate_column` | Error | A step column is declared twice, or with two widths. | Declare each step column once, as a static field (in code that extends GodotRL). |
| `steps.frozen` | Error | A step column was declared after the trainer froze the step layout. | Declare columns in the algorithm's constructor (in code that extends GodotRL). |
| `steps.layout_mismatch` | Error | Saved steps do not fit the run's step layout (another format or size). | Resume with the setup the checkpoint was made with, or start a new run. |
| `steps.ragged_unsupported` | Error | A step column of variable size was asked for; that is not supported yet. | Use fixed-size columns (in code that extends GodotRL). |
| `steps.unknown_column` | Error | A step column was read that the step layout does not have. | Declare the column before reading it (in code that extends GodotRL). |
| `steps.width_unresolved` | Error | A step column's width is missing or does not match its declared width. | Pass the column's width (at least 1) where it is declared (in code that extends GodotRL). |

### stop

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `stop.bad_value` | Error | A stop condition's value cannot be used: its reward is not a number, or its minutes are not above 0. | Fix the value on the stop condition node in the Inspector. |
| `stop.empty_group` | Error | A group of stop conditions (RLStopWhenAll or RLStopWhenAny) has no stop condition nodes as children. | Add stop condition nodes (RLStopAtReward, RLStopAfterTime…) as children of the group, or remove the group. |
| `stop.member_behaviors_ignored` | Warning | A stop condition inside a group lists behaviors, but only the group's own behaviors count. | Clear the behaviors of the condition inside the group, and set them on the group instead. |
| `stop.no_rule` | Error | An RLStopByRule node has no rule, or its rule is not a script that extends RLStopRule. | Set the node's Rule to a resource whose script extends RLStopRule. |
| `stop.not_a_condition` | Warning | A group of stop conditions has a child that is not a stop condition; the group ignores it, and it does nothing there. | Move the node to be a child of the Academy, or remove it. |

### training

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `training.callback_failed` | Error | A part of training (an Academy module or a callback) threw an error, and the run stopped. | Read the error after the name in the message and fix that part; for your own modules, the script error is in the Output panel. |
| `training.evaluation_refused` | Warning | An evaluation played no episodes, so it gave no progress. | Check that the evaluation's agents reach the end of their episodes (Max Steps, or end_episode() in your code). |
| `training.exclusive_conflict` | Error | Two Academy modules both want to do a job only one may do (for example two curricula for one behavior). | Keep one of the two modules for that behavior. |
| `training.floor_raises_update` | Info | The step floor makes each update bigger than Steps per update: every agent gives an update at least the floor's steps. | Nothing to fix if the larger update is fine. To keep your own number, raise Steps per update, train with fewer agents or copies, or set the algorithm's Step Floor to Off or Fixed. |
| `training.knob_not_offered` | Error | A module asked to steer a training setting the algorithm does not have. | Use the module with an algorithm that offers that setting, or remove the module. |
| `training.mixed_decision_periods` | Warning | The agents of one behavior decide at different rates (Decision Period or repeat actions differ). | Give every agent of a behavior the same Decision Period and repeat setting, or remove their overrides so they use the behavior's. |
| `training.module_failed` | Error | An Academy module (for example a curriculum) could not be set up, so its behavior does not train. | Fix the module's own errors, listed just before this one, then train again. |
| `training.session_not_started` | Error | A behavior's training session could not start (for example its algorithm cannot train the agent's actions), so nothing trains. | Read the reason in the message: pick an algorithm that supports the agent's actions (SAC trains continuous actions only), or fix the setting it names. |
| `training.would_finish` | Info | The scene check found that this training would finish (for example a goal is already met). | Nothing to fix: it tells you what a real run would do. |

### use_model

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `use_model.behavior_not_saved` | Error | Use Model set the model on the behavior, but the behavior file could not be saved. | Check that the behavior file can be written (not read-only), then use the model again. |
| `use_model.behavior_unreadable` | Error | The behavior to give the model to cannot be loaded. | Pick an existing behavior file (.tres) in the Use Model dialog. |
| `use_model.copy_failed` | Error | The model could not be copied into the project. | Check that the target folder exists and can be written, then try again. |

### value_kind

| Code | Severity | What it means | How to fix |
|---|---|---|---|
| `value_kind.ambiguous` | Error | Two value kinds both accept one C# type, so a field of that type is ambiguous. | Remove one of the value kinds, or make one of them accept a narrower type (in code that extends GodotRL). |
<!-- /generated -->

## Next

- [Getting started](01-getting-started.md): build and train a first agent, step by step.
- [Training](06-training.md): the Academy, the algorithm and the training scene in depth.
- [Watching training](08-watching-training.md): the Runs page and its charts.
