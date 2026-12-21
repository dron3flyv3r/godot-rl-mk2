# 1. Overview

This chapter shows how GodotRL is put together, from the point of view of someone who adds to it. After it you know
which part of the plugin your code belongs in, how the plugin finds what you add without a list to edit, how the
Inspector workflow and plain C# fit together, and which chapter covers each kind of extension.

You need C# and some reinforcement learning (RL). The guide uses the same words as the
[game developer guide](../gamedev/README.md): an agent decides, a behavior groups agents, the Academy trains, a model is
a trained policy saved as a file. Read its [Getting started](../gamedev/01-getting-started.md) first: the example
below trains the coin chase built there.

## What you'll build

A training callback that stops a run after a fixed number of updates (an update is one round of learning from the steps
collected since the last one). You use it at both levels of the API:

- in plain C#, training a small environment with no scene at all;
- under the Academy, through a module node, training the coin chase from the editor.

The training scene is the coin chase's training scene with one more node:

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)        16 copies of coin_chase.tscn
└── UpdateBudget (UpdateBudgetModule)
```

## The parts of the plugin

The plugin is five parts. Each part uses the parts below it in this table. Where a GDScript part reaches C# above it,
it does so by name, and only when .NET is there.

| Part | Folder in `addons/godot_rl/` | Language | What it holds | In a game without .NET |
|---|---|---|---|---|
| editor | `editor/` | GDScript | the editor plugin: the GodotRL screen, the Agent dock, the Train menu, the Inspector additions | yes |
| training | `training/` | C#, some GDScript | the engine under `RLAcademy`, Academy modules, the curriculum, the launcher scene, the Inspector config resources | no |
| runtime_cs | `runtime_cs/` | C# | the bridge between GDScript agents and C# training, C# sensor bases, the `RL` helpers in C# | no |
| runtime | `runtime/` | GDScript | agents, observations, actions, sensors, reward areas, arena copies, GDScript inference, the `RLAcademy` node | yes |
| core | `core/` | C#, no Godot | tensors and autograd, layers, action heads, algorithms, the training loop, curriculum logic, the model file, C# inference | no |

What may depend on what:

- **The core never uses Godot.** It is its own project (`core/GodotRL.Core.csproj`), so an algorithm, layer or
  callback written against it also runs in a plain .NET test or tool.
- **runtime and editor never need C#.** A game without .NET ships them alone and plays its models in GDScript, on the
  web too. The editor loads C# from `training/` by path, and the `RLAcademy` node reaches its C# engine by name, only
  when .NET is there.
- **GDScript knows C# classes by name only.** The names cross the language border through contract constants, and a
  test checks both sides agree.
- **training and runtime_cs compile into your game's assembly.** The core stays a separate assembly (the `.csproj`
  lines from [Getting started](../gamedev/01-getting-started.md#before-you-start)).

Your extension goes in the lowest part that can hold it: an algorithm, layer, op, value kind or callback in core-only
C#; an Academy module or an Inspector resource in Godot C#; a GDScript kernel, sensor or editor view in GDScript.

## The two API levels

GodotRL has two levels that build the same objects, so you can mix them.

- **Sugar** is what a game developer uses: GDScript agents, nodes and resources set up in the Inspector. The
  **Default Algorithm** of an `RLAcademy` is an `RLPpoConfig` resource; the Academy trains every agent in its scene.
- **Primitives** are the C# core: config records (`PpoConfig`), `TrainingSession`, `TrainingLoop`, trainers,
  callbacks, networks and layers.

The sugar is generated from the primitives or wraps them. `RLPpoConfig` is generated from the `[Hyper]` properties of
the `PpoConfig` record and turns into one with `ToCore`; the Academy runs a `TrainingSession` per behavior, the same
session class a headless run uses. So a primitive you write plugs into a scene, and a resource the Inspector set
drives a headless run.

### 1. Write a callback

A training callback hooks into a session: it overrides only the hooks it needs (`OnTrainingStarted`, `BeforeUpdate`,
`AfterUpdate`, `OnEpisodeEnded`, `OnMetrics`, `OnProgress`, `OnStageChanged`, `OnCheckpoint`, `OnPoll`, `OnExport`,
`OnFinished`). This one ends the run once it has made its updates:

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

`ctx` is the session's `TrainingContext`: it reads the clock, the recent episodes and the policy, records metrics,
turns knobs, and ends the run with `Finish`. The session names the callback that ended it. Every hook is in
[The training loop](05-training-loop.md#4-write-a-callback).

### 2. Train in plain C#

A headless run needs an environment: an `IVectorEnv` steps a batch of environments together and is Godot-free. The
example's `CoinLine` is a one-dimensional coin chase: a player on a line steps left or right until it reaches the coin.

`TrainingLoop.Run` trains with any `ITrainerFactory`, which every algorithm config is. Here the config comes from the
Inspector: the training scene's **Default Algorithm** resource, turned into the core record by `ToCore`:

<!-- snippet: research_overview.headless -->
```csharp
public static TrainResult Train(RLAlgorithmConfig inspectorConfig, int updates)
{
    var diagnostics = new DiagnosticList();
    var config = inspectorConfig.ToCore(diagnostics);
    if (diagnostics.HasErrors) throw new DiagnosticException(diagnostics);
    return TrainingLoop.Run(new CoinLine(Envs), config, totalSteps: null, callbacks: [new UpdateBudget(updates)], seed: Seed);
}
```
<!-- /snippet -->

The run ends after 2 updates of 2048 steps each (the **Steps per Update** of the resource), and its result says
`stopped by UpdateBudget: used its 2 updates`. Only `RLAlgorithmConfig` is a Godot type here: with a `PpoConfig` made
in code instead, the same run needs no Godot at all.

### 3. Add it under the Academy

An Academy module is a node under `RLAcademy` that adds to training through core objects: a callback, a step
transform, an update route, or setup per run. To add the callback to every session the Academy trains, return it from
`CreateCallback`:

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

1. Build the C# project (the **Build** button).
2. Open the coin chase's training scene, select the `RLAcademy` root and add a child node of type
   **UpdateBudgetModule**. `[GlobalClass]` puts it in the Create New Node dialog.
3. In the Inspector, set **Updates** to 2. Leave **Behaviors** empty: the module applies to every behavior.
4. Click **Train**.

The Academy asks each module child for a callback once per session. The session stops after 2 updates with the same
line as the headless run, `stopped by UpdateBudget: used its 2 updates`, where the module's node name is the callback's
name.

`CreateCallback` is `protected internal`. Your game's C# compiles into the same assembly as the plugin's `training/`
folder, so an override in your game keeps both words.

## How GodotRL finds what you add

Nothing in GodotRL keeps a list of its algorithms, layers or views. Each family is found from what exists, so adding
one is adding files.

### The C# catalog

`Catalog<T>` (namespace `GodotRL.Discovery`) holds every descriptor of a kind `T`: `OpKind`, `LayerType`,
`ActionHeadKind`, `AlgorithmKind`, `PartKind`, `ValueKind`, `ParamDistributionKind`, `CodegenEmitter`. It scans every
assembly marked `[assembly: GodotRLExtension]`, once, for:

- `public static readonly` fields of type `T` (an op is a field: `Ops.Tanh`);
- non-abstract classes of type `T` with a parameterless constructor (an action head, a value kind);
- the descriptors a `DescriptorSource<T>` makes from other types (an algorithm class, a `[Layer]` module, an optimizer
  config).

Your game's assembly is already marked: the plugin's `runtime_cs/` folder compiles into it and carries the mark. Code
in a separate class library needs the mark itself. To list what the catalog found:

<!-- snippet: research_overview.catalog -->
```csharp
public string[] AlgorithmIds() => Catalog<AlgorithmKind>.All.Select(kind => kind.Id).ToArray();
```
<!-- /snippet -->

Every descriptor has an `Id`: the one string that goes in files, on the wire and to GDScript. Built-in ids are plain
(`ppo`, `tanh`). Your ids need a dotted owner (`lab.sgd`, `mygame.softsign`) and are lowercase snake case. Built-ins
come first, then the rest by id. A bad or duplicate id is left out and reported in `Catalog<T>.Problems`, not thrown.
Code reaches descriptors through their types (`Catalog<ValueKind>.Of<Vector2Kind>()`, `LayerType.Of(settings)`,
`AlgorithmKind.For(config)`); ids as strings are for files and the wire.

### GDScript families

GDScript families are found through the project's global classes: every non-abstract `class_name` script whose base
chain reaches the family's base. A GDScript kernel (`RLLayerKernel`, `RLRecurrentKernel`, `RLHeadKernel`), a launch
mode (`RLLaunchMode`), a scene-check rule (`RLSceneCheckRule`), a debug message (`RLDebugReport`, `RLDebugCommand`) and
every editor view are one `class_name` script each. Give the script a `class_name` and extend the base; there is
nothing to register.

### The generated GDScript catalog

GDScript cannot read the C# catalog, so codegen writes what it needs into `runtime/generated/rl_catalog.gd`
(`RLCatalog`): the built-in ids of the heads, layer kernels, value kinds and curriculum distributions, the activation
and function lists, and the model format version. It holds built-ins only. A GDScript runtime finds your kernels
through their `class_name`, not through this file.

### Config kinds and slots

An algorithm's settings are a C# record (`PpoConfig : AlgorithmConfig`) whose `[Hyper]` properties give each value its
range, label, help text and group. One reader, `ConfigSchema.Of<T>()`, turns them into the generated Inspector
resource, the checks and the `run.json` form. A slot is a property that holds one of several interchangeable kinds:
`Optimizer` holds an `OptimizerConfig`, and `AdamConfig` is the built-in kind. A new kind of a slot is a record with a
`public static readonly PartTraits Traits` field; every config with that slot offers it.

### Codegen and templates

Some files are generated and committed, and a test fails when one is out of date. For your project,
**Project > Tools > GodotRL: Generate code** writes:

- an Inspector resource (`RL<Name>Config`) for each of your algorithm and slot configs, into
  `godot_rl_generated/configs/`;
- the leaves of each of your leaf templates, beside the template.

A leaf template is one GDScript or C# file that makes a family of near-identical classes, such as the plain, 2D and 3D
sensor bases. Its first lines name the classes (`#leaf RLSensor2D extends Node2D`); the rest is the shared text with
`{{class}}` and `{{base}}` in it. A new kind of generated file is a `CodegenEmitter` subclass.

Run the action again after you change a config's `[Hyper]` properties or a template. Before each run of the project,
the plugin warns when generated files are stale.

### Mirrors and the contract

Some enums and names exist in both languages: a `[GdMirror]` attribute on the C# side names the GDScript script that
repeats them, and a parity test compares both directions. You meet this only when you add something both languages
must spell the same; most extensions never do.

## Add files only

Every seam takes new files. If your extension needs an edit to a file of the plugin, the seam is missing: do not patch
the plugin, report the missing seam so it can be fixed for everyone. One seam is known to be incomplete: a value kind's
GDScript twin is today a class inside `runtime/io/value_kinds.gd`.

## Every seam

The built-in to copy is the smallest one that does the same job.

| To add | Add these files | Found by | Built-in to copy | Chapter |
|---|---|---|---|---|
| an algorithm | a `<X>Config : AlgorithmConfig` record, an `<X> : Algorithm<TConfig, TStore>` with a `static readonly AlgorithmTraits Traits`, its loss terms; then generate code | `AlgorithmSource` | A2C (`core/Algorithms/A2c/`) | [2](02-algorithms.md) |
| an optimizer kind (a slot kind) | a `<X>Config : OptimizerConfig` record with `PartTraits Traits`, its `Optimizer`; then generate code | `PartSource` | `AdamConfig`, `Adam` | [2](02-algorithms.md) |
| a slot family | a direct `PartConfig` base and the slot property on a config | config kinds | `OptimizerConfig` | this table |
| a loss term, store, sampler | a subclass, listed in the algorithm's constructor | your code | `ValueLoss`, `Rollout`, `ShuffleSampler` | [2](02-algorithms.md) |
| a Map or Binary op | a `static readonly OpKind` field (`OpKind.Map`, `OpKind.Binary`) | `Catalog<OpKind>` | `Ops.Tanh` | [3](03-networks-and-layers.md) |
| a differentiable function | an `[Op("owner.id")]` `TensorFunction` | `TensorFunctionSource` | none built in | this table |
| a layer | a settings record and a `[Layer]` module; to export, a static `Kernel` and an `RLLayerKernel` script | `LayerModuleSource` | `LayerNorm` | [3](03-networks-and-layers.md) |
| an action head | an `ActionHeadKind` subclass and an `RLHeadKernel` script with the same id | `Catalog<ActionHeadKind>` | `CategoricalHead` | [3](03-networks-and-layers.md) |
| a value kind | a `ValueKind<T>` subclass (its GDScript twin: see above) | `Catalog<ValueKind>` | `Vector2Kind` | [4](04-observations-and-values.md) |
| a sensor | a node that extends `RLSensor`, `RLSensor2D` or `RLSensor3D` (GDScript or C#) | the sensor protocol, below each agent | `RLRayCastSensor2D` | [4](04-observations-and-values.md) |
| a step or observation transform | a `StepTransform` or `ObservationTransform` subclass, from a module or a config's `Transforms` | your code | `ObservationNormalizer` | this table |
| a training callback | a `TrainingCallback` subclass | the session it is given to | `CsvMetrics` | [5](05-training-loop.md) |
| a stop condition | a `StopCondition` subclass, asked by a `StopWhen`; in a scene, an `RLStopCondition` node (or an `RLStopRule` script on an `RLStopByRule`) | the session; the Academy's children | `RewardReached`, `RLStopAtReward` | [5](05-training-loop.md#stop-conditions) |
| a run section | a callback that is also an `IRunSection`, and an `RLRunSection` script that reads it | the session | `RunProgress`, `RLRunProgress` | [5](05-training-loop.md) |
| a launch mode | an `RLLaunchMode` script | its `class_name` | `RLTrainMode` | [9](09-extending-the-editor.md) |
| an Academy module | an `RLAcademyModule` subclass, as a child node of `RLAcademy` | the Academy's children | `RLCurriculumLearning` | [6](06-curriculum-and-modules.md) |
| a module that runs on workers | an `RLAcademyModule` whose `Placement` is `Scene` or `Everywhere` | the Academy's children, by the process's role | `RLCurriculumLearning` | [7](07-multiple-processes.md) |
| a synced value | a `static readonly SyncedKey<T>` (and an `ISyncCodec<T>` for a kind of your own) | its key, at each version boundary | `RunKeys.Layout` | [7](07-multiple-processes.md) |
| traffic between processes | `static readonly ModuleChannel` keys and handlers on the route's `ModuleRouter` | the channel's name | `EvaluationChannels` | [7](07-multiple-processes.md) |
| a sync strategy | a `SyncStrategy` subclass; an `RLSyncStrategy` leaf for the Inspector | `SyncStrategy.Choose`; the resource's create menu | `SynchronousRollouts`, `RLSyncRollouts` | [7](07-multiple-processes.md) |
| a worker launcher | an `IWorkerLauncher` and its `IWorkerProcess`; an `RLWorkerLauncher` leaf | `LearnerOptions.Launcher`; the resource's create menu | `LocalWorkerLauncher`, `RLLocalWorkerLauncher` | [7](07-multiple-processes.md) |
| a transport | an `ITransport`, `IChannelListener` and `IMessageChannel`; an `RLTransport` leaf | the resource's create menu | `TcpTransport`, `RLTcpTransport` | this table |
| a layout source | an `ILayoutSource`, given to a `LearnerRoute` (plain C# only) | the learner's route | `ChosenLayouts` | [7](multiple-processes-reference.md#calibration) |
| an evaluation runner | an `IEvaluationRunner`, made by an `EvaluationPlan.Runner` | `RunSetup.Evaluation` | `EvaluationOnWorkers` | [7](multiple-processes-reference.md#evaluation) |
| a curriculum distribution | a `ParamDistributionKind` with its param (C#) and an `RLParamValue` script | `Catalog<ParamDistributionKind>` | range | this table |
| a GDScript kernel | an `RLLayerKernel`, `RLRecurrentKernel` or `RLHeadKernel` script whose `id()` is the C# id | its `class_name` | the built-in kernels in `runtime/inference/` | [8](08-models-and-inference.md) |
| an editor page, tab, card, action, dock section, Train menu entry, Inspector section or Tools action | one `class_name` script on the view's base | its `class_name` | `RLRunsPage`, `RLTrainEntry`, `RLGenerateCodeAction` | [9](09-extending-the-editor.md) |
| a scene-check rule | an `RLSceneCheckRule` script (and an `RLCheckAdvice` for its fix text) | its `class_name` | `RLRewardFiniteRule` | [9](09-extending-the-editor.md) |
| a debug message | an `RLDebugReport` or `RLDebugCommand` script with an `id()` | its `class_name` | `RLPauseCommand` | this table |
| a family of leaf classes | a `*.gd.template` or `*.cs.template`; then generate code | `LeafTemplateEmitter` | `runtime/sensors/sensor_leaf.gd.template` | this chapter |
| a kind of generated file | a `CodegenEmitter` subclass | `Catalog<CodegenEmitter>` | `ConfigLeafEmitter` | this chapter |

A row whose chapter is "this table" has no worked example yet: copy the built-in it names.

How to test each of them: [Testing extensions](10-testing-extensions.md).

Not built yet, and so not in this guide: workers that render, workers on other machines, observations whose shape
changes, and module layers that export as plain operations.

## Namespaces

The C# snippets of this guide leave out their `using` lines. A Godot project's `.csproj` has `ImplicitUsings` off, so
each of your files needs its own: `using System;` for `Math` and `ArgumentOutOfRangeException`, and the namespace of each
GodotRL type it names. This table lists every GodotRL type the guide's C# snippets name:

<!-- namespaces -->
| Type | Namespace |
|---|---|
| `A2cConfig` | `GodotRL.Algorithms.A2c` |
| `Act` | `GodotRL.NN.Networks` |
| `ActionBranch` | `GodotRL.Actions` |
| `ActionHeadKind` | `GodotRL.Actions` |
| `ActionKinds` | `GodotRL.Algorithms` |
| `ActionSpec` | `GodotRL.Actions` |
| `AdamConfig` | `GodotRL.Optim` |
| `Algorithm` | `GodotRL.Algorithms` |
| `AlgorithmConfig` | `GodotRL.Config` |
| `AlgorithmKind` | `GodotRL.Discovery` |
| `AlgorithmSetup` | `GodotRL.Algorithms` |
| `AlgorithmTrainer` | `GodotRL.Algorithms` |
| `AlgorithmTraits` | `GodotRL.Algorithms` |
| `AllOf` | `GodotRL.Training.Stopping` |
| `BackwardContext` | `GodotRL.Tensors` |
| `BuiltinHeads` | `GodotRL.Actions` |
| `CalibrationOutcome` | `GodotRL.Distributed.Calibration` |
| `CalibrationSettings` | `GodotRL.Distributed.Calibration` |
| `CallbackList` | `GodotRL.Training` |
| `Catalog` | `GodotRL.Discovery` |
| `CheckpointEvery` | `GodotRL.Training.Callbacks` |
| `ConfigCodes` | `GodotRL.Config` |
| `ConfigSchema` | `GodotRL.Config` |
| `ConstantParam` | `GodotRL.Curriculum` |
| `ContinuousRange` | `GodotRL.Actions` |
| `Conv2D` | `GodotRL.NN.Layers`, `GodotRL.NN.Networks` |
| `CsvMetrics` | `GodotRL.Training.Callbacks` |
| `CurriculumContext` | `GodotRL.Curriculum` |
| `CurriculumDriver` | `GodotRL.Curriculum` |
| `CurriculumSetup` | `GodotRL.Curriculum` |
| `DiagnosticException` | `GodotRL.Diagnostics` |
| `DiagnosticList` | `GodotRL.Diagnostics` |
| `EntropyBonus` | `GodotRL.Algorithms` |
| `EnvMetrics` | `GodotRL.Training` |
| `EpisodeResult` | `GodotRL.Training` |
| `EpisodeSummary` | `GodotRL.Training` |
| `ErrorPolicy` | `GodotRL.Training` |
| `ExperienceStore` | `GodotRL.Data` |
| `FieldDeclaration` | `GodotRL.Fields` |
| `FieldSchema` | `GodotRL.Fields` |
| `FieldSlot` | `GodotRL.Fields` |
| `FinishKind` | `GodotRL.Training` |
| `Flatten` | `GodotRL.NN.Layers`, `GodotRL.NN.Networks` |
| `ForwardContext` | `GodotRL.NN` |
| `FragmentPlan` | `GodotRL.Distributed.Sync` |
| `FramedChannel` | `GodotRL.Distributed.Wire` |
| `GaeAdvantages` | `GodotRL.Algorithms` |
| `GoalMeasure` | `GodotRL.Curriculum` |
| `GraphPolicy` | `GodotRL.Policies` |
| `HeadCaps` | `GodotRL.Actions` |
| `HeadConformance` | `GodotRL.Testing` |
| `HeadMap` | `GodotRL.NN.Networks` |
| `Hello` | `GodotRL.Distributed.Messages` |
| `IInferenceKernel` | `GodotRL.Inference` |
| `IParamController` | `GodotRL.Curriculum` |
| `IParameterSource` | `GodotRL.Curriculum` |
| `IRunSection` | `GodotRL.Training.Session` |
| `ISampler` | `GodotRL.Data` |
| `IStateful` | `GodotRL.State` |
| `ITrainer` | `GodotRL.Training` |
| `IUpdateRoute` | `GodotRL.Training` |
| `IVectorEnv` | `GodotRL.Training` |
| `IWorkerLauncher` | `GodotRL.Distributed.Launch` |
| `IWorkerProcess` | `GodotRL.Distributed.Launch` |
| `Init` | `GodotRL.NN` |
| `InputDomain` | `GodotRL.Testing` |
| `KernelContext` | `GodotRL.Inference` |
| `Key` | `GodotRL.Keys` |
| `Knob` | `GodotRL.Keys` |
| `LayerCategory` | `GodotRL.NN.Layers` |
| `LayerConformance` | `GodotRL.Testing` |
| `LayerExport` | `GodotRL.NN.Layers` |
| `LayerInputs` | `GodotRL.NN.Layers` |
| `LayerModule` | `GodotRL.NN.Layers` |
| `LayerNormSettings` | `GodotRL.NN.Layers` |
| `LayerSettings` | `GodotRL.NN.Layers` |
| `LayerType` | `GodotRL.NN.Layers` |
| `LayoutSearch` | `GodotRL.Distributed.Calibration` |
| `Learner` | `GodotRL.Distributed` |
| `LearnerOptions` | `GodotRL.Distributed` |
| `LearnerRoute` | `GodotRL.Training` |
| `Lesson` | `GodotRL.Curriculum` |
| `LessonGoal` | `GodotRL.Curriculum` |
| `LessonPlan` | `GodotRL.Curriculum` |
| `LessonSource` | `GodotRL.Curriculum` |
| `Linear` | `GodotRL.NN.Layers`, `GodotRL.NN.Networks` |
| `LocalWorkerProcess` | `GodotRL.MultiProcess.Launcher` |
| `LoopbackLink` | `GodotRL.Distributed.Transports` |
| `LossBatch` | `GodotRL.Algorithms` |
| `LossGroup` | `GodotRL.Algorithms` |
| `LossGroupKey` | `GodotRL.Algorithms` |
| `LossTerm` | `GodotRL.Algorithms` |
| `LossValues` | `GodotRL.Algorithms` |
| `Lstm` | `GodotRL.NN.Layers`, `GodotRL.NN.Networks` |
| `Metric` | `GodotRL.Keys` |
| `MetricFormat` | `GodotRL.Keys` |
| `MetricFrame` | `GodotRL.Training` |
| `MetricGroup` | `GodotRL.Keys` |
| `Mlp` | `GodotRL.NN.Networks` |
| `MlpNetwork` | `GodotRL.NN.Networks` |
| `ModelExport` | `GodotRL.Models` |
| `ModelFile` | `GodotRL.Models` |
| `ModuleChannel` | `GodotRL.Distributed` |
| `ModuleMessage` | `GodotRL.Distributed` |
| `ModulePlacement` | `GodotRL.Distributed` |
| `ModuleRouter` | `GodotRL.Distributed` |
| `Network` | `GodotRL.NN.Networks` |
| `NetworkGraph` | `GodotRL.NN.Graphs` |
| `NetworkInputs` | `GodotRL.NN.Networks` |
| `NetworkRenames` | `GodotRL.Models.Renaming` |
| `NetworkTracer` | `GodotRL.NN.Networks` |
| `ObservationKey` | `GodotRL.Observations` |
| `ObservationSpec` | `GodotRL.Observations` |
| `OpArgs` | `GodotRL.Tensors` |
| `OpCase` | `GodotRL.Testing` |
| `OpConformance` | `GodotRL.Testing` |
| `OpKind` | `GodotRL.Tensors` |
| `OpTraits` | `GodotRL.Tensors` |
| `Ops` | `GodotRL.Tensors` |
| `Optimizer` | `GodotRL.Optim` |
| `OptimizerConfig` | `GodotRL.Optim` |
| `OptimizerSlot` | `GodotRL.Optim` |
| `ParamController` | `GodotRL.Curriculum` |
| `ParamDistribution` | `GodotRL.Curriculum` |
| `ParamDraw` | `GodotRL.Curriculum` |
| `ParamSpec` | `GodotRL.NN` |
| `Policy` | `GodotRL.Inference` |
| `PolicyAgent` | `GodotRL.Inference` |
| `PolicyContext` | `GodotRL.Policies` |
| `PolicyDecider` | `GodotRL.Training` |
| `PpoConfig` | `GodotRL.Algorithms.Ppo` |
| `ProcessRole` | `GodotRL.Distributed` |
| `ProgressReading` | `GodotRL.Training` |
| `RLAcademyModule` | `GodotRL` |
| `RLAlgorithmConfig` | `GodotRL` |
| `RLObservationWriter` | `GodotRL` |
| `RLSensor2D` | `GodotRL` |
| `RLSyncStrategy` | `GodotRL` |
| `RLWorkerLauncher` | `GodotRL` |
| `Reduce` | `GodotRL.Keys` |
| `Rename` | `GodotRL.NN.Networks` |
| `RenamedGraph` | `GodotRL.Models.Renaming` |
| `RewardReached` | `GodotRL.Training.Stopping` |
| `Rng` | `GodotRL.Seeding` |
| `Rollout` | `GodotRL.Data` |
| `RunFolder` | `GodotRL.Training.Session` |
| `RunSectionKey` | `GodotRL.Training.Session` |
| `RunSetup` | `GodotRL` |
| `Sac` | `GodotRL.Algorithms.Sac` |
| `SceneDrive` | `GodotRL.Training` |
| `Schedule` | `GodotRL.Config` |
| `SeedSequence` | `GodotRL.Seeding` |
| `Sequential` | `GodotRL.NN`, `GodotRL.NN.Networks` |
| `SessionOptions` | `GodotRL.Training` |
| `Shape` | `GodotRL.Tensors` |
| `ShapeList` | `GodotRL.Tensors` |
| `Sharing` | `GodotRL.NN.Graphs` |
| `Space` | `GodotRL.Fields` |
| `StageRef` | `GodotRL.Curriculum` |
| `StateReader` | `GodotRL.State` |
| `StateWriter` | `GodotRL.State` |
| `Std` | `GodotRL.Keys` |
| `StepColumn` | `GodotRL.Keys` |
| `StepLog` | `GodotRL.Data` |
| `StepOutcome` | `GodotRL.Training` |
| `StopCondition` | `GodotRL.Training.Stopping` |
| `StopWhen` | `GodotRL.Training.Stopping` |
| `StoreSpec` | `GodotRL.Data` |
| `Symbol` | `GodotRL.NN.Tracing` |
| `SymbolModule` | `GodotRL.NN.Networks` |
| `SyncCodecs` | `GodotRL.Distributed.Sync` |
| `SyncKind` | `GodotRL.Distributed.Sync` |
| `SyncRound` | `GodotRL.Distributed.Sync` |
| `SyncStrategy` | `GodotRL.Distributed.Sync` |
| `SyncTerms` | `GodotRL.Distributed.Sync` |
| `SyncedKey` | `GodotRL.Distributed.Sync` |
| `SyncedValues` | `GodotRL.Distributed.Sync` |
| `SynchronousRollouts` | `GodotRL.Distributed.Sync` |
| `Tensor` | `GodotRL.Tensors` |
| `Tolerance` | `GodotRL.Testing` |
| `TracedNetwork` | `GodotRL.NN.Networks` |
| `TrainResult` | `GodotRL.Training` |
| `TrainerContext` | `GodotRL.Training` |
| `TrainingCallback` | `GodotRL.Training` |
| `TrainingContext` | `GodotRL.Training` |
| `TrainingLoop` | `GodotRL.Training` |
| `TrainingSession` | `GodotRL.Training` |
| `TrialResult` | `GodotRL.Distributed.Calibration` |
| `TruncatedSteps` | `GodotRL.Algorithms` |
| `UpdateContext` | `GodotRL.Algorithms` |
| `UpdateInfo` | `GodotRL.Training` |
| `ValueKind` | `GodotRL.Fields` |
| `ValueKindConformance` | `GodotRL.Fields` |
| `ValueLoss` | `GodotRL.Algorithms` |
| `VerifyCases` | `GodotRL.Models` |
| `WireBuffer` | `GodotRL.Distributed.Wire` |
| `WireMessages` | `GodotRL.Distributed.Wire` |
| `WorkerArgs` | `GodotRL.Distributed.Launch` |
| `WorkerClient` | `GodotRL.Distributed` |
| `WorkerCommandLine` | `GodotRL.MultiProcess.Launcher` |
| `WorkerExitCode` | `GodotRL.Distributed.Launch` |
| `WorkerLaunchContext` | `GodotRL.MultiProcess.Launcher` |
| `WorkerLayout` | `GodotRL.Distributed.Layout` |
| `WorkerRoute` | `GodotRL.Training` |
| `[Hyper]` | `GodotRL.Config` |
| `[Layer]` | `GodotRL.NN.Layers` |
| `[Range]` | `GodotRL.Fields` |
<!-- /namespaces -->

## What you see

The headless run and the Academy's run of the training scene both stop after 2 updates, each with the line
`stopped by UpdateBudget: used its 2 updates`. The catalog lists `ppo`, `a2c` and `sac`, with no list of algorithms
anywhere in the plugin.

## Next

- [Algorithms](02-algorithms.md): add an algorithm, starting from A2C.
- [Training loop](05-training-loop.md): sessions, callbacks and headless training in depth.
- [Testing extensions](10-testing-extensions.md): prove an extension works before you use it.
