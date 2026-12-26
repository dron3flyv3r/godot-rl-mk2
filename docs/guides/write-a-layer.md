# Write a layer

Build a PReLU layer as new files only, train with it, and play the model with and without .NET.

<!-- snippet: networks_layers.layer_compute -->
```csharp
protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
{
    var positive = x[0].Relu();
    return positive * Settings.Gain + (x[0] - positive) * _slope;
}
```
<!-- /snippet -->

**Steps:** [settings](#1-write-the-settings) · [layer](#2-write-the-layer) · [C# kernel](#3-write-the-c-kernel) ·
[GDScript kernel](#4-write-the-gdscript-kernel) · [check](#5-check-the-layer) · [network](#6-use-it-in-a-network) ·
[train](#7-train-and-export) · [play](#8-play-it-in-gdscript) · [ops](#9-go-down-a-level-ops) ·
[action heads](#10-go-up-a-level-action-heads)

## What you'll build

**PReLU** passes a positive number on and multiplies a negative one by a slope the network learns, one for each number.
Yours also has a `Gain` for the positive side. A **kernel** is the code that runs a layer when a trained model plays.
These are the files:

```text
PreluSettings.cs      the settings
PreluLayer.cs         the layer, for training
PreluKernel.cs        the C# kernel
prelu_kernel.gd       the GDScript kernel, for web and non-.NET builds
PreluNetwork.cs       a network that uses it
```

To read a built-in one beside it, take the smallest: `LayerNormLayer`, its kernel and `norm_kernels.gd`.

There is no scene: the example trains on a small C# environment, `LitArmEnv` (four arms, and pulling the lit one pays 1).
Take it from [Write an algorithm](write-an-algorithm.md#the-complete-example). What networks and layers are is on
[Networks and layers](../systems/networks-and-layers.md).

## 1. Write the settings

For the `using` lines, the layer and its network use types in `GodotRL.` followed by `Config`, `NN`, `NN.Layers`,
`NN.Networks`, `NN.Tracing`, `Tensors` and `Inference`. `ReadOnlySpan` is in `System`.

The settings are a record of `[Hyper]` properties. In the model file each name is written in snake_case:

<!-- snippet: research_layers.settings -->
```csharp
public sealed record PreluSettings(
    [property: Hyper(Min = 0, Max = 1, Help = "The slope every feature starts with below zero.")] float InitialSlope = 0.25f,
    [property: Hyper(Min = 0, SoftMax = 4, Help = "Multiplies the positive side.")] float Gain = 1f) : LayerSettings;
```
<!-- /snippet -->

## 2. Write the layer

Name it with an id that has an owner, such as `guide.`. The built-in ids have none:

<!-- snippet: networks_layers.layer_class -->
```csharp
[Layer("guide.prelu", Name = "PReLU", Category = LayerCategory.Dense, Export = LayerExport.Node)]
public sealed class PreluLayer : LayerModule<PreluSettings>
```
<!-- /snippet -->

The constructor gets the settings and the input shapes, and makes the weights:

<!-- snippet: networks_layers.layer_weights -->
```csharp
public static readonly ParamSpec Slope = ParamSpec.Other("slope");

readonly Tensor _slope;

public PreluLayer(PreluSettings settings, ShapeList inputs) : base(settings)
{
    Expect(inputs, 1);
    Width = Flat(inputs[0]);
    _slope = Param(ParamSpec.Other(Slope.Name, (value, _) => Init.Constant(value, settings.InitialSlope)), Width);
}
```
<!-- /snippet -->

`Compute` is the forward pass. Autograd gives the gradient, so you write no backward pass:

<!-- snippet: networks_layers.layer_compute -->
```csharp
protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
{
    var positive = x[0].Relu();
    return positive * Settings.Gain + (x[0] - positive) * _slope;
}
```
<!-- /snippet -->

Two static methods are found by their names. One makes the kernel, the other is the text the editor shows:

<!-- snippet: networks_layers.kernel_factory -->
```csharp
public static IInferenceKernel Kernel(PreluSettings settings, KernelContext context) => PreluKernel.Create(settings, context);
```
<!-- /snippet -->

<!-- snippet: research_layers.summary -->
```csharp
public static string Summary(PreluSettings settings) => $"slope {settings.InitialSlope}, gain {settings.Gain}";
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> the parts of a layer</summary>

- `Name` is the label and `Category` groups it in lists of layers.
- `Export = LayerExport.Node` writes the layer into a model as one node with your id. The default, `Operations`, is for
  layers written as a list of ops, which is not built. Use `Node` and write a GDScript kernel.
- `Expect` checks how many inputs there are. `Flat` gives the width of a flat input and refuses another. For an input the
  layer cannot take, throw `Problem(...)`: it is reported as `layer.bad_input`.
- A `ParamSpec` has a name (the key of its weights in the file) and a role: `Weight`, `Bias`, `Scale`, `Shift`,
  `Recurrent` or `Other`. The network's initialization fills weights with random numbers, scales with 1 and the rest
  with 0. A spec with its own initializer, like the slope, wins. `ParamSpec.Buffer` is saved but not trained.
- The settings record's name without `Settings` names the generated class (step 6), so the layer's class ends in `Layer`.

</details>

## 3. Write the C# kernel

A kernel is plain loops over spans, with no tensors and no allocation. It reads its weights once, by their `ParamSpec`:

<!-- snippet: networks_layers.kernel_create -->
```csharp
public static IInferenceKernel Create(PreluSettings settings, KernelContext context) =>
    new Kernel(context.InputSize, settings.Gain, context.Weights(PreluLayer.Slope, context.InputSize));

sealed class Kernel(int width, float gain, ReadOnlyMemory<float> slope) : IInferenceKernel
{
    public int OutputSize => width;
```
<!-- /snippet -->

`Run` computes the same as `Compute`, for `rows` agents at once:

<!-- snippet: networks_layers.kernel_run -->
```csharp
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
```
<!-- /snippet -->

`context.Weights` reports a diagnostic when the file holds another count.

## 4. Write the GDScript kernel

A standard Godot build and the web play the model in GDScript. Extend `RLLayerKernel` and give it a `class_name`:

<!-- snippet: networks_layers.gd_kernel_id -->
```gdscript
class_name GuidePreluKernel
extends RLLayerKernel
```
<!-- /snippet -->

Return the layer's id:

<!-- snippet: networks_layers.gd_kernel_op -->
```gdscript
func id() -> StringName:
	return &"guide.prelu"
```
<!-- /snippet -->

Read the settings and weights once:

<!-- snippet: networks_layers.gd_setup -->
```gdscript
func setup(context: RLKernelSetup) -> void:
	if not context.require_inputs(1):
		return
	output_size = context.input_sizes[0]
	output_shape = context.input_shapes[0]
	_gain = context.number("gain", 1.0)
	_slope = context.weights_of_size(SLOPE, output_size)
```
<!-- /snippet -->

Then compute the same numbers as C#:

<!-- snippet: networks_layers.gd_run -->
```gdscript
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

The kernel is found by itself. `context.whole` and `context.text` read the other kinds of settings. A weight name the
model does not have stops the load, with `The weights '...' are missing.` To compare the numbers, see
[check a kernel against C#](../systems/behaviors-and-models.md#check-a-kernel-against-c). More:
[write a layer kernel](../systems/behaviors-and-models.md#write-a-layer-kernel).

## 5. Check the layer

The catalog, the list GodotRL makes by scanning your code, already has the layer:

<!-- snippet: research_layers.catalog -->
```csharp
var layer = LayerType.Of(new PreluSettings());
```
<!-- /snippet -->

The **conformance kit** (`GodotRL.Testing`; the catalog's types are in `GodotRL.NN.Layers`) checks its shapes, its
parameter count and its gradients:

<!-- snippet: research_layers.conformance -->
```csharp
LayerConformance.Check(LayerType.Of(new PreluSettings()), new PreluSettings(0.25f, 1.5f), ShapeList.Of(Width), Tolerance.Gradient, InputDomain.Grid);
```
<!-- /snippet -->

`InputDomain.Grid` suits a layer with a kink at zero, so no test step crosses it. Use `InputDomain.Positive` for a layer
that takes a log or a square root. See [test an extension](../systems/training-loop-and-modules.md#test-an-extension).

## 6. Use it in a network

Press **Build**, run **Project > Tools > GodotRL: Generate code**, then press **Build** again. The action reads your
built code and writes a class for your layer into `godot_rl_generated/networks/`, `Prelu` in C# and `RLPrelu` in
GDScript:

<!-- snippet: research_layers.network_build -->
```csharp
protected override void Build()
{
    _hidden = new(16);
    _prelu = new(gain: 1.5f);
}
```
<!-- /snippet -->

<!-- snippet: research_layers.network_forward -->
```csharp
public override Symbol Forward(NetworkInputs inputs) => _prelu.Forward(_hidden.Forward(inputs.Vector));
```
<!-- /snippet -->

The same network in GDScript has the same graph and the same hash:

<!-- snippet: networks_layers.layer_use -->
```gdscript
func _build() -> void:
	hidden = RLLinear.new(16)
	prelu = RLPrelu.new(0.25, 1.5)


func forward(obs: RLInputs) -> RLTensor:
	return prelu.forward(hidden.forward(obs.vector()))
```
<!-- /snippet -->

## 7. Train and export

Give the network to a config as its `Policy`:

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

Train it on eight environments for 16,384 steps with seed 3 (`PpoConfig` is in `GodotRL.Algorithms.Ppo`, `TrainingLoop`
in `GodotRL.Training`):

<!-- snippet: research_layers.train -->
```csharp
var result = TrainingLoop.Run(new LitArmEnv(count: 8), config, totalSteps: 16_384, seed: 3);
```
<!-- /snippet -->

Then write the model:

<!-- snippet: research_layers.export -->
```csharp
result.Policy.Export(path);
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> what is in the model file</summary>

When training ends, GodotRL runs the exported graph on the C# kernels and the training network on the same cases. A
difference is `export.mismatch`.

A `.rlmodel` file is a JSON header and the weights. The header lists the nodes. Yours has `"op": "guide.prelu"`, its
inputs, the settings that differ from their defaults (`"gain": 1.5`) and a `weights` map from each parameter name to its
place in the file.

</details>

## 8. Play it in GDScript

<!-- snippet: research_layers.gd_run -->
```gdscript
var policy := RLPolicy.from_model(RLModel.load_file(path))
var parameters := policy.parameters(observations, rows)
```
<!-- /snippet -->

`from_model()` runs in GDScript, also in the .NET editor. `parameters` holds the numbers the network gives for each row of observations. They match the C# ones to 1e-5.

> [!WARNING]
> Without the GDScript kernel the model still plays in a game with .NET. In any other game the file loads, but
> `model.shared_policy(problems)` returns `null` and adds `inference.no_kernel` to `problems`, naming the node.

## 9. Go down a level: ops

A layer's `Compute` is made of **ops**. An op is one function on tensors with its own backward rule. Its types are in
`GodotRL.Tensors`. To add one, name it:

<!-- snippet: research_layers.op_declare -->
```csharp
public static readonly OpKind Softsign = OpKind.Map("guide.softsign", "Softsign", Forward, Backward, OpTraits.Activation);
```
<!-- /snippet -->

Give the forward function on the CPU:

<!-- snippet: research_layers.op_forward -->
```csharp
static void Forward(ReadOnlySpan<float> x, Span<float> output, in OpArgs args)
{
    for (int i = 0; i < x.Length; i++) output[i] = x[i] / (1f + MathF.Abs(x[i]));
}
```
<!-- /snippet -->

A large tensor is handed over in parts, from several threads at once. So each output may depend only on the input at its own
place, and the function must keep nothing between calls. The same holds for `OpKind.Binary`, the kind with two inputs. An op
that needs the whole tensor, such as a sum, is not a map: build it from the ops there are.

And the backward rule:

<!-- snippet: research_layers.op_backward -->
```csharp
static void Backward(in BackwardContext c, Span<Tensor?> inputGrads) =>
    inputGrads[0] = c.Grad * c.Output.Abs().Affine(-1f, 1f).Square();
```
<!-- /snippet -->

It works on tensors like a built-in op:

<!-- snippet: research_layers.op_use -->
```csharp
var x = Tensor.From([-2f, 0f, 1f], 3);
x.RequiresGrad = true;
var y = x.Map(Softsign);
y.Sum().Backward();
```
<!-- /snippet -->

The kit compares it with a slow reference in `double`:

<!-- snippet: research_layers.op_conformance -->
```csharp
var softsign = new OpCase(Softsign, [[2, 3]], [InputDomain.Smooth],
    inputs => inputs[0].Map(Softsign),
    values => values[0].Select(x => x / (1.0 + Math.Abs(x))).ToArray());
OpConformance.Check(softsign, Tolerance.Gradient);
```
<!-- /snippet -->

An op of your own trains and plays in C#. The GDScript runtime has functions for the built-in ops only, so to play it
there, wrap it in a layer with a GDScript kernel, as `PreluLayer` is.

## 10. Go up a level: action heads

The network gives numbers, not actions. An **action head** turns them into one action. Its types are in `GodotRL.Actions`
(`Catalog` is in `GodotRL.Discovery`, `DiagnosticList` in `GodotRL.Diagnostics`). The built-in heads:

<!-- snippet: research_layers.heads -->
```csharp
var ids = Catalog<ActionHeadKind>.All.Where(head => head.IsBuiltin).Select(head => head.Id);
```
<!-- /snippet -->

`categorical` is for a choice, the two Gaussians for ranges. The algorithm asks for what it needs: PPO needs nothing, and
SAC needs a range head that stays inside its bounds and passes gradients through its sample:

<!-- snippet: research_layers.resolve_heads -->
```csharp
var move = ActionBranch.Discrete("move", 3);
var aim = ActionBranch.Continuous("aim", 2, new ContinuousRange(-2f, 2f));
var forPpo = new ActionSpec(move, aim).ResolveHeads(HeadCaps.None, new DiagnosticList());
var forSac = new ActionSpec(aim).ResolveHeads(HeadCaps.Reparameterized | HeadCaps.Bounded, new DiagnosticList());
```
<!-- /snippet -->

Each head says how many numbers the network must give:

<!-- snippet: research_layers.parameter_sizes -->
```csharp
var choice = ActionBranch.Discrete("move", 5);
var aim = ActionBranch.Continuous("aim", 2, new ContinuousRange(-2f, 2f));
var logits = BuiltinHeads.Categorical.ParameterSource(choice);
var gaussian = BuiltinHeads.Gaussian.ParameterSource(aim);
```
<!-- /snippet -->

A choice of five takes five. Two ranges take four: two means, and two spreads. `gaussian` computes the means from the
observation and learns the spreads as fixed numbers. `tanh_gaussian` computes both from the observation.

To add a head, derive from `ActionHeadKind`; read `GaussianHead` first. You must write `Id`, `Caps`, `ParameterSize`,
`Build` and `Kernel`; override `Label` to name it, and `ParameterSource` only when some numbers are learned as fixed.

- `Build` returns your `IDistribution`, for training: `Sample`, `RSample`, `Mode`, `LogProb`, `Entropy` and
  `WritePreview`.
- `Kernel` returns your `IHeadKernel`, which picks actions without allocating.
- A GDScript twin with the same id extends `RLHeadKernel`
  ([write a head kernel](../systems/behaviors-and-models.md#write-a-head-kernel)).

An action uses your head when `_rl_head_for` of its `RLActionSet` returns the twin
([choose the head of a field](../systems/actions.md#choose-the-head-of-a-field)). In a C# environment, call
`With<YourHead>()` on the `ActionBranch`.

Then check it the way these built-in ones are checked, passing your own head, `Catalog<ActionHeadKind>.Of<YourHead>()`:

<!-- snippet: research_layers.head_conformance -->
```csharp
HeadConformance.Check(BuiltinHeads.Categorical, ActionBranch.Discrete("move", 5), Tolerance.Inference);
HeadConformance.Check(BuiltinHeads.Gaussian, ActionBranch.Continuous("aim", 2, new ContinuousRange(-2f, 2f)), Tolerance.Inference);
```
<!-- /snippet -->

The kit checks the kernel against the distribution, the bounds, the masks, the gradient and the allocations.

## What you see

- The policy with `guide.prelu` pulls the lit arm in at least 90 of 100 episodes. Guessing gets 25.
- The model names the layer by its id, with 16 learned slopes that are no longer 0.25.
- The same file plays in C# and in GDScript with the same numbers.

Not built yet: layers written as ops and turned into ops on export, shapes that change size, and one layer called twice
with the same weights.

## The complete example

<details>
<summary><code>PreluLayer.cs</code></summary>

<!-- snippet: research_layers.layer -->
```csharp
[Layer("guide.prelu", Name = "PReLU", Category = LayerCategory.Dense, Export = LayerExport.Node)]
public sealed class PreluLayer : LayerModule<PreluSettings>
{
    public static readonly ParamSpec Slope = ParamSpec.Other("slope");

    readonly Tensor _slope;

    public PreluLayer(PreluSettings settings, ShapeList inputs) : base(settings)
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

</details>

<details>
<summary><code>PreluKernel.cs</code></summary>

<!-- snippet: research_layers.kernel -->
```csharp
public static class PreluKernel
{
    public static IInferenceKernel Create(PreluSettings settings, KernelContext context) =>
        new Kernel(context.InputSize, settings.Gain, context.Weights(PreluLayer.Slope, context.InputSize));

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

</details>

<details>
<summary><code>prelu_kernel.gd</code></summary>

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

</details>

<details>
<summary><code>PreluNetwork.cs</code> and its GDScript twin</summary>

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

<!-- snippet: research_networks.gd_prelu_network -->
```gdscript
class_name PreluScriptNetwork
extends RLNetwork

var hidden: RLLinear
var prelu: RLPrelu


func _build() -> void:
	hidden = RLLinear.new(16)
	prelu = RLPrelu.new(0.25, 1.5)


func forward(obs: RLInputs) -> RLTensor:
	return prelu.forward(hidden.forward(obs.vector()))
```
<!-- /snippet -->

</details>

<details>
<summary><code>SoftsignOp.cs</code></summary>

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

</details>

---

**Next:** [Networks and layers](../systems/networks-and-layers.md) · [Write an algorithm](write-an-algorithm.md) ·
[Behaviors and models](../systems/behaviors-and-models.md)
