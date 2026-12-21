# 3. Networks and layers

In this chapter you write a new kind of layer as new files only, train a policy that contains it, and run the trained
model on both the C# and the GDScript runtime. Then you look at the two levels below and above a layer: the tensor ops
it is made of, and the action heads that turn the network's output into actions.

A network is a graph of layers. A layer is one step of the computation, such as a linear layer or a normalization. A
weight is a number the network learns. A kernel is the code that runs one layer when a trained model plays, without
training machinery.

## What you'll build

A **PReLU layer** (`guide.prelu`). PReLU passes a positive number on, and multiplies a negative one by a slope the network
learns, one slope for each feature. Your version also has a `Gain` that scales the positive side. It is small enough to
read in one sitting and still needs every part of a layer.

To add a layer, add these files. Nothing else changes: the catalog finds the layer, the compiler finds its settings, and
the GDScript runtime finds its kernel.

| File | What it is | Reference |
|---|---|---|
| `PreluSettings.cs` | The settings: a record with `[Hyper]` properties. | `LayerNormSettings` |
| `Prelu.cs` | The layer: parameters, forward pass, summary. | `LayerNorm` |
| `PreluKernel.cs` | The C# kernel that plays a model. | `LayerNormKernel` |
| `prelu_kernel.gd` | The GDScript kernel for web and non-.NET builds. | `norm_kernels.gd` |

The code is in `tests/godot/guide/research/layers/` in the GodotRL repository. A test trains with it and compares both
runtimes.

## Before you start

- Read [Writing an algorithm](02-algorithms.md): this chapter trains with the same `TrainingLoop.Run` and the same
  `LitArmEnv` bandit (four arms, the lit one pays 1).
- Give the layer an owner in its id: `guide.prelu`. The built-in ids (`linear`, `layer_norm`, `lstm` and the others)
  have none.

## Steps

### 1. See what a network is made of

The built-in layers, found by the catalog:

<!-- snippet: research_layers.builtin_layers -->
```csharp
var ids = Catalog<LayerType>.All.Where(layer => layer.IsBuiltin).Select(layer => layer.Id);
```
<!-- /snippet -->

A network is code: a `Network` makes its layers in `Build()` and wires them in `Forward()`. `NetworkTracer.Trace` runs
`Forward()` once on symbols and records a `NetworkGraph`, a list of nodes in order, each named by its module path:

<!-- snippet: research_layers.compile -->
```csharp
var context = new PolicyContext(observation, actions.Layout, [Std.Heads.Policy, Std.Heads.Value], [], new DiagnosticList());
var graph = NetworkTracer.Trace(new MlpNetwork([32, 32], Ops.Tanh), context).Graph;
```
<!-- /snippet -->

The nodes for an MLP of 32 and 32 with a policy and a value head are `actor_torso_layers_0`, `actor_torso_layers_1`,
`policy_move`, `policy`, `critic_torso_layers_0`, `critic_torso_layers_1` and `value`. A node is a layer type plus its settings. To find the layer type of some settings, ask
the catalog:

<!-- snippet: research_layers.layer_of -->
```csharp
var layer = LayerType.Of(new LayerNormSettings());
var report = layer.Analyze(new LayerNormSettings(), ShapeList.Of(16));
```
<!-- /snippet -->

`Analyze` finds the output shape and the number of parameters from the shapes alone, without building anything. The
tracer uses it to check a network before it builds the weights.

A game gives its network to an algorithm through the config's `Policy` property, in code (chapter 2, step 7). Without
one the algorithm builds its default network, `new MlpNetwork([64, 64], Ops.Tanh)`.

### 2. Write the settings

Settings are a record of `[Hyper]` properties, like an algorithm config. Their names, in snake_case, become the keys of
the node in the model file.

<!-- snippet: research_layers.settings -->
```csharp
public sealed record PreluSettings(
    [property: Hyper(Min = 0, Max = 1, Help = "The slope every feature starts with below zero.")] float InitialSlope = 0.25f,
    [property: Hyper(Min = 0, SoftMax = 4, Help = "Multiplies the positive side.")] float Gain = 1f) : LayerSettings;
```
<!-- /snippet -->

### 3. Write the layer

A layer derives from `LayerModule<TSettings>` and carries a `[Layer]` attribute:

<!-- snippet: research_layers.layer -->
```csharp
[Layer("guide.prelu", Name = "PReLU", Category = LayerCategory.Dense, Export = LayerExport.Node)]
public sealed class Prelu : LayerModule<PreluSettings>
{
    public static readonly ParamSpec Slope = ParamSpec.Other("slope");

    readonly Tensor _slope;

    public Prelu(PreluSettings settings, ShapeList inputs) : base(settings)
    {
        Expect(inputs, 1);
        Width = Flat(inputs[0]);
        _slope = Param(ParamSpec.Other(Slope.Name, (value, _) => Init.Constant(value, settings.InitialSlope)), Width);
    }

    public int Width { get; }

    protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
    {
        var positive = x[0].Relu();
        return positive * Settings.Gain + (x[0] - positive) * _slope;
    }

    public static string Summary(PreluSettings settings) => $"slope {settings.InitialSlope}, gain {settings.Gain}";

    public static IInferenceKernel Kernel(PreluSettings settings, KernelContext context) => PreluKernel.Create(settings, context);
}
```
<!-- /snippet -->

- `Id` is the one string that appears in files. `Name` is its label and `Category` groups it in lists of layers.
- `Export = LayerExport.Node` writes the layer as one node of its own id. Its default, `Operations`, is meant for a layer
  that is written as a list of ops, which is not built yet. A layer today needs `Node` and a GDScript kernel.
- The constructor gets the settings and the input shapes (`ShapeList`). `Expect` checks how many inputs there are and
  `Flat` reads the width of a flat input (anything else is refused). Throw `Problem(...)` for an input the layer cannot
  take: it becomes a `layer.bad_input` diagnostic.
- `Param(spec, dims)` makes a trainable tensor. A `ParamSpec` has a name (the key of its weights in the file) and a role:
  `Weight`, `Bias`, `Scale`, `Shift`, `Recurrent` or `Other`. The init scheme of the network fills each role (weights
  with LeCun, Xavier or orthogonal numbers, scales with 1, the rest with 0). A spec can carry an initializer of its own, as the slope
  does, which wins over the scheme. `ParamSpec.Buffer` makes a tensor that is saved but not trained.
- `Compute` is the forward pass on tensors. Autograd records it, so the gradient comes for free: you never write a
  backward pass for a layer. The tensor operations are the ops of step 7.
- `Summary` is the short text the editor shows for the node. `Kernel` makes the C# inference kernel.

### 4. Write the C# kernel

Training runs a layer on tensors with autograd. A model that plays runs it again on a kernel: plain loops over spans,
with no tensors and no allocation per decision. The kernel gets the weights by their `ParamSpec`.

<!-- snippet: research_layers.kernel -->
```csharp
public static class PreluKernel
{
    public static IInferenceKernel Create(PreluSettings settings, KernelContext context) =>
        new Kernel(context.InputSize, settings.Gain, context.Weights(Prelu.Slope, context.InputSize));

    sealed class Kernel(int width, float gain, ReadOnlyMemory<float> slope) : IInferenceKernel
    {
        public int OutputSize => width;

        public void Run(ReadOnlySpan<float> input, Span<float> output, int rows)
        {
            var slopes = slope.Span;
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < width; i++)
                {
                    float x = input[r * width + i];
                    output[r * width + i] = x > 0f ? x * gain : x * slopes[i];
                }
        }
    }
}
```
<!-- /snippet -->

`KernelContext` holds the node's input shapes and `Weights(spec, count)`, which reports a diagnostic if the file holds a
different count.

### 5. Write the GDScript kernel

The GDScript runtime plays a model in a standard Godot build and on the web. It runs one kernel per node, found by its
`id()`. A kernel is a script with a `class_name` that extends `RLLayerKernel`. The runtime reads the project's global
class list, so there is nothing to register.

<!-- snippet: research_layers.gd_kernel -->
```gdscript
class_name GuidePreluKernel
extends RLLayerKernel

const SLOPE := &"slope"

var _gain := 1.0
var _slope := PackedFloat32Array()


func id() -> StringName:
	return &"guide.prelu"


func setup(context: RLKernelSetup) -> void:
	if not context.require_inputs(1):
		return
	output_size = context.input_sizes[0]
	output_shape = context.input_shapes[0]
	_gain = context.number("gain", 1.0)
	_slope = context.weights_of_size(SLOPE, output_size)


func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
	var x := inputs[0]
	var y := output_rows(rows)
	for row in rows:
		for i in output_size:
			var value := x[row * output_size + i]
			y[row * output_size + i] = value * _gain if value > 0.0 else value * _slope[i]
	return y
```
<!-- /snippet -->

- `setup(context)` runs once with the node's dictionary: `context.number("gain", 1.0)` reads a setting by its snake_case
  name (`whole` and `text` read the other kinds), and `context.weights_of_size(&"slope", n)` reads a parameter by the
  name of its `ParamSpec` and checks its count.
- `run(inputs, rows)` gets one array per input and returns `rows * output_size` values. GDScript computes in double
  precision, so the two runtimes agree to 1e-5. `output_rows(rows)` reuses one array between calls.

The parameter name is written twice, once as the `ParamSpec` and once as a constant. A test (step 6) compares the two
runtimes, so a mismatch fails there.

### 6. Check the layer

The catalog finds the layer with no registration. The conformance kit then checks the layer against its own rules: the
shapes and parameter count that `Analyze` reports match the built module, and the gradients match finite differences
(small steps of the input) for the inputs and every parameter.

<!-- snippet: research_layers.catalog -->
```csharp
var layer = LayerType.Of(new PreluSettings());
```
<!-- /snippet -->

<!-- snippet: research_layers.conformance -->
```csharp
LayerConformance.Check(LayerType.Of(new PreluSettings()), new PreluSettings(0.25f, 1.5f), ShapeList.Of(Width), Tolerance.Gradient, InputDomain.Grid);
```
<!-- /snippet -->

Use `InputDomain.Grid` for a layer with a kink at zero (a ReLU), so no finite-difference step crosses it. Use
`InputDomain.Positive` for a layer that takes a log or a square root. [Testing extensions](10-testing-extensions.md)
lists every kit and its tolerances.

### 7. Train with it and export the model

Every layer gets a network class generated from its settings record (`Prelu` from `PreluSettings`, by **Generate
code**). Use it in a network:

<!-- snippet: research_layers.network -->
```csharp
/// <summary>A linear layer, then the outside PReLU layer through its generated network class.</summary>
public sealed class PreluNetwork : Network
{
    Linear _hidden = null!;
    Prelu _prelu = null!;

    protected override void Build()
    {
        _hidden = new(16);
        _prelu = new(gain: 1.5f);
    }

    public override Symbol Forward(NetworkInputs inputs) => _prelu.Forward(_hidden.Forward(inputs.Vector));
}
```
<!-- /snippet -->

and give the network to a config:

<!-- snippet: research_layers.template -->
```csharp
var config = new PpoConfig
{
    StepsPerUpdate = 256,
    BatchSize = 64,
    Epochs = 4,
    Policy = new PreluNetwork(),
};
```
<!-- /snippet -->

Training is the call of chapter 2. When training ends the run verifies the model: it runs the exported
graph on the C# kernels and the training network on the same cases, and a difference is an `export.mismatch`
diagnostic. `Export(path)` then writes the file.

<!-- snippet: research_layers.export -->
```csharp
result.Policy.Export(path);
```
<!-- /snippet -->

The `.rlmodel` file has a JSON header and the weights. The header lists the graph's nodes. The node of the layer has
`"op": "guide.prelu"`, its inputs, the settings that differ from their defaults (`"gain": 1.5`) and a `weights` map from
each parameter name to its place in the file (`"slope": {"offset": ..., "count": 16}`).

The GDScript runtime loads the file and builds its kernels from the nodes:

<!-- snippet: research_layers.gd_run -->
```gdscript
var policy := RLPolicy.from_model(RLModel.load_file(path))
var parameters := policy.parameters(observations, rows)
```
<!-- /snippet -->

[Models and inference](08-models-and-inference.md) shows the file format, the export check and the golden files that
compare the two runtimes. In the example's test the GDScript output matches the C# output to 1e-5 on eight observations, the trained slopes differ
from their initial value, and the trained policy pulls the lit arm in at least 90 of 100 episodes.

### 8. Go down a level: ops

A layer's `Compute` is made of ops. An op is one tensor function with its own backward rule. To add an op, give the CPU
function and the backward rule; the conformance kit checks both.

<!-- snippet: research_layers.op -->
```csharp
public static class SoftsignOp
{
    public static readonly OpKind Softsign = OpKind.Map("guide.softsign", "Softsign", Forward, Backward, OpTraits.Activation);

    static void Forward(ReadOnlySpan<float> x, Span<float> output, in OpArgs args)
    {
        for (int i = 0; i < x.Length; i++) output[i] = x[i] / (1f + MathF.Abs(x[i]));
    }

    static void Backward(in BackwardContext c, Span<Tensor?> inputGrads) =>
        inputGrads[0] = c.Grad * c.Output.Abs().Affine(-1f, 1f).Square();
}
```
<!-- /snippet -->

<!-- snippet: research_layers.op_conformance -->
```csharp
var softsign = new OpCase(Softsign, [[2, 3]], [InputDomain.Smooth],
    inputs => inputs[0].Map(Softsign),
    values => values[0].Select(x => x / (1.0 + Math.Abs(x))).ToArray());
OpConformance.Check(softsign, Tolerance.Gradient);
```
<!-- /snippet -->

An op works on tensors the same way a built-in one does:

<!-- snippet: research_layers.op_use -->
```csharp
var x = Tensor.From([-2f, 0f, 1f], 3);
x.RequiresGrad = true;
var y = x.Map(Softsign);
y.Sum().Backward();
```
<!-- /snippet -->

The GDScript runtime has one function for each built-in map op, listed in `RLCatalog.MAP_FUNCTIONS`. An op of your own
trains and plays on the C# runtime. To play it on GDScript, wrap it in a layer with a GDScript kernel, as `Prelu` does.

### 9. Go up a level: action heads

The last node of a policy network gives numbers, not actions. An action head turns them into a choice. Each action branch
of an agent has a head: **categorical** for a choice, **gaussian** and **tanh_gaussian** for continuous values.

<!-- snippet: research_layers.heads -->
```csharp
var ids = Catalog<ActionHeadKind>.All.Where(head => head.IsBuiltin).Select(head => head.Id);
```
<!-- /snippet -->

The trainer asks for a head with the capabilities the algorithm needs (`HeadCaps`): PPO needs none, so a continuous branch
gets a Gaussian. SAC needs `Reparameterized | Bounded`, so it gets a tanh Gaussian.

<!-- snippet: research_layers.resolve_heads -->
```csharp
var forPpo = spec.ResolveHeads(HeadCaps.None, new DiagnosticList());
var forSac = new ActionSpec(ActionBranch.Continuous("aim", 2, Range))
    .ResolveHeads(HeadCaps.Reparameterized | HeadCaps.Bounded, new DiagnosticList());
```
<!-- /snippet -->

A head says how many numbers the network must produce for its branch. A categorical head wants one per choice. A Gaussian
head wants a mean per value from the torso and a learned log standard deviation per value that does not depend on the
observation:

<!-- snippet: research_layers.parameter_sizes -->
```csharp
var choice = ActionBranch.Discrete("move", 5);
var aim = ActionBranch.Continuous("aim", 2, Range);
var logits = BuiltinHeads.Categorical.ParameterSource(choice);
var gaussian = BuiltinHeads.Gaussian.ParameterSource(aim);
```
<!-- /snippet -->

To add a head, derive from `ActionHeadKind` (the reference is `GaussianHead`): its `ParameterSource`, the training
`IDistribution` (`Sample`, `RSample`, `Mode`, `LogProb`, `Entropy`), the allocation-free `IHeadKernel` for playing, and
a GDScript twin that extends `RLHeadKernel`. The conformance kit checks the kernel against the distribution, the bounds,
the masks, the gradient and the allocations:

<!-- snippet: research_layers.head_conformance -->
```csharp
HeadConformance.Check(BuiltinHeads.Categorical, ActionBranch.Discrete("move", 5), Tolerance.Inference);
HeadConformance.Check(BuiltinHeads.Gaussian, ActionBranch.Continuous("aim", 2, Range), Tolerance.Inference);
```
<!-- /snippet -->

## What you see

- A policy that contains `guide.prelu` trains and plays like any other. The run's model file names the layer by its id.
- The same `.rlmodel` plays on the C# runtime and on the GDScript runtime with the same numbers.
- A layer with no GDScript kernel still plays in C#. In GDScript the model file loads, but `model.shared_policy(problems)`
  returns `null` and fills `problems` with `inference.no_kernel`, naming the node it cannot run
  ([Models and inference](08-models-and-inference.md#3-play-a-model-in-gdscript) shows the call).

Planned, and not covered here: layers that are written as ops and lowered on export, variable-size observation shapes,
and a visual network builder.

## Next

- [Observations and values](04-observations-and-values.md): add a kind of value an agent can observe.
- [Writing an algorithm](02-algorithms.md): the algorithms that train these networks.
- [Getting started](../gamedev/01-getting-started.md): the game-dev view of training a policy.
