# 3. Networks and layers

In this chapter you write a network in C#, with a module of your own, memory and heads, and see how the plugin turns it
into the graph that trains, is hashed and is saved. Then you write a new kind of layer as new files only, train a policy
that contains it, and run the trained model on both the C# and the GDScript runtime. Last, you look at the two levels
below and above a layer: the tensor ops it is made of, and the action heads that turn the network's output into actions.

A network is code that wires layers. A layer is one step of the computation, such as a linear layer or a normalization.
A weight is a number the network learns. A kernel is the code that runs one layer when a trained model plays, without
training machinery.

The game-dev guide shows the same system from GDScript ([Change the network](../gamedev/10-change-the-network.md)).
Everything here has a GDScript twin: `RLNetwork` for `Network`, `RLModule` for `SymbolModule`, `RLTensor` for `Symbol`,
`RLHeadMap` for `HeadMap`, `RLRename` for `Rename`. A GDScript network and its C# twin trace to the same graph and the
same hash.

## What you'll build

Two things:

- **A scout network** (`ScoutNetwork`). The scout sees a 9×9 terrain map with two channels and a few values. The network
  reads the map with a small convolution, joins it with the values, runs an MLP and a **gated block** (a module of your
  own), and can add an LSTM for memory.
- **A PReLU layer** (`guide.prelu`). PReLU passes a positive number on, and multiplies a negative one by a slope the
  network learns, one slope for each feature. Your version also has a `Gain` that scales the positive side. It is small
  enough to read in one sitting and still needs every part of a layer.

To add a layer, add these files. Nothing else changes: the catalog finds the layer, the compiler finds its settings,
code generation gives it a class in both languages, and the GDScript runtime finds its kernel.

| File | What it is | Reference |
|---|---|---|
| `PreluSettings.cs` | The settings: a record with `[Hyper]` properties. | `LayerNormSettings` |
| `PreluLayer.cs` | The layer: parameters, forward pass, summary. | `LayerNormLayer` |
| `PreluKernel.cs` | The C# kernel that plays a model. | `LayerNormKernel` |
| `prelu_kernel.gd` | The GDScript kernel for web and non-.NET builds. | `norm_kernels.gd` |

The code comes from examples that GodotRL's own tests run: they trace the networks, train with the layer and compare
both runtimes.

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

They are `linear`, `conv1d`, `conv2d`, `max_pool2d`, `flatten`, `concat`, `layer_norm`, `lstm`, `gru`, `map` (an
elementwise op such as `tanh`), `binary` (two inputs, such as `add`) and `constant`. Each has a class of the same name
for network code, generated from its settings record: `Linear`, `Conv2D`, `Lstm` and so on in C#
(`GodotRL.NN.Networks`), and `RLLinear`, `RLConv2D`, `RLLstm` in GDScript. A class takes the layer's output size and
settings, never its input size: that is found when the network is traced.

A network is code: a `Network` makes its layers in `Build()` and wires them in `Forward()`. The algorithm says what the
network must give, in a `PolicyContext`: the observations, the action layout, and the heads it trains (here PPO's
policy and value):

<!-- snippet: research_networks.context -->
```csharp
var actions = new ActionSpec(ActionBranch.Discrete("move", Moves)).ResolveHeads(HeadCaps.None, new DiagnosticList());
var context = new PolicyContext(observations, actions!.Layout, [Std.Heads.Policy, Std.Heads.Value], [], new DiagnosticList());
```
<!-- /snippet -->

`NetworkTracer.Trace` runs `Forward()` once on symbols, not numbers, and records each layer call as a node. The nodes,
with the plugin's heads added after them, are a `NetworkGraph`:

<!-- snippet: research_layers.compile -->
```csharp
var context = new PolicyContext(observation, actions.Layout, [Std.Heads.Policy, Std.Heads.Value], [], new DiagnosticList());
var graph = NetworkTracer.Trace(new MlpNetwork([32, 32], Ops.Tanh), context).Graph;
```
<!-- /snippet -->

The nodes for an MLP of 32 and 32 with a policy and a value head are `actor_torso_layers_0`, `actor_torso_layers_1`,
`policy_move`, `policy`, `critic_torso_layers_0`, `critic_torso_layers_1` and `value`. A node is a layer type plus its
settings. To find the layer type of some settings, ask the catalog:

<!-- snippet: research_layers.layer_of -->
```csharp
var layer = LayerType.Of(new LayerNormSettings());
var report = layer.Analyze(new LayerNormSettings(), ShapeList.Of(16));
```
<!-- /snippet -->

`Analyze` finds the output shape and the number of parameters from the shapes alone, without building anything. The
tracer uses it to check a network before it builds the weights, so a layer that cannot take its input stops the run at
its start, as `layer.bad_input` naming the file and line that made the layer.

### 2. Write a network

<!-- snippet: research_networks.scout_network -->
```csharp
/// <summary>A scout that sees a terrain map and a few values: a conv encoder, a torso, a gated block, then memory.</summary>
public sealed class ScoutNetwork : Network
{
    public static readonly ObservationKey Terrain = ObservationKey.Tensor("terrain", 9, 9, 2);

    public int Hidden { get; init; } = 64;
    public int MemoryUnits { get; init; }

    Sequential _eyes = null!;
    Mlp _torso = null!;
    GatedBlock _gate = null!;
    Lstm? _memory;

    protected override void Build()
    {
        _eyes = new(new Conv2D(8, 3, 3, strideHeight: 2, strideWidth: 2), Act.Relu, new Flatten());
        _torso = new([Hidden, Hidden], Ops.Tanh);
        _gate = new(Hidden);
        _memory = MemoryUnits > 0 ? new Lstm(MemoryUnits) : null;
    }

    public override Symbol Forward(NetworkInputs inputs)
    {
        var seen = _eyes.Forward(inputs[Terrain]);
        var x = _gate.Forward(_torso.Forward(Symbol.Concat(seen, inputs.Vector)));
        return _memory is null ? x : _memory.Forward(x);
    }
}
```
<!-- /snippet -->

- `Build()` makes the layers and keeps them in fields. The fields are the network's parts: the tracer finds every field
  that holds a module (or an array or list of them), so there is nothing to register.
- `Forward()` wires them. `inputs.Vector` is the packed vector of every value observation; `inputs[Terrain]` is the
  tensor observation of that key, the agent's or a sensor's (written under the sensor's name, found by the key alone
  when one sensor writes it). `inputs.Observations()` gives the vector, then the tensors in name order. Only the inputs `Forward()` reads become inputs of the graph.
- `Sequential` runs its parts in order. `Act.Relu` is an activation as a part of a `Sequential`. `Mlp` is a stack of
  linear layers with their activation inside each one.
- `Symbol.Concat` joins symbols; `+`, `-`, `*`, `/`, `Relu()`, `Tanh()`, `Sigmoid()`, `Map(op)` and `Flatten()` record
  ops.
- The settings (`Hidden`, `MemoryUnits`) are plain properties. `Build()` reads them, and an `if` on them is fine: it
  changes what is recorded. With `MemoryUnits = 32` the graph has an `lstm` node, `actor_memory`, whose state is 64
  numbers (the LSTM's hidden and cell values), and the run trains on sequences.

Trace it with the context of step 1:

<!-- snippet: research_networks.trace -->
```csharp
TracedNetwork traced = NetworkTracer.Trace(new ScoutNetwork(), context);
NetworkGraph graph = traced.Graph;
```
<!-- /snippet -->

The actor's nodes are `actor_eyes_layers_0`, `actor_eyes_layers_1`, `actor_eyes_layers_2`, `actor_concat_0`,
`actor_torso_layers_0`, `actor_torso_layers_1`, `actor_gate_score`, `actor_gate_sigmoid_0`, `actor_gate_mul_0`, then
the plugin's `policy_move` and `policy`. The critic has the same body under `critic_`, then `value`. The shapes come from
the observations: the convolution turns the 9×9×2 map into 4×4×8 with 152 parameters, and the concatenation is 132 wide
(128 from the map, 4 values).

A network for the Inspector is an `RLCsNetwork`, a Godot resource with the same members (`Build`, `Forward`, `Heads`,
`Renames`) and an exported `Sharing`. Give it `[GlobalClass]` and it shows in a behavior's **Network** field
([Change the network](../gamedev/10-change-the-network.md#the-same-network-in-c)).

### 3. Write a module

A module of your own is a `SymbolModule`: one input, one output, its parts in fields as in a network.

<!-- snippet: research_networks.gated_block -->
```csharp
public sealed class GatedBlock(int width) : SymbolModule
{
    Linear _score = null!;

    protected override void Build() => _score = new(width);

    protected override Symbol Compute(Symbol x) => x * _score.Forward(x).Sigmoid();
}
```
<!-- /snippet -->

Write `Compute`; callers call `Forward`, which runs `Compute` in the module's scope. That is why the ops it records are
named under the module: in `ScoutNetwork` the block is the field `_gate`, so its nodes are `gate.score`,
`gate.sigmoid_0` and `gate.mul_0`. A module can hold other modules, to any depth.

### 4. Know how nodes are named

A node's name is its path in the network's code, so a GDScript network and its C# twin name everything the same:

- A part's path is its parent's path, a `.`, then its field name in snake case. In C# a leading `_` is dropped, so
  `_torso` and `Torso` are both `torso`.
- A list entry adds its index: `eyes.layers.2`. `Sequential` and `Mlp` keep their parts in a list named `layers`.
- An op gets the name of the op and a count in its module's scope: `concat_0`, `relu_0`, `gate.mul_0`.
- The node id is the stream and the path joined by `_`: `actor` and `torso.layers.0` make `actor_torso_layers_0`.
- The graph's inputs are named by their observation keys (`vector`, `terrain`), and `action` for a Q critic's action.
- The plugin's heads keep fixed names: `policy` (with `policy_<branch>` parts), `value`, `q`, `q2`.

The path is also the name of the layer's weights in a model file, which is why renaming a field needs a rename
(step 9).

### 5. Know what Forward() cannot do

`Forward()` runs once, before training, on symbols that hold no numbers. So it cannot decide anything on a value:

<!-- snippet: research_networks.data_branch -->
```csharp
public override Symbol Forward(NetworkInputs inputs)
{
    var x = _torso.Forward(inputs.Vector);
    return x ? _careful.Forward(x) : x;
}
```
<!-- /snippet -->

Using a symbol as a condition throws `network.data_branch` at the trace, before any weight exists. Math on a symbol is
its methods, named after the ops as `torch.Tensor` names them: `Abs`, `Clamp(low, high)`, `Exp`, `Log`, `Sqrt`,
`Square`, `Pow(exponent)`, `Affine(scale, shift)`, the activations (`Relu`, `Tanh`, `Sigmoid`, `Gelu`, `Silu`,
`Identity`), and with a second symbol `Add`, `Sub`, `Mul`, `Div` (also `+ - * /`), `Minimum` and `Maximum`. Each is one
`map` or `binary` node, so it trains, exports and runs on the GDScript runtime; a choice by value becomes math:

<!-- snippet: research_networks.tensor_methods -->
```csharp
public override Symbol Forward(NetworkInputs inputs)
{
    var x = _torso.Forward(inputs.Vector);
    var bounded = _careful.Forward(x).Clamp(-1f, 1f);
    return bounded.Abs().Maximum(x);
}
```
<!-- /snippet -->

There is one method per elementwise and binary op of the catalog (`Ops`), and a test keeps it so; `Map(op)` and
`Map(MapSettings)` reach an op by its kind. `Math.Abs(x)` does not compile on a symbol. GDScript's `RLTensor` has the
same methods in snake case (`x.abs()`, `x.clamp(-1.0, 1.0)`); its number functions (`abs(x)`) stop the script with
`network.script_error`, whose message names the method. The other mistakes a trace finds:

| Code | What happened |
|---|---|
| `network.data_branch` | A symbol was used as a condition or a number. Branch on settings only. |
| `network.layer_called_twice` | One layer was called twice in one stream. Each call is one node with its own weights; make a second layer (weights are never shared). |
| `network.not_traced` | A layer was used outside `Forward()` or `Heads()`, or a symbol came from another trace. |
| `network.no_action` | `inputs.Action` was read in a stream with no action. Check `inputs.HasAction` first. |
| `network.missing_head` | The graph lacks a head the algorithm trains. |
| `layer.bad_input` | A layer cannot take its input shape (a kernel larger than the map, a flat layer given an image). |

Each names the module path and the file and line of the call.

### 6. Share a body, or keep them apart

`Sharing` decides how many times `Forward()` is traced. Each trace is a **stream**, with weights of its own:

<!-- snippet: research_networks.sharing -->
```csharp
var shared = NetworkTracer.Trace(new ScoutNetwork { Sharing = Sharing.Shared }, context).Graph;
var separate = NetworkTracer.Trace(new ScoutNetwork { Sharing = Sharing.Separate }, context).Graph;
```
<!-- /snippet -->

- `Shared`: one stream, `shared`. The policy and the value read the same body.
- `Separate` (the default): two streams, `actor` and `critic`, from the same code.
- `PerHead`: the actor, and one stream for each critic head, named after it.

A head that reads the action, such as SAC's Q critics, always gets a stream of its own. In that stream
`inputs.HasAction` is true and `inputs.Action` is the action. A network does not have to read it:

<!-- snippet: research_networks.ignores_action -->
```csharp
/// <summary>A torso that never reads the action, also under a Q head: the plugin joins the action before the head.</summary>
public sealed class VectorOnlyNetwork : Network
{
    Mlp _torso = null!;

    protected override void Build() => _torso = new([64, 64], Ops.Relu);

    public override Symbol Forward(NetworkInputs inputs) => _torso.Forward(inputs.Vector);
}
```
<!-- /snippet -->

<!-- snippet: research_networks.sac_context -->
```csharp
var actions = new ActionSpec(ActionBranch.Continuous("aim", 2, new ContinuousRange(-1f, 1f))).ResolveHeads(HeadCaps.Reparameterized | HeadCaps.Bounded, new DiagnosticList());
var context = new PolicyContext(observations, actions!.Layout, [Std.Heads.Policy, Std.Heads.Q, Sac.Q2], [], new DiagnosticList());
var graph = NetworkTracer.Trace(new VectorOnlyNetwork { Sharing = Sharing.PerHead }, context).Graph;
```
<!-- /snippet -->

The streams are `actor`, `q` and `q2`. Because `VectorOnlyNetwork` never read the action, the plugin joins it to the
features before each Q head: the `q` stream is `q_torso_layers_0`, `q_torso_layers_1`, `q_join` (the features and the
action) and `q`. `MlpNetwork` reads the action itself, at its input (`q_concat_0` joins `vector` and `action`), so it gets
no join.

### 7. Make the heads yourself

By default `Forward()` gives features and the plugin adds a head for each output the algorithm trains. Override `Heads`
to make them yourself:

<!-- snippet: research_networks.heads -->
```csharp
Mlp _torso = null!;
Linear _policy = null!;
Sequential _value = null!;

protected override void Build()
{
    _torso = new([64], Ops.Tanh);
    _policy = new(moves);
    _value = new(new Linear(32, Ops.Tanh), new Linear(1));
}

public override Symbol Forward(NetworkInputs inputs) => _torso.Forward(inputs.Vector);

public override HeadMap Heads(NetworkInputs inputs)
{
    var body = Forward(inputs);
    return new HeadMap()
        .Set(Std.Heads.Policy, _policy.Forward(body))
        .Set(Std.Heads.Value, _value.Forward(body));
}
```
<!-- /snippet -->

`Std.Heads` holds the heads the built-in algorithms share (`Policy`, `Value`, `Q`); SAC's second critic is `Sac.Q2`.
GDScript's `RLStd.Heads` holds all four (`POLICY`, `VALUE`, `Q`, `Q2`) as typed `RLHead` keys, and `RLOp` holds each op
as a typed `RLOpKind` (`RLOp.RELU`), the twins of `Head` and `OpKind`. The policy head gives the numbers the action heads read (one per choice for a categorical branch, step 18).

A network with heads of its own is traced once, as the `shared` stream, whatever its `Sharing`. Each node's branch comes
from the heads that read it: the torso, read by both, is `Shared`; `shared_policy` is `Actor`; the value layers are
`Critic`. The graph records `Sharing.Shared` when some node is read by both branches, else `Sharing.Separate`. The
layers that make each head (walking back from it through ops, and only while they feed that head alone) start with the
head's small gain, as the plugin's heads do.

### 8. Read the stored form and its hash

The `NetworkGraph` is what the plugin keeps: the inputs with their shapes, the nodes in a fixed order (depth first from
the outputs, so the order a script calls things in does not matter), each with its layer id, settings and inputs, and the
outputs by head. Each node also has a `NodeInfo`: its path, stream, part (`Body`, `Head` or `Preprocessing`), branch and
the source line that made it. A model file stores this graph, and the editor's network view draws it.

Two hashes come from it:

<!-- snippet: research_networks.hash -->
```csharp
string networkHash = graph.Hash();
string signatureHash = GraphPolicy.Exported(graph).Hash();
```
<!-- /snippet -->

- `graph.Hash()` hashes the graph without its `NodeInfo`, so moving a line in the script changes nothing. The same code
  gives the same hash in both languages. A different setting (`Hidden = 32`) gives a different hash.
- `GraphPolicy.Exported(graph).Hash()` hashes what a model plays: the actor's nodes and the policy, without the critic.
  This is `signature.network` in a model's signature, checked when a model is loaded, a run is resumed or a worker
  joins a run.

### 9. Rename a part without losing its weights

A rename map says where a part was before:

<!-- snippet: research_networks.renames -->
```csharp
public override IEnumerable<Rename> Renames() => [Rename.Of("body", _torso)];
```
<!-- /snippet -->

`Rename.Of("body", _torso)`: what was saved under `body` is now the module in `_torso`, with everything under it. The old
side is a path, because nothing in the code has that name any more. The new side is the module, so it cannot go out of
date. The renames come back with the trace (`traced.Renames`) and apply when a saved graph is matched:

<!-- snippet: research_networks.match -->
```csharp
var diagnostics = new DiagnosticList();
RenamedGraph? match = new NetworkRenames(traced.Graph, traced.Renames, traced.Language).Match(saved, diagnostics);
```
<!-- /snippet -->

`Match` moves the saved ids (`actor_body_layers_0` becomes `actor_torso_layers_0`, and its weights with it), then the
two graphs must be equal node for node. Without the rename it returns null and reports `signature.network`, listing the
paths on each side and the rename that would fix it, written in the script's language (`traced.Language`: `Rename.Of`
for C#, `RLRename.of` for GDScript). A rename that matches nothing saved is the warning `network.stale_rename`.

The renames are a history. A path one rename moved moves on while a later rename names it, until it is a path of today's
network: with `Rename.Of("body", _torso)` and `Rename.Of("torso.layers.2", _memory)`, a run saved before both resumes, its
`body.layers.2` now `memory`. Renames apply where a saved trained network is read: a run's checkpoint, when it resumes.
A model file needs none, because it carries its own graph, and workers trace today's script as the learner does.

What each hash covers: `graph.Hash()` is the whole trained network (every stream and head), saved with each checkpoint,
so resuming refuses a run whose critic changed. `GraphPolicy.Exported(graph).Hash()` is what a model plays (the exported
heads and the nodes they read): the model's `signature.network`, which is the same for two networks that differ only in
their critics.

### 10. Give the network to an algorithm

<!-- snippet: research_networks.config -->
```csharp
var config = new PpoConfig { Policy = new ScoutNetwork { MemoryUnits = 32 }, SequenceLength = 8 };
```
<!-- /snippet -->

An algorithm takes its network from the config's `Policy`, else from the behavior's **Network** field, else its own
default (PPO's is `MlpNetwork([64, 64], Ops.Tanh)` with the actor and critic apart). A network with memory trains on
chunks of `SequenceLength` consecutive steps of one agent. SAC has no memory: a network with an LSTM stops a SAC run with
`algorithm.no_memory`.

### 11. Write the settings

Settings are a record of `[Hyper]` properties, like an algorithm config. Their names, in snake_case, become the keys of
the node in the model file.

<!-- snippet: research_layers.settings -->
```csharp
public sealed record PreluSettings(
    [property: Hyper(Min = 0, Max = 1, Help = "The slope every feature starts with below zero.")] float InitialSlope = 0.25f,
    [property: Hyper(Min = 0, SoftMax = 4, Help = "Multiplies the positive side.")] float Gain = 1f) : LayerSettings;
```
<!-- /snippet -->

### 12. Write the layer

A layer derives from `LayerModule<TSettings>` and carries a `[Layer]` attribute:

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
  backward pass for a layer. The tensor operations are the ops of step 17.
- `Summary` is the short text the editor shows for the node. `Kernel` makes the C# inference kernel.

### 13. Write the C# kernel

Training runs a layer on tensors with autograd. A model that plays runs it again on a kernel: plain loops over spans,
with no tensors and no allocation per decision. The kernel gets the weights by their `ParamSpec`.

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

`KernelContext` holds the node's input shapes and `Weights(spec, count)`, which reports a diagnostic if the file holds a
different count.

### 14. Write the GDScript kernel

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

The parameter name is written twice, once as the `ParamSpec` and once as a constant. A test (step 15) compares the two
runtimes, so a mismatch fails there.

### 15. Check the layer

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

### 16. Train with it and export the model

**Generate code** gives every layer a class for network code, from its settings record: `Prelu` in
C# and `RLPrelu` in GDScript, both in `godot_rl_generated/networks/`. The short name is the one network code uses, so
the module that computes a layer ends in `Layer` (`PreluLayer`, and the built-in `LinearLayer`, `Conv2DLayer`, …): a
file can use both namespaces without a clash. Use it in a network:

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

The same network in GDScript, with the generated `RLPrelu`, traces to the same graph and the same hash:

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

Give the C# network to a config:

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

### 17. Go down a level: ops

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
trains and plays on the C# runtime. To play it on GDScript, wrap it in a layer with a GDScript kernel, as `PreluLayer` does.

### 18. Go up a level: action heads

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
var move = ActionBranch.Discrete("move", 3);
var aim = ActionBranch.Continuous("aim", 2, new ContinuousRange(-2f, 2f));
var forPpo = new ActionSpec(move, aim).ResolveHeads(HeadCaps.None, new DiagnosticList());
var forSac = new ActionSpec(aim).ResolveHeads(HeadCaps.Reparameterized | HeadCaps.Bounded, new DiagnosticList());
```
<!-- /snippet -->

A head says how many numbers the network must produce for its branch. A categorical head wants one per choice. A Gaussian
head wants a mean per value from the torso and a learned log standard deviation per value that does not depend on the
observation:

<!-- snippet: research_layers.parameter_sizes -->
```csharp
var choice = ActionBranch.Discrete("move", 5);
var aim = ActionBranch.Continuous("aim", 2, new ContinuousRange(-2f, 2f));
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
HeadConformance.Check(BuiltinHeads.Gaussian, ActionBranch.Continuous("aim", 2, new ContinuousRange(-2f, 2f)), Tolerance.Inference);
```
<!-- /snippet -->

## What you see

- A network written in C# or GDScript traces to a graph whose nodes are named by their path in the code, with its
  shapes and parameter counts found before any weight exists.
- A mistake in `Forward()` stops the run at its start, with its code and the line that made it.
- A policy that contains `guide.prelu` trains and plays like any other. The run's model file names the layer by its id.
- The same `.rlmodel` plays on the C# runtime and on the GDScript runtime with the same numbers.
- A layer with no GDScript kernel still plays in C#. In GDScript the model file loads, but `model.shared_policy(problems)`
  returns `null` and fills `problems` with `inference.no_kernel`, naming the node it cannot run
  ([Models and inference](08-models-and-inference.md#3-play-a-model-in-gdscript) shows the call).

Planned, and not covered here: layers that are written as ops and lowered on export, variable-size observation shapes,
and one layer called twice with shared weights.

## Next

- [Observations and values](04-observations-and-values.md): add a kind of value an agent can observe.
- [Writing an algorithm](02-algorithms.md): the algorithms that train these networks, and the heads they ask for.
- [Change the network](../gamedev/10-change-the-network.md): the same networks from GDScript, and the editor's network
  view.
