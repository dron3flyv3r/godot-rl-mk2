# 10. Testing extensions

This chapter shows how to prove that an extension works before anyone trains with it. You run it through the
conformance kit of its family, test it on the path a user takes (train, write the model, load it, play it), prove its
hot path allocates nothing, and keep generated files current.

## What you'll build

Tests for two extensions in a game's C#: `Softsign`, an activation op, and `LearnedScaleLayer`, a layer that multiplies its
input by learned weights. A small C# class holds the checks and a GDScript test calls it:

```text
testing_extensions/
├── Softsign.cs                     the op
├── LearnedScaleLayer.cs            the layer
├── ExtensionChecks.cs              the checks, in C#
├── CoinLinePlayer.cs               plays a model on the overview's CoinLine
└── test_testing_extensions.gd      the test that calls them
```

## Before you start

Read the [Overview](01-overview.md): the tests train on its `CoinLine` environment, and the catalog it describes is
what finds the two extensions.

## Where the tests run

The catalog scans only assemblies marked `[assembly: GodotRLExtension]`. Your game's assembly carries the mark, so an
op or layer in your game's C# is found there, and a model that names it loads there. Test such extensions inside Godot:
write the checks in C# (a `RefCounted` with methods that return what failed), and call them from a GDScript test.

The kits themselves need no Godot: the plugin's own core tests run them in plain xunit tests. There the catalog sees
only the marked assemblies, so an op in an unmarked test assembly still passes the op kit, but `LayerType.Of` and
loading a model do not find what that assembly declares.

The test files here use the small runner of the GodotRL repository (`tests/godot/run_tests.gd`). It runs every `test_*`
method of every `test_*.gd` file under `res://tests/godot/` and its subfolders. A test file anywhere else is not found:
the run reports `0 passed, 0 failed`. Each test file must extend the base script `res://tests/godot/gd_test.gd`. The
base script gives the test `tree` (the running scene tree), `scene_root` (a node for the test's nodes, freed after the
test), `failures` (the messages of the failed checks), `assert_eq(actual, expected)` and `assert_true(condition)`. The
runner sets these members, so a test file that extends anything else breaks the run. The two scripts are not part of the
plugin: to use them in your game, copy `run_tests.gd` and `gd_test.gd` into your project's `tests/godot/` folder. Any
GDScript test framework works the same way.

## Steps

### 1. Check an op with the op kit

An op is a function of tensors with a backward rule, the gradient autograd uses ([Networks and
layers](03-networks-and-layers.md#17-go-down-a-level-ops) writes one). `Softsign` computes `x / (1 + |x|)`, and its
gradient is `(1 - |y|)²`:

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

The op kit, `OpConformance` (namespace `GodotRL.Testing`), runs an `OpCase`: the input shapes, where to draw each
input's values (an `InputDomain`), how to run the op on tensors, and a reference over plain numbers in double
precision. It checks the forward pass against the reference within `Tolerance.Inference`, and the gradient of every
input against finite differences within the tolerance you pass:

<!-- snippet: research_testing.op_conformance -->
```csharp
public string OpConformanceFailure() => FailureOf(() => OpConformance.Check(SoftsignCase(SoftsignOf), Tolerance.Gradient));

static OpCase SoftsignCase(Func<double, double> reference) =>
    new(Softsign.Op, InputShapes: [[3, 4]], Domains: [InputDomain.Smooth],
        Run: x => x[0].Map(Softsign.Op), Reference: x => x[0].Select(v => reference(v)).ToArray());

static double SoftsignOf(double x) => x / (1.0 + Math.Abs(x));
```
<!-- /snippet -->

Pick the domain from the op: `Smooth` draws from -1.5 to 1.5, `Positive` from 0.5 to 2 (for log, square root and
division), and `Grid` draws distinct values 0.1 apart and 0.05 away from zero (for ops with a kink, such as relu or
abs).

The kit throws a `ConformanceFailure` that names the op, the input and the element. The C# check turns it into a string,
so the GDScript test reads one value:

<!-- snippet: research_testing.gd_test -->
```gdscript
extends "res://tests/godot/gd_test.gd"
## The testing chapter's example, used the way the chapter uses it: an outside op and an outside layer in the game
## assembly, found by the catalog with no list, pass the conformance kits (and the op kit fails a wrong reference); a
## policy using the op trains on the real path, writes a verified model that loads and finds the coin, and plays
## without allocating; and the project's generated files are current.

const CHECKS_PATH := "res://tests/godot/guide/research/testing_extensions/ExtensionChecks.cs"


func test_the_op_passes_the_op_conformance_kit() -> void:
	var checks: RefCounted = load(CHECKS_PATH).new()
	assert_eq(checks.OpConformanceFailure(), "")
```
<!-- /snippet -->

A kit is only worth running if it fails on a wrong extension. The example's test also runs the same case with `tanh`
as the reference, and checks that the kit fails and names `guide.softsign`.

### 2. Check a layer with the layer kit

A layer is a settings record and a module class marked `[Layer]`. The module's constructor takes the settings and the
input shapes, makes its parameters, and refuses inputs it cannot take:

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

The layer kit, `LayerConformance`, builds the layer twice: once on the shape device, where `Analyze` finds its output
shape and parameter count without computing anything, and once for real. It checks that both agree, then checks the
gradients of the inputs and the parameters (and, for a memory layer, of the state) against finite differences:

<!-- snippet: research_testing.layer_conformance -->
```csharp
public string LayerConformanceFailure()
{
    var settings = new LearnedScaleSettings();
    return FailureOf(() => LayerConformance.Check(LayerType.Of(settings), settings, new ShapeList(Shape.Of(4)), Tolerance.Gradient));
}
```
<!-- /snippet -->

`LayerType.Of(settings)` finds the layer through the catalog, so a pass also shows the catalog found the layer.

### 3. Use the kit of each family

| Kit | Namespace | What it checks | Call |
|---|---|---|---|
| `OpConformance` | `GodotRL.Testing` | forward against a reference, gradients against finite differences | `OpConformance.Check(opCase, tolerance)` |
| `LayerConformance` | `GodotRL.Testing` | shapes and parameter count against the built module, gradients of inputs, parameters and memory state | `LayerConformance.Check(layer, settings, inputs, tolerance, domain)` |
| `HeadConformance` | `GodotRL.Testing` | sizes, the greedy action against the distribution's mode, samples, log-probabilities against the entropy, masks, bounds, ties, the reparameterized gradient, allocations | `HeadConformance.Check(head, branch, tolerance)` |
| `ValueKindConformance` | `GodotRL.Fields` | binding, reaching the kind through the catalog, round trips through flat values and plain data, observations in bounds, `Check`, no allocation in `Encode`, `Decode` and `Observe` | `ValueKindConformance.Run(kind, declaration, samples)` returns the failures |

The tolerances are `Tolerance` values, `|a - b| <= Absolute + Relative · |b|`:

| Tolerance | Absolute | Relative | For |
|---|---|---|---|
| `Tolerance.Inference` | 1e-5 | 1e-5 | the training graph against C# inference, and C# against GDScript |
| `Tolerance.Export` | 1e-4 | 1e-4 | checking a written model |
| `Tolerance.Gradient` | 1e-3 | 1e-2 | gradients against finite differences |
| `Tolerance.Statistical` | 2e-2 | 5e-2 | means and variances over many draws |

### 4. Test on the real path

A conformance kit checks the extension alone. A real-path test uses it the way a user does: it trains a policy that
uses the op, lets the session write the model, loads the file and plays it. A fake environment or trainer may test a
unit, but never stands in for the real path.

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

The session checks every model against C# inference before it writes the file. The GDScript runtime has no kernel
for `guide.softsign`, so this model plays in C# only; a game without .NET could not load it. Loading the file looks the
op up by its id in the catalog, so the test also shows the op is found.

The GDScript test runs the whole path and checks what a user would see:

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

### 5. Prove the hot path allocates nothing

Acting, C# inference and the step of the training loop allocate nothing once warmed up, so a game never stutters
from garbage collection. Keep it that way for anything your extension adds to those paths. Run the path once to warm it up, then
count the bytes the thread allocates over many more runs:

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

Playing the model calls `Softsign`'s forward function on every decision, so a forward function that allocated would
fail this test.

For GDScript code, compare `Performance.get_monitor(Performance.MEMORY_STATIC)` and
`Performance.get_monitor(Performance.OBJECT_COUNT)` before and after a few hundred calls; both must stay the same.

### 6. Keep generated files current

**Project > Tools > GodotRL: Generate code** writes the Inspector resources of your configs and the leaves of your
templates. A test that asks the same action for stale files fails as soon as someone changes a config or a template
and forgets to generate:

<!-- snippet: research_testing.codegen_current -->
```gdscript
func test_the_generated_files_are_current() -> void:
	assert_eq(RLGenerateCodeAction.new().stale_paths(), PackedStringArray(), "run Project > Tools > GodotRL: Generate code")
```
<!-- /snippet -->

In the GodotRL repository itself, `tools/codegen.sh` regenerates the plugin's own files, and the suites fail when one
is stale.

### 7. Look at editor views

Editor views are tested headless: a view test builds the view with a test context and checks its labels, buttons and
that it fits its space. See [Extending the editor](09-extending-the-editor.md).

Every change to the editor's look also gets a visual check. In the GodotRL repository, `tests/visual/capture.sh` opens
the real editor on a virtual display (with `xvfb-run`), on a copy of the project with private settings, and saves one
PNG per screen. The shots are listed in `tests/visual/driver/shoots.gd`; add one for a new view. Look at every shot
before you call the change done.

```sh
GODOT=/usr/bin/godot-mono-rc tests/visual/capture.sh /tmp/shots
```

## Run the tests

Run the GDScript tests of one folder. The last argument keeps the tests whose `<folder>/<file>.<method>` under
`tests/godot/` contains it (`guide/research/testing_extensions` keeps every test of that folder):

```sh
godot --headless --fixed-fps 60 --path . --script res://tests/godot/run_tests.gd -- guide/research/testing_extensions
```

In the GodotRL repository, run every suite, the C# and the GDScript ones, with:

```sh
GODOT=/usr/bin/godot-mono-rc tests/run_all.sh
```

Training from scratch is slow, so tests that do it are named `slow_test_*` and run only with `--slow`. Keep a real-path
test fast enough for the default run: a small environment, a short budget. The example trains for 8192 steps.

## What you see

All five tests pass: the op and the layer pass their kits, the op kit fails a wrong reference, the policy with the op
trains, writes a model that finds the coin in at least 90% of its episodes and plays without allocating, and the
generated files are current.

## Next

- [Overview](01-overview.md): every seam and the chapter that covers it.
- [Networks and layers](03-networks-and-layers.md): export a layer, with its C# and GDScript kernels.
- [Models and inference](08-models-and-inference.md): the GDScript runtime and its kernels.
