# Test an extension

A **conformance kit** checks your part against what GodotRL expects of it, before anyone trains with it:

<!-- snippet: research_testing.op_conformance -->
```csharp
public static void CheckSoftsign() => OpConformance.Check(SoftsignCase(SoftsignOf), Tolerance.Gradient);

static OpCase SoftsignCase(Func<double, double> reference) =>
    new(Softsign.Op, InputShapes: [[3, 4]], Domains: [InputDomain.Smooth],
        Run: x => x[0].Map(Softsign.Op), Reference: x => x[0].Select(v => reference(v)).ToArray());

static double SoftsignOf(double x) => x / (1.0 + Math.Abs(x));
```
<!-- /snippet -->

**Steps:** [check an op](#check-an-op) · [check a layer](#check-a-layer) · [other kits](#pick-the-kit) · [train for real](#train-for-real) · [prove no allocation](#prove-it-allocates-nothing) · [keep generated files current](#keep-generated-files-current) · [run the tests](#run-the-tests)

## What you'll build

Tests for an activation op (`Softsign`) and a layer (`LearnedScaleLayer`):

```text
testing_extensions/
├── Softsign.cs
├── LearnedScaleLayer.cs
├── ExtensionChecks.cs              the checks, in C#
├── CoinLinePlayer.cs               plays a model on CoinLine
└── test_testing_extensions.gd      calls the checks
```

The policy trains on `CoinLine`, the coin chase on a line from [How GodotRL works](how-godotrl-works.md#train-in-plain-c).

## Check an op

The op, `x / (1 + |x|)`, with its gradient:

<!-- snippet: research_testing.op_forward -->
```csharp
public static readonly OpKind Op = OpKind.Map("guide.softsign", "Softsign", Forward, Backward, OpTraits.Activation);

static void Forward(ReadOnlySpan<float> x, Span<float> output, in OpArgs args)
{
    for (int i = 0; i < x.Length; i++) output[i] = x[i] / (1f + MathF.Abs(x[i]));
}
```
<!-- /snippet -->

<!-- snippet: research_testing.op_backward -->
```csharp
static void Backward(in BackwardContext c, Span<Tensor?> inputGrads)
{
    var slope = 1f - c.Output.Abs();
    inputGrads[0] = c.Grad * slope * slope;
}
```
<!-- /snippet -->

<details>
<summary>The whole op</summary>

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

</details>

The kit at the top of this page compares `Forward` with your plain-number reference, and the gradient with finite
differences. It throws `ConformanceFailure`, which names the op, the input and the element.

The GDScript test reads one value. `OpConformanceFailure()` calls `CheckSoftsign()`, catches `ConformanceFailure` and returns
its message, or an empty string when the check passes:

<!-- snippet: research_testing.gd_check -->
```gdscript
const CHECKS_PATH := "res://tests/godot/guide/research/testing_extensions/ExtensionChecks.cs"


func test_the_op_passes_the_op_conformance_kit() -> void:
	var checks: RefCounted = load(CHECKS_PATH).new()
	assert_eq(checks.OpConformanceFailure(), "")
```
<!-- /snippet -->

<details>
<summary>The top of the test file</summary>

<!-- snippet: research_testing.gd_test -->
```gdscript
extends "res://tests/godot/gd_test.gd"
## The testing page's example, used the way the page uses it: an outside op and an outside layer in the game
## assembly, found by the catalog with no list, pass the conformance kits (and the op kit fails a wrong reference); a
## policy using the op trains on the real path, writes a verified model that loads and finds the coin, and plays
## without allocating; and the project's generated files are current.

const CHECKS_PATH := "res://tests/godot/guide/research/testing_extensions/ExtensionChecks.cs"


func test_the_op_passes_the_op_conformance_kit() -> void:
	var checks: RefCounted = load(CHECKS_PATH).new()
	assert_eq(checks.OpConformanceFailure(), "")
```
<!-- /snippet -->

</details>

> [!NOTE]
> A kit is only worth running if it fails a wrong part. The example's test also runs the case with `tanh` as the reference.

<details>
<summary><b>Read more:</b> where the values are drawn from</summary>

Pick the `InputDomain` from the op: `Smooth` draws from -1.5 to 1.5, `Positive` from 0.5 to 2 (log, square root,
division), and `Grid` draws distinct values 0.1 apart and 0.05 away from zero (ops with a kink, such as relu or abs).

</details>

<details>
<summary><b>Read more:</b> why the tests run inside Godot</summary>

The catalog scans only assemblies marked `[assembly: GodotRLExtension]`. Your game's assembly has the mark, so your parts
are found there and a model that names them loads there. In a plain xunit project without the mark, the op kit still
passes, but `LayerType.Of` and model loading do not find what that project declares.

</details>

## Check a layer

A layer is a settings record and a `[Layer]` module:

<!-- snippet: research_testing.layer_declare -->
```csharp
public sealed record LearnedScaleSettings : LayerSettings;

[Layer("guide.learned_scale", Name = "LearnedScale", Category = LayerCategory.Dense)]
public sealed class LearnedScaleLayer : LayerModule<LearnedScaleSettings>
```
<!-- /snippet -->

<!-- snippet: research_testing.layer_body -->
```csharp
public static readonly ParamSpec Scale = ParamSpec.Scale("scale");

readonly Tensor _scale;

public LearnedScaleLayer(LearnedScaleSettings settings, ShapeList inputs) : base(settings)
{
    Expect(inputs, 1);
    _scale = Param(Scale, Flat(inputs[0]));
}

protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => x[0] * _scale;
```
<!-- /snippet -->

<details>
<summary>The whole layer</summary>

<!-- snippet: research_testing.layer -->
```csharp
public sealed record LearnedScaleSettings : LayerSettings;

[Layer("guide.learned_scale", Name = "LearnedScale", Category = LayerCategory.Dense)]
public sealed class LearnedScaleLayer : LayerModule<LearnedScaleSettings>
{
    public static readonly ParamSpec Scale = ParamSpec.Scale("scale");

    readonly Tensor _scale;

    public LearnedScaleLayer(LearnedScaleSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        _scale = Param(Scale, Flat(inputs[0]));
    }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx) => x[0] * _scale;
}
```
<!-- /snippet -->

</details>

Give the kit its settings and an input shape:

<!-- snippet: research_testing.layer_conformance -->
```csharp
public static void CheckLearnedScale()
{
    var settings = new LearnedScaleSettings();
    LayerConformance.Check(LayerType.Of(settings), settings, new ShapeList(Shape.Of(4)), Tolerance.Gradient);
}
```
<!-- /snippet -->

It builds the layer twice, once only computing shapes and once for real, checks that both agree, and checks the
gradients of inputs and parameters (and of memory state). `LayerType.Of` also proves the catalog found your layer.

## Pick the kit

- `OpConformance` (in `GodotRL.Testing`): `Check(opCase, tolerance)`.
- `LayerConformance` (in `GodotRL.Testing`): `Check(layer, settings, inputs, tolerance, domain)`.
- `HeadConformance` (in `GodotRL.Testing`): `Check(head, branch, tolerance)`. It checks sizes, the greedy action against the
  distribution's mode, samples, log-probabilities against entropy, masks, bounds, ties, the reparameterized gradient and allocations.
- `ValueKindConformance` (in `GodotRL.Fields`): `Run(kind, declaration, samples)` returns the failures. It checks binding,
  finding the kind in the catalog, round trips, observation bounds, `Check`, and that `Encode`, `Decode` and `Observe` allocate nothing.

<details>
<summary><b>Read more:</b> the tolerances</summary>

A `Tolerance` passes when `|a - b| <= Absolute + Relative · |b|`:

- `Tolerance.Inference` (1e-5, 1e-5): the training graph against C# inference, and C# against GDScript.
- `Tolerance.Export` (1e-4, 1e-4): checking a written model.
- `Tolerance.Gradient` (1e-3, 1e-2): gradients against finite differences.
- `Tolerance.Statistical` (2e-2, 5e-2): means and variances over many draws.

</details>

## Train for real

A kit checks the part alone. Also use it the way a user does: train with it, write the model, load it, play it:

<!-- snippet: research_testing.train -->
```csharp
public static TrainResult Train(string folder)
{
    var config = new PpoConfig { Policy = new MlpNetwork([16], Softsign.Op), StepsPerUpdate = 1024, Epochs = 4 };
    return TrainingLoop.Run(new CoinLine(Envs), config, TrainingSteps,
        options: new SessionOptions { Folder = RunFolder.Create(folder) }, seed: Seed);
}
```
<!-- /snippet -->

`Envs` is 16 (copies stepped at once), `TrainingSteps` is 8192 and `Seed` is 1.

<!-- snippet: research_testing.play -->
```csharp
public float SuccessRate(string modelPath, int steps)
{
    var player = new CoinLinePlayer(Policy.Load(modelPath, new DiagnosticList()), Seed);
    player.Play(steps);
    return player.SuccessRate;
}
```
<!-- /snippet -->

<details>
<summary>Both, as written</summary>

<!-- snippet: research_testing.real_path -->
```csharp
public static TrainResult Train(string folder)
{
    var config = new PpoConfig { Policy = new MlpNetwork([16], Softsign.Op), StepsPerUpdate = 1024, Epochs = 4 };
    return TrainingLoop.Run(new CoinLine(Envs), config, TrainingSteps,
        options: new SessionOptions { Folder = RunFolder.Create(folder) }, seed: Seed);
}

public float SuccessRate(string modelPath, int steps)
{
    var player = new CoinLinePlayer(Policy.Load(modelPath, new DiagnosticList()), Seed);
    player.Play(steps);
    return player.SuccessRate;
}
```
<!-- /snippet -->

</details>

<details>
<summary>The player: <code>CoinLinePlayer</code></summary>

<!-- snippet: research_testing.player -->
```csharp
/// <summary>A model playing one <see cref="CoinLine"/> greedily, counting the episodes that found the coin.</summary>
public sealed class CoinLinePlayer
{
    readonly CoinLine _env = new(1);
    readonly PolicyAgent _agent;
    readonly float[] _observation = new float[1], _action = new float[1], _reward = new float[1], _final = new float[1];
    readonly StepOutcome[] _outcome = new StepOutcome[1];

    public CoinLinePlayer(Policy policy, long seed)
    {
        _agent = new PolicyAgent(policy, new Rng((ulong)seed));
        _env.Reset(seed, _observation);
    }

    public int Found { get; private set; }
    public int Missed { get; private set; }
    public float SuccessRate => Found / (float)System.Math.Max(Found + Missed, 1);

    public void Play(int steps)
    {
        for (int step = 0; step < steps; step++)
        {
            _agent.Act(_observation, default).CopyTo(_action);
            _env.Step(_action, _observation, _reward, _outcome, _final);
            if (_outcome[0] == StepOutcome.Continued) continue;
            if (_outcome[0] == StepOutcome.Terminated) Found++;
            else Missed++;
            _agent.ResetMemory();
        }
    }
}
```
<!-- /snippet -->

</details>

The session checks every model against C# inference before it writes the file, and loading it looks your op up in the
catalog by id. The test then checks what a user would see: the run completes, writes a model, and the model finds the coin
and plays without allocating.

<details>
<summary>The GDScript test</summary>

<!-- snippet: research_testing.gd_real_path -->
```gdscript
func test_a_policy_with_the_op_trains_exports_and_plays_without_allocating() -> void:
	var checks: RefCounted = load(CHECKS_PATH).new()
	var run: Dictionary = checks.TrainInto(RUN)
	assert_eq(run["finish"], "Completed")
	var model: String = run["model"]
	assert_true(FileAccess.file_exists(model), "the run wrote a verified model")
	if model.is_empty():
		return
	var success_rate: float = checks.SuccessRate(model, PLAY_STEPS)
	assert_true(success_rate >= TRAINED_SUCCESS_RATE, "the model finds the coin in %d%% of the episodes" % roundi(success_rate * 100.0))
	assert_eq(checks.PlayAllocatedBytes(model, PLAY_STEPS), 0, "playing allocates nothing")
```
<!-- /snippet -->

</details>

A fake environment or trainer may test a unit, but never stands in for this.

> [!NOTE]
> GDScript has no kernel for `guide.softsign`, so this model plays only in games with .NET. To play it without .NET, write a
> [GDScript kernel](../systems/behaviors-and-models.md#write-a-layer-kernel).

## Prove it allocates nothing

Acting, inference and the training step allocate nothing once warm, so a game never stutters from garbage collection.
Warm the path up, then count:

<!-- snippet: research_testing.allocation -->
```csharp
public long PlayAllocatedBytes(string modelPath, int steps)
{
    var player = new CoinLinePlayer(Policy.Load(modelPath, new DiagnosticList()), Seed);
    player.Play(steps);
    long before = GC.GetAllocatedBytesForCurrentThread();
    player.Play(steps);
    return GC.GetAllocatedBytesForCurrentThread() - before;
}
```
<!-- /snippet -->

Playing calls `Softsign`'s forward function on every decision, so an allocating one fails here.

For GDScript, compare `Performance.get_monitor(Performance.MEMORY_STATIC)` and
`Performance.get_monitor(Performance.OBJECT_COUNT)` before and after a few hundred calls.

## Keep generated files current

This test fails when someone changes a config or a template and forgets
**Project > Tools > GodotRL: Generate code**:

<!-- snippet: research_testing.codegen_current -->
```gdscript
func test_the_generated_files_are_current() -> void:
	assert_eq(RLGenerateCodeAction.new().stale_paths(), PackedStringArray(), "run Project > Tools > GodotRL: Generate code")
```
<!-- /snippet -->

## Run the tests

Run them headless with a fixed frame rate, so training does not wait for real time:

```sh
godot --headless --fixed-fps 60 --path . --script <your framework's runner>
```

Keep a real-path test short enough to run every time. This one trains for 8192 steps.

<details>
<summary><b>Read more:</b> the test runner in these examples</summary>

The GDScript tests use the small runner of the GodotRL repository, which is not part of the plugin. Use your own framework
and change the `extends` line and the asserts. The base script, `res://tests/godot/gd_test.gd`, gives a test `tree` (the
scene tree), `scene_root` (a node freed after the test), `failures`, `assert_eq(actual, expected)` and
`assert_true(condition)`. Each `test_*` method is one test. Fail a test on an error you did not expect, and undo what a
test changed even when it failed.

</details>

## What you see

The op and the layer pass their kits, the op kit fails a wrong reference, the policy trains, its model finds the coin in at
least 90% of the episodes and plays without allocating, and the generated files are current.

For editor views, see [Extend the editor](extend-the-editor.md#test-it).

**Next:** [How GodotRL works](how-godotrl-works.md) · [Write a layer](write-a-layer.md)
