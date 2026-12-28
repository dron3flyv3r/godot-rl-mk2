# How GodotRL works

See which part of the plugin your code belongs in, and add to it without editing a single plugin file:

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

**Steps:** [know the parts](#know-the-parts) · [write a callback](#write-a-callback) · [train in plain C#](#train-in-plain-c) · [add it under the Academy](#add-it-under-the-academy) · [how your files are found](#how-your-files-are-found) · [pick your seam](#pick-your-seam) · [namespaces](#namespaces)

## What you'll build

A **callback** that stops a run after a fixed number of updates, used with no scene at all and then under the Academy.
The training scene is the coin chase of [Your first agent](first-agent.md) with one more node:

```text
Training (RLAcademy)
├── Arenas (RLArenaCopies)            copies of coin_chase.tscn
└── UpdateBudget (UpdateBudgetModule)
```

## Know the parts

The plugin is six folders in `addons/godot_rl/`. Each uses only folders below it:

| Folder | Language | Holds | Works without .NET |
|---|---|---|---|
| `editor/` | GDScript | the GodotRL screen, Agent dock, Train menu, Inspector additions | yes |
| `training/` | C#, some GDScript | the engine under `RLAcademy`, modules, curriculum, launcher, Inspector resources | no |
| `presets/` | GDScript | ready-made networks: `RLMlpNetwork`, `RLConvNetwork` | yes |
| `runtime_cs/` | C# | the bridge from GDScript agents to C# training, C# sensor bases, `RL` in C# | no |
| `runtime/` | GDScript | agents, observations, actions, sensors, reward areas, GDScript inference, the `RLAcademy` node | yes |
| `core/` | C#, no Godot | tensors, layers, heads, algorithms, the training loop, model files, C# inference | no |

- **The core never uses Godot.** It is its own project (`core/GodotRL.Core.csproj`), so what you write against it also runs in a plain .NET test.
- **A game without .NET ships `runtime/` and plays its models in GDScript**, on the web too. A game with .NET runs the same
  networks on the core's C# kernels.
- **`training/` and `runtime_cs/` compile into your game's assembly**, next to your code.

Put your extension in the lowest part that can hold it.

<details>
<summary><b>Read more:</b> how GDScript and C# reach each other</summary>

The editor loads C# from `training/` by path, and the `RLAcademy` node reaches its C# engine by name, only when .NET is
there. GDScript knows C# classes by name only: the names are contract constants, and a test checks both sides agree.

Some enums and names exist in both languages. A `[GdMirror]` attribute on the C# side names the GDScript script that repeats
them, and a parity test compares both directions.

</details>

## Write a callback

A callback extends `TrainingCallback` and overrides only the hooks it needs. This one ends the run after its last update:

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

An **update** is one round of learning from the steps collected since the last one. `ctx` is the session's
`TrainingContext`. See [the training loop](../systems/training-loop-and-modules.md#end-a-run) for every hook.

## Train in plain C#

`TrainingLoop.Run` needs no scene. Here the settings come from the Inspector's **Default Algorithm** resource:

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

`Envs` is 16 (copies stepped at once) and `Seed` is 1. `CoinLine` is a coin chase on a line, written as an [`IVectorEnv`](../systems/training-loop-and-modules.md#train-without-godot).
The run stops after 2 updates of 2048 steps each (the resource's **Steps Per Update**), with
`stopped by UpdateBudget: used its 2 updates`.

<details>
<summary>The whole environment: <code>CoinLine</code></summary>

<!-- snippet: research_overview.coin_line -->
```csharp
/// <summary>
/// A batch of one-dimensional coin chases, Godot-free: a player and a coin on a line from -1 to 1. The player steps
/// left or right; reaching the coin pays 1 and ends the episode, every step costs a little, and an episode that takes
/// too long is cut off.
/// </summary>
public sealed class CoinLine(int count) : IVectorEnv
{
    public const float StepSize = 0.1f;
    public const float PickupDistance = 0.05f;
    public const float CoinReward = 1f;
    public const float StepCost = 0.01f;
    public const int MaxSteps = 40;

    readonly float[] _player = new float[count];
    readonly float[] _coin = new float[count];
    readonly int[] _steps = new int[count];
    Rng _rng = new(0);

    public int Count => count;
    public ObservationSpec Observation { get; } = ObservationSpec.Vector(1, ["to_coin"]);
    public ActionSpec Actions { get; } = new(ActionBranch.Discrete("move", 2, ["left", "right"]));

    public void Reset(long seed, Span<float> observations)
    {
        _rng = new Rng((ulong)seed);
        for (int i = 0; i < count; i++) Begin(i, observations);
    }

    public void Step(ReadOnlySpan<float> actions, Span<float> observations, Span<float> rewards,
                     Span<StepOutcome> outcomes, Span<float> finalObservations)
    {
        for (int i = 0; i < count; i++)
        {
            float direction = actions[i] >= 0.5f ? 1f : -1f;
            _player[i] = Math.Clamp(_player[i] + direction * StepSize, -1f, 1f);
            _steps[i]++;
            bool found = MathF.Abs(_coin[i] - _player[i]) <= PickupDistance;
            rewards[i] = (found ? CoinReward : 0f) - StepCost;
            outcomes[i] = found ? StepOutcome.Terminated : _steps[i] >= MaxSteps ? StepOutcome.Truncated : StepOutcome.Continued;
            Observe(i, observations);
            if (outcomes[i] == StepOutcome.Continued) continue;
            finalObservations[i] = observations[i];
            Begin(i, observations);
        }
    }

    void Begin(int i, Span<float> observations)
    {
        _player[i] = _rng.NextFloat() * 2f - 1f;
        do _coin[i] = _rng.NextFloat() * 2f - 1f;
        while (MathF.Abs(_coin[i] - _player[i]) <= 2f * StepSize);
        _steps[i] = 0;
        Observe(i, observations);
    }

    void Observe(int i, Span<float> observations) => observations[i] = (_coin[i] - _player[i]) / 2f;
}
```
<!-- /snippet -->

</details>

GodotRL has **two API levels** that build the same objects. The nodes and resources you set in the Inspector are generated
from, or wrap, the C# core underneath: `RLPpoConfig` turns into the `PpoConfig` record with `ToCore`. So a part you write
plugs into a scene, and a resource drives a run without one.

## Add it under the Academy

A **module** is a node under `RLAcademy`. The module at the top of this page hands the Academy your callback:

1. Build the C# project.
2. Open the training scene, add an **UpdateBudgetModule** node under the `RLAcademy` and rename it `UpdateBudget`. The run
   names a module by its node name.
3. Set **Updates** to 2 and click **Train**.

In your game, override a module's methods as `protected internal`, not `protected`: your code compiles into the same
assembly as `training/`.

The run stops with the same line as before. The Academy asks each module for one callback per behavior. More in
[Write an Academy module](write-a-module.md).

## How your files are found

Nothing keeps a list of algorithms, layers or views. You add files:

<!-- snippet: research_overview.catalog -->
```csharp
public string[] AlgorithmIds() => Catalog<AlgorithmKind>.All.Select(kind => kind.Id).ToArray();
```
<!-- /snippet -->

`Catalog<T>` (in `GodotRL.Discovery`) holds every **descriptor** of one kind: the object that describes one op, layer,
algorithm and so on. This lists `ppo`, `a2c` and `sac`, and yours.

Its `Id` is the one string that goes in files, on the wire and to GDScript. Built-in ids are plain (`tanh`). Yours are
lowercase snake case with an owner and a dot (`guide.softsign`). In code, reach a descriptor by its type:
`LayerType.Of(settings)`, `AlgorithmKind.For(config)`.

> [!NOTE]
> A bad or duplicate id is not thrown. The part is left out and reported in `Catalog<T>.Problems`.

GDScript parts are found by their `class_name`: every script that extends the family's base. There is nothing to register.

<details>
<summary><b>Read more:</b> what the C# catalog scans</summary>

It scans every assembly marked `[assembly: GodotRLExtension]`, once, for `public static readonly` fields of the kind, for
non-abstract classes with a parameterless constructor, and for what a `DescriptorSource<T>` makes from other types (an
algorithm class, a `[Layer]` module, an optimizer config). Built-ins come first, then the rest by id.

Your game's assembly counts as marked, because `runtime_cs/` compiles into it. A separate class library needs the mark.

</details>

<details>
<summary><b>Read more:</b> what GDScript gets instead of the catalog</summary>

GDScript cannot read the C# catalog. Codegen writes `runtime/generated/rl_catalog.gd` (`RLCatalog`) with what it needs about
the **built-ins**: ids of heads, layer kernels, value kinds and curriculum distributions, the function lists and the model
format version. Your own GDScript kernels are found by `class_name`, not through this file.

</details>

<details>
<summary><b>Read more:</b> settings of an algorithm and slots</summary>

An algorithm's settings are a record (`PpoConfig : AlgorithmConfig`). Each `[Hyper]` property gives a value its range, label,
help text and group, and `ConfigSchema.Of<T>()` turns them into the Inspector resource, the checks and the `run.json` form.

A **slot** is a property that holds one of several kinds: `Optimizer` holds an `OptimizerConfig`, and `AdamConfig` is the
built-in one. A new kind is a record with a `public static readonly PartTraits Traits` field. Every config with that slot
offers it.

</details>

<details>
<summary><b>Read more:</b> generated files and templates</summary>

**Project > Tools > GodotRL: Generate code** writes, for your project, an `RL<Name>Config` resource for each of your
algorithm and slot configs (into `godot_rl_generated/configs/`) and the classes of your leaf templates (beside each).

A **leaf template** is one `*.gd.template` or `*.cs.template` that makes a family of near-identical classes, such as the
plain, 2D and 3D sensor bases. Its first lines name the classes (`#leaf RLSensor2D extends Node2D`). The rest is the shared
text, with `{{class}}` and `{{base}}` in it. A new kind of generated file is a `CodegenEmitter` subclass.

Run the action again after you change a `[Hyper]` property or a template. The plugin warns before a run when files are stale.

</details>

## Pick your seam

A **seam** is a place made for adding. Each takes new files only. Copy the built-in named last in each line.

> [!NOTE]
> If your extension needs an edit to a plugin file, a seam is missing: report it instead of patching. One is known: a
> value kind's GDScript twin is still a class inside `runtime/io/value_kinds.gd`.

**Learning** ([Write an algorithm](write-an-algorithm.md)):

- An algorithm: an `AlgorithmConfig` record and an `Algorithm<TConfig, TStore>` with `static readonly AlgorithmTraits Traits`, then generate code. `A2c`.
- An optimizer: an `OptimizerConfig` record with `PartTraits Traits` and its `Optimizer`, then generate code. `AdamConfig`.
- A new slot: a direct `PartConfig` base and the property on a config. `OptimizerConfig`.
- A loss term, store or sampler: a subclass, listed in the algorithm's constructor. `ValueLoss`, `Rollout`, `ShuffleSampler`.
- A step or observation change: a `StepTransform` or `ObservationTransform`, from a module or a config's `Transforms`. `ObservationNormalizer`.

**Networks and values** ([Write a layer](write-a-layer.md), [Write a value kind](write-a-value-kind.md)):

- An elementwise or binary op: a `static readonly OpKind` field, made with `OpKind.Map` or `OpKind.Binary`. `Ops.Tanh`.
- A differentiable function: an `[Op("owner.id")]` `TensorFunction`. No built-in one.
- A layer: a settings record and a `[Layer]` module; to export it, a static `Kernel` and an `RLLayerKernel` script. `LayerNorm`.
- An action head: an `ActionHeadKind` and an `RLHeadKernel` script with the same id. `CategoricalHead`.
- A GDScript kernel: an `RLLayerKernel`, `RLRecurrentKernel` or `RLHeadKernel` whose `id()` is the C# id. See [kernels](../systems/behaviors-and-models.md#write-a-layer-kernel).
- A value kind: a `ValueKind<T>`. `Vector2Kind`.
- [A sensor](../systems/sensors.md#write-your-own-sensor): a node that extends `RLSensor`, `RLSensor2D` or `RLSensor3D`. `RLRayCastSensor2D`.

**A training run** ([Training loop and modules](../systems/training-loop-and-modules.md), [Write an Academy module](write-a-module.md)):

- A callback: a `TrainingCallback`. `CsvMetrics`.
- A stop condition: a `StopCondition`; in a scene an `RLStopCondition` node, or an `RLStopRule` script on an `RLStopByRule`. `RewardReached`, `RLStopAtReward`.
- A run section: a callback that is an `IRunSection`, and an `RLRunSection` that reads it. `RunProgress`, `RLRunProgress`.
- An Academy module: an `RLAcademyModule` node under the `RLAcademy`. `RLCurriculumLearning`.
- A [launch mode](../systems/training-loop-and-modules.md#add-a-launch-mode): an `RLLaunchMode` script. `RLTrainMode`.
- A curriculum distribution: a `ParamDistributionKind` with its param in C#, and an `RLParamValue` script. See [curriculum](../systems/curriculum.md#draw-values-your-own-way).

**Several processes** ([multi-process](../systems/multi-process.md), [reference](../reference/multiple-processes.md)):

- A module on workers: a module whose `Placement` is `Scene` or `Everywhere`. `RLCurriculumLearning`.
- A synced value: a `static readonly SyncedKey<T>`, and an `ISyncCodec<T>` for a type of your own. `RunKeys.Layout`.
- Messages: `static readonly ModuleChannel` keys and handlers on the route's `ModuleRouter`. `EvaluationChannels`.
- A sync strategy: a `SyncStrategy`, and an `RLSyncStrategy` resource. `SynchronousRollouts`, `RLSyncRollouts`.
- A worker launcher: an `IWorkerLauncher` with its `IWorkerProcess`, and an `RLWorkerLauncher` resource. `LocalWorkerLauncher`.
- A transport: an `ITransport`, `IChannelListener` and `IMessageChannel`, and an `RLTransport` resource. `TcpTransport`.
- A layout source (plain C# only): an `ILayoutSource`, given to a `LearnerRoute`. `ChosenLayouts`.
- An evaluation runner: an `IEvaluationRunner`, made by an `EvaluationPlan.Runner`. `EvaluationOnWorkers`.

**The editor** ([Extend the editor](extend-the-editor.md)):

- A page, tab, card, button, dock section, Train menu entry, Inspector section or Tools command: one `class_name` script on the view's base. `RLRunsPage`, `RLTrainEntry`.
- A scene-check rule: an `RLSceneCheckRule`, and an `RLCheckAdvice` for its fix text. `RLRewardFiniteRule`.
- A debug message: an `RLDebugReport` or `RLDebugCommand` script with an `id()`. `RLPauseCommand`.

**Generated code**: a leaf template (`sensor_leaf.gd.template`, `LeafTemplateEmitter`) or a `CodegenEmitter` (`ConfigLeafEmitter`).

Test what you add: [Test an extension](test-an-extension.md).

Not built yet: workers that render, workers on other machines, observations whose shape changes, and module layers that
export as plain operations.

## Namespaces

The C# snippets leave out their `using` lines. A Godot `.csproj` has `ImplicitUsings` off, so each file needs its own:
`using System;` for `Math` and the exceptions, and the namespace of each GodotRL type it names. These are the types named
in the guides' snippets:

<!-- namespaces -->
| Type | Namespace |
|---|---|
| `A2cConfig` | `GodotRL.Algorithms.A2c` |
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
| `AssemblyUnload` | `GodotRL.Discovery` |
| `AttributionMethod` | `GodotRL.Tools` |
| `AttributionRequest` | `GodotRL.Tools` |
| `Availability` | `GodotRL.Tools` |
| `BackwardContext` | `GodotRL.Tensors` |
| `Bars` | `GodotRL.Tools` |
| `BuiltinHeads` | `GodotRL.Actions` |
| `Card` | `GodotRL.Tools` |
| `Catalog` | `GodotRL.Discovery` |
| `ChoiceOptionKind` | `GodotRL.Tools` |
| `Choices` | `GodotRL.Tools` |
| `ColorScale` | `GodotRL.Tools` |
| `Column` | `GodotRL.Tools` |
| `ConfigCodes` | `GodotRL.Config` |
| `ConfigSchema` | `GodotRL.Config` |
| `ConstantParam` | `GodotRL.Curriculum` |
| `ContinuousRange` | `GodotRL.Actions` |
| `CurriculumContext` | `GodotRL.Curriculum` |
| `CurriculumDriver` | `GodotRL.Curriculum` |
| `CurriculumSetup` | `GodotRL.Curriculum` |
| `DiagnosticException` | `GodotRL.Diagnostics` |
| `DiagnosticList` | `GodotRL.Diagnostics` |
| `EntropyBonus` | `GodotRL.Algorithms` |
| `EpisodeResult` | `GodotRL.Training` |
| `ExperienceStore` | `GodotRL.Data` |
| `Explain` | `GodotRL.Tools` |
| `FieldDeclaration` | `GodotRL.Fields` |
| `FieldSchema` | `GodotRL.Fields` |
| `FieldSlot` | `GodotRL.Fields` |
| `FinishKind` | `GodotRL.Training` |
| `ForwardContext` | `GodotRL.NN` |
| `GaeAdvantages` | `GodotRL.Algorithms` |
| `HeadCaps` | `GodotRL.Actions` |
| `HeadConformance` | `GodotRL.Testing` |
| `IInferenceKernel` | `GodotRL.Inference` |
| `IParamController` | `GodotRL.Curriculum` |
| `IParameterSource` | `GodotRL.Curriculum` |
| `IRunSection` | `GodotRL.Training.Session` |
| `ISampler` | `GodotRL.Data` |
| `IStateful` | `GodotRL.State` |
| `ITrainer` | `GodotRL.Training` |
| `IVectorEnv` | `GodotRL.Training` |
| `Init` | `GodotRL.NN` |
| `InputDomain` | `GodotRL.Testing` |
| `Inspect` | `GodotRL.Tools` |
| `KernelContext` | `GodotRL.Inference` |
| `Knob` | `GodotRL.Keys` |
| `LayerCategory` | `GodotRL.NN.Layers` |
| `LayerConformance` | `GodotRL.Testing` |
| `LayerExport` | `GodotRL.NN.Layers` |
| `LayerInputs` | `GodotRL.NN.Layers` |
| `LayerModule` | `GodotRL.NN.Layers` |
| `LayerRef` | `GodotRL.Tools` |
| `LayerSettings` | `GodotRL.NN.Layers` |
| `LayerType` | `GodotRL.NN.Layers` |
| `LearningMode` | `GodotRL.Data` |
| `LineChart` | `GodotRL.Tools` |
| `Linear` | `GodotRL.NN.Networks` |
| `LossBatch` | `GodotRL.Algorithms` |
| `LossGroup` | `GodotRL.Algorithms` |
| `LossGroupKey` | `GodotRL.Algorithms` |
| `LossTerm` | `GodotRL.Algorithms` |
| `LossValues` | `GodotRL.Algorithms` |
| `MeanPlayMeasure` | `GodotRL.Tools.BuiltIn` |
| `Metric` | `GodotRL.Keys` |
| `MetricFormat` | `GodotRL.Keys` |
| `MetricGroup` | `GodotRL.Keys` |
| `Mlp` | `GodotRL.NN.Networks` |
| `MlpNetwork` | `GodotRL.NN.Networks` |
| `ModelNetwork` | `GodotRL.Tools` |
| `Network` | `GodotRL.NN.Networks` |
| `NetworkInputs` | `GodotRL.NN.Networks` |
| `ObservationCheck` | `GodotRL.Tools.BuiltIn` |
| `ObservationKey` | `GodotRL.Observations` |
| `ObservationLevel` | `GodotRL.Tools.BuiltIn` |
| `ObservationSpec` | `GodotRL.Observations` |
| `ObservedNumber` | `GodotRL.Tools.BuiltIn` |
| `OpArgs` | `GodotRL.Tensors` |
| `OpCase` | `GodotRL.Testing` |
| `OpConformance` | `GodotRL.Testing` |
| `OpKind` | `GodotRL.Tensors` |
| `OpTraits` | `GodotRL.Tensors` |
| `Ops` | `GodotRL.Tensors` |
| `Optimizer` | `GodotRL.Optim` |
| `OptimizerConfig` | `GodotRL.Optim` |
| `OptimizerSlot` | `GodotRL.Optim` |
| `OptionForm` | `GodotRL.Tools` |
| `OptionLook` | `GodotRL.Tools` |
| `OutputFolder` | `GodotRL.Tools` |
| `ParamController` | `GodotRL.Curriculum` |
| `ParamDraw` | `GodotRL.Curriculum` |
| `ParamSpec` | `GodotRL.NN` |
| `Picture` | `GodotRL.Tools` |
| `PictureItem` | `GodotRL.Tools` |
| `PictureStrip` | `GodotRL.Tools` |
| `PlayedEpisodes` | `GodotRL.Tools.BuiltIn` |
| `Policy` | `GodotRL.Inference` |
| `PolicyAgent` | `GodotRL.Inference` |
| `PolicyDecider` | `GodotRL.Training` |
| `PpoConfig` | `GodotRL.Algorithms.Ppo` |
| `ProgressReading` | `GodotRL.Training` |
| `RLAcademyModule` | `GodotRL` |
| `RLAlgorithmConfig` | `GodotRL` |
| `RLCsNetwork` | `GodotRL` |
| `RLObservationWriter` | `GodotRL` |
| `RLResultView` | `GodotRL.Tools` |
| `RLSensor2D` | `GodotRL` |
| `RLTool` | `GodotRL.Tools` |
| `RLToolKind` | `GodotRL.Tools` |
| `RecordedEpisode` | `GodotRL.Tools` |
| `Recording` | `GodotRL.Tools` |
| `Reduce` | `GodotRL.Keys` |
| `Result` | `GodotRL.Tools` |
| `ResultSlot` | `GodotRL.Tools` |
| `Rng` | `GodotRL.Seeding` |
| `Rollout` | `GodotRL.Data` |
| `RunFolder` | `GodotRL.Training.Session` |
| `RunSectionKey` | `GodotRL.Training.Session` |
| `RunSetup` | `GodotRL` |
| `Schedule` | `GodotRL.Config` |
| `SeedSequence` | `GodotRL.Seeding` |
| `SessionOptions` | `GodotRL.Training` |
| `Shape` | `GodotRL.Tensors` |
| `ShapeList` | `GodotRL.Tensors` |
| `Space` | `GodotRL.Fields` |
| `StageRef` | `GodotRL.Curriculum` |
| `StateReader` | `GodotRL.State` |
| `StateWriter` | `GodotRL.State` |
| `Std` | `GodotRL.Keys` |
| `StepColumn` | `GodotRL.Keys` |
| `StepLog` | `GodotRL.Data` |
| `StepOutcome` | `GodotRL.Training` |
| `StepTable` | `GodotRL.Data` |
| `StorageStatus` | `GodotRL.Data` |
| `StoreSpec` | `GodotRL.Data` |
| `Symbol` | `GodotRL.NN.Tracing` |
| `Table` | `GodotRL.Tools` |
| `Tensor` | `GodotRL.Tensors` |
| `Text` | `GodotRL.Tools` |
| `Tolerance` | `GodotRL.Testing` |
| `ToolCandidate` | `GodotRL.Tools` |
| `ToolGroup` | `GodotRL.Tools` |
| `ToolLoadContext` | `GodotRL.Tools` |
| `ToolOptionContext` | `GodotRL.Tools` |
| `ToolPage` | `GodotRL.Tools` |
| `ToolRun` | `GodotRL.Tools` |
| `ToolSession` | `GodotRL.Tools` |
| `ToolSubject` | `GodotRL.Tools` |
| `TrainResult` | `GodotRL.Training` |
| `TrainerContext` | `GodotRL.Training` |
| `TrainingCallback` | `GodotRL.Training` |
| `TrainingContext` | `GodotRL.Training` |
| `TrainingLoop` | `GodotRL.Training` |
| `TrainingRun` | `GodotRL.Tools` |
| `TruncatedSteps` | `GodotRL.Algorithms` |
| `UpdateContext` | `GodotRL.Algorithms` |
| `UpdateInfo` | `GodotRL.Training` |
| `ValueKind` | `GodotRL.Fields` |
| `ValueKindConformance` | `GodotRL.Fields` |
| `ValueLoss` | `GodotRL.Algorithms` |
| `[Hyper]` | `GodotRL.Config` |
| `[Input]` | `GodotRL.Tools` |
| `[Layer]` | `GodotRL.NN.Layers` |
| `[Option]` | `GodotRL.Tools` |
| `[RLTool]` | `GodotRL.Tools` |
| `[Range]` | `GodotRL.Fields` |
| `[ToolAction]` | `GodotRL.Tools` |
<!-- /namespaces -->

## What you see

The plain C# run and the Academy's run both stop after 2 updates with `stopped by UpdateBudget: used its 2 updates`.

**Next:** [Write an Academy module](write-a-module.md) · [Write an algorithm](write-an-algorithm.md) ·
[Test an extension](test-an-extension.md)
