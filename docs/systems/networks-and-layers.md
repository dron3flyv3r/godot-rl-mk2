# Networks and layers

A **network** turns what the agent sees into what it does. GodotRL gives you one that fits most games; write your own
when you need another shape.

<!-- snippet: networks.coin_network -->
```gdscript
class_name CoinNetwork
extends RLNetwork

@export var width := 32

var torso: RLMlp


func _build() -> void:
	torso = RLMlp.new([width, width], RLOp.TANH)


func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(obs.vector())
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [make the default bigger](#make-the-default-network-bigger) · [write your own](#write-your-own-network) · [share layers](#let-the-actor-and-the-critic-share-layers) · [remember](#give-it-memory) · [read images](#read-images) · [choose one for a grid or a camera](#choose-a-network-for-a-grid-or-a-camera)
- **Advanced:** [make the heads](#make-the-heads-yourself) · [group layers](#group-layers-into-a-module) · [do math](#do-math-on-values) · [use C#](#write-the-network-in-c) · [see the graph](#see-what-your-network-became) · [weights per part](#know-which-parts-have-weights-of-their-own) · [in an algorithm](#give-a-network-to-an-algorithm) · [add a layer](#add-a-layer-of-your-own) · [rename](#rename-a-layer-without-losing-a-run)
- **Fix a problem:** [`if` on a value](#the-network-cannot-look-at-a-value) · [`abs(x)` stops](#a-number-function-stops-the-script) · [wrong input size](#a-layer-cannot-take-its-input) · [other messages](#other-messages)
- **Look up:** [reference](#reference) · [the complete examples](#the-complete-examples)

---

# Basic

A **layer** is one step of a network: it takes a list of numbers and gives another. A **weight** is one number a layer
learns. More weights can learn more, and train slower.

## Make the default network bigger

Select your behavior file, click its **Network** field, pick **New RLMlpNetwork**, and change its settings:

```text
coin_chaser.tres (RLBehavior)
└── Network: RLMlpNetwork
    ├── Hidden Layers: [128, 128]
    └── Activation: relu
```

An empty **Network** field means the default of your [algorithm](algorithms.md), the method that trains the agent. `RLMlpNetwork` with its own defaults is the same network
as the one of PPO and A2C.

- **Hidden Layers** is the size of each layer, in order. The default is `[64, 64]`.
- **Activation** is a small function after each layer that lets it learn curves. The default is `tanh`.
- **Memory Units** adds [memory](#give-it-memory). 0 is none.
- **Sharing** decides [what the actor and the critic share](#let-the-actor-and-the-critic-share-layers).

The card under the field says how many weights the network has, and **Show network** draws it.

SAC's default is already bigger: `[256, 256]`, `relu` and **Sharing** `PER_HEAD`. With SAC, set **Hidden Layers** to
`[256, 256]` or more, **Activation** to `relu` and **Sharing** to `PER_HEAD`.

> [!NOTE]
> Start small. A bigger network makes every update slower. An **update** is one round of learning: the weights change
> from the steps collected since the last one.

## Write your own network

Make a script that extends `RLNetwork`, with its settings and layers as variables:

<!-- snippet: networks_layers.header -->
```gdscript
class_name CoinNetwork
extends RLNetwork

@export var width := 32

var torso: RLMlp
```
<!-- /snippet -->

Make the layers in `_build()` and connect them in `forward()`:

<!-- snippet: networks_layers.smallest -->
```gdscript
func _build() -> void:
	torso = RLMlp.new([width, width], RLOp.TANH)


func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(obs.vector())
```
<!-- /snippet -->

Then click the behavior's **Network** field and pick **New CoinNetwork**. `obs.vector()` is every number your agent
observes. You give each layer its output size only, and GodotRL adds the last layers that pick the actions.

An `@export` variable shows in the Inspector, like on any resource. The name of a layer's variable becomes the name of
its weights in the model.

<details>
<summary><b>Read more:</b> what <code>forward()</code> really does</summary>

`_build()` and `forward()` do not run at every decision. They run when the network is read, before training and when
the editor draws its card, on stand-in values that record which layer reads which. What they record is the network.
Each time it is read, they run once for each part with layers of its own: by default once for the actor and once for the
critic. So it can branch on the network's settings (`if memory_units > 0:`), which
are known, but never on a value, because there is none yet.

</details>

## Let the actor and the critic share layers

While it trains, a network has two parts. The **actor** picks the actions. The **critic** guesses how much reward is
still to come, which shows training whether an action went better than expected. By default each has its own layers.

To give them one set, change **Sharing** in the Inspector, or in code:

<!-- snippet: networks_layers.share -->
```gdscript
var network := CoinNetwork.new()
network.sharing = RLNetwork.RLSharing.SHARED
```
<!-- /snippet -->

`SHARED` saves weights, but both parts then pull the same ones two ways, which often trains worse. Keep `SEPARATE`
unless you have a reason. `PER_HEAD` also gives each critic output its own layers. Only the actor is saved in the model.

## Give it memory

A network without memory sees only the present decision. If the agent must remember something it saw earlier, end with
a memory layer:

<!-- snippet: networks_layers.memory -->
```gdscript
func _build() -> void:
	torso = RLLinear.new(32, RLOp.TANH)
	memory = RLGru.new(32)


func forward(obs: RLInputs) -> RLTensor:
	return memory.forward(torso.forward(obs.vector()))
```
<!-- /snippet -->

`RLGru` keeps numbers from one decision to the next and learns what to keep. `RLLstm` does the same with twice the
state. In `RLMlpNetwork`, set **Memory Units** instead (it uses an LSTM).

Each agent has its own memory, cleared when an episode begins. You write nothing else.

> [!WARNING]
> SAC cannot train a network with memory. Use PPO or A2C.

<details>
<summary><b>Read more:</b> when to leave memory out</summary>

Memory makes training slower. When the past fits in an observation (the last four positions, say), write it there
instead.

PPO and A2C train memory on runs of consecutive decisions. Their **Sequence Length** setting (16 by default) is how long
a run is.

</details>

## Read images

A [tensor or image observation](observations.md#give-it-a-map) is a grid, such as a small map, a
[grid sensor or a camera](sensors.md#add-a-grid-sensor). It has its own key:

<!-- snippet: networks.radar_key -->
```gdscript
static var RADAR := RLObservationKey.tensor(&"radar", PackedInt32Array([CELLS, CELLS, 1]), 0.0, 1.0)
```
<!-- /snippet -->

The ready network **RLConvNetwork** reads every grid with image layers. Pick it in the **Network** field and there is
nothing to write. It has the settings of `RLMlpNetwork` plus **Conv Channels**, **Conv Kernel**, **Conv Stride** and
**Conv Activation**.

In your own network, make the image layers, then flatten them into one row:

<!-- snippet: networks_layers.image_layers -->
```gdscript
func _build() -> void:
	var look := RLConv2D.new(8, 3, 3, 2, 2)
	eyes = RLSequential.new([look, RLActivation.relu(), RLFlatten.new()])
	torso = RLMlp.new([32, 32])
```
<!-- /snippet -->

Read the grid with `obs.tensor()`, and join what the layers saw with the other values:

<!-- snippet: networks_layers.join -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var seen := eyes.forward(obs.tensor(RadarCoinAgent.RADAR))
	var joined := RLTensor.concat([seen, obs.vector()])
	return torso.forward(joined)
```
<!-- /snippet -->

`RLConv2D.new(8, 3, 3, 2, 2)` learns 8 patterns with a window of 3 by 3 cells that moves 2 cells at a time.

A grid or camera sensor makes its key itself. Make one with the same name, `cells` for a grid and `picture` for a camera, to read
it in your network:

<!-- snippet: networks_layers.sensor_picture -->
```gdscript
static var CELLS := RLObservationKey.image(&"cells", 9, 9, 2)


func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(eyes.forward(obs.tensor(CELLS)))
```
<!-- /snippet -->

> [!NOTE]
> `RLMlpNetwork` also accepts a grid, but lays it out flat and loses which cells are next to each other.

## Choose a network for a grid or a camera

For a grid sensor, pick **RLConvNetwork** and leave its settings as they are:

```text
mouse.tres (RLBehavior)
└── Network: RLConvNetwork
    ├── Conv Channels: [16, 32]
    └── Hidden Layers: [64, 64]
```

With these settings, an agent that saw only a 9 by 9 grid learned to walk to a coin and around a trap in 30,000 steps.

For a camera, add a third image layer:

```text
mouse.tres (RLBehavior)
└── Network: RLConvNetwork
    ├── Conv Channels: [16, 32, 32]
    └── Hidden Layers: [64, 64]
```

One more layer makes this network smaller. Each image layer halves the picture's sides, so less is left for the hidden layers
to read, and that is where the weights are. For a 64 by 64 color picture the card says about 940,000 weights with two image
layers, and about 240,000 with three. A 9 by 9 grid with two groups needs about 23,000.

> [!NOTE]
> These are sizes to start from. Make the network bigger only when the agent stops improving too early.

<details>
<summary><b>Read more:</b> the smallest grid, and what else to change</summary>

With the default **Conv Kernel** 3 and **Conv Stride** 2, two image layers need a grid of at least 7 by 7. A smaller one
stops with `layer.bad_input`. Use one layer (`[16]`) or a stride of 1 for it.

By default the actor and the critic each learn to see. For a camera, try **Sharing** `SHARED`: learning then took a little
over half the time ([what images cost](../guides/train-faster.md#make-pictures-cheap)). They may also hold each other back,
so compare the rewards.

SAC's own default network has no image layers. Pick `RLConvNetwork` there too.

</details>

---

# Advanced

A network script makes a graph of nodes. The script only runs to build that graph, so the graph is what trains, what
the model file holds and what plays. Each node is named by its path in your code, such as `torso.layers.0`.

<details>
<summary><b>Read more:</b> how nodes are named</summary>

- A part's path is its parent's path, a `.`, then its variable or field name in snake case. In C# a leading `_` is
  dropped, so `_torso` and `Torso` are both `torso`.
- A list entry adds its index: `eyes.layers.2`. `Sequential` and `Mlp` keep their parts in a list named `layers`.
- A math step gets the name of the op and a count in its module: `concat_0`, `block.add_0`.
- The node's id is its stream and path joined by `_`: `actor_torso_layers_0`. A **stream** is one run of `forward()` with
  weights of its own.
- The graph's inputs are named by their observation keys (`vector`, `terrain`), and `action` for a Q head's action.
- The heads GodotRL adds keep fixed names: `policy` (with `policy_<branch>` parts), `value`, `q`, `q2`.

</details>

## Make the heads yourself

A **head** is one output the algorithm asks the network for. By default GodotRL puts them on what `forward()` returns.
Make a layer for each head:

<!-- snippet: networks_layers.head_layers -->
```gdscript
func _build() -> void:
	torso = RLMlp.new([32], RLOp.TANH)
	choose = RLLinear.new(MOVES)
	judge = RLSequential.new([RLLinear.new(16, RLOp.TANH), RLLinear.new(1)])
```
<!-- /snippet -->

Then override `_heads()` to connect them:

<!-- snippet: networks_layers.heads -->
```gdscript
func _heads(obs: RLInputs) -> RLHeadMap:
	var body := forward(obs)
	var policy := choose.forward(body)
	var value := judge.forward(body)
	return RLHeadMap.new().set_head(RLStd.RLHeads.POLICY, policy).set_head(RLStd.RLHeads.VALUE, value)
```
<!-- /snippet -->

Here `torso` is shared, `choose` belongs to the policy and `judge` to the value. `forward()` is now only what
`_heads()` calls, and **Sharing** no longer applies.

- PPO and A2C need `POLICY` and `VALUE`. SAC needs `POLICY`, `Q` and `Q2`, and its Q heads read `obs.action()`.
- The policy head gives exactly the numbers the actions need: one for each option of a choice, two for a toggle
  (off and on) and two for each range value (its middle and its spread). A choice of 5 and one range need 7.
- The value and Q heads give one number each.

`RLStd.RLHeads` holds the four heads as typed keys (`POLICY`, `VALUE`, `Q`, `Q2`).

<details>
<summary><b>Read more:</b> what heads of your own change</summary>

`forward()` then runs once, as the `shared` stream. A layer read by both the policy and the value counts as shared, one
read by the policy alone as the actor's, and one read by the value alone as the critic's. The layers that feed one head
only start with that head's small weights, as GodotRL's own heads do. The graph records `Sharing.Shared` when some node
is read by both the policy and the value, else `Sharing.Separate`.

In C#, `Std.Heads` holds `Policy`, `Value` and `Q`, and SAC's second critic is `Sac.Q2`.

</details>

## Group layers into a module

A module has one input and one output. Extend `RLModule`:

<!-- snippet: networks_layers.block -->
```gdscript
class_name ShortcutBlock
extends RLModule

var line: RLLinear


func _build() -> void:
	line = RLLinear.new(32, RLOp.TANH)


func forward(x: RLTensor) -> RLTensor:
	return x.add(line.forward(x))
```
<!-- /snippet -->

Use it like a layer:

<!-- snippet: networks_layers.use_block -->
```gdscript
func _build() -> void:
	torso = RLLinear.new(32, RLOp.TANH)
	block = ShortcutBlock.new()


func forward(obs: RLInputs) -> RLTensor:
	return block.forward(torso.forward(obs.vector()))
```
<!-- /snippet -->

`x.add(...)` adds what came in back to what the layer computed, so the two widths must match. The nodes are named
under the module: `block.line`, `block.add_0`. Arguments of a module go to its `_init()`; its layers are still made in
`_build()`. An `Array` of modules works too.

`RLSequential.new([...])` and `RLMlp.new([...])` are modules of this kind that come ready.

## Do math on values

A value in `forward()` has methods named as in PyTorch, and no numbers in it. Here two ways through the network are
added and the sum is kept between -1 and 1:

<!-- snippet: networks_layers.math -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var short_way := quick.forward(obs.vector())
	var long_way := deep.forward(obs.vector())
	return short_way.add(long_way).clamp(-1.0, 1.0)
```
<!-- /snippet -->

Each call is one step of the network, so it trains and plays in every build. `RLTensor.concat([a, b])` joins values.
The full list is in the [reference](#values).

In C# a value is a `Symbol`, with the same methods in PascalCase:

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

<details>
<summary><b>Read more:</b> the math a symbol knows</summary>

`Abs`, `Clamp`, `Exp`, `Log`, `Sqrt`, `Square`, `Pow`, `Affine(scale, shift)`, the activations (`Relu`, `Tanh`,
`Sigmoid`, `Gelu`, `Silu`, `Identity`), and with a second value `Add`, `Sub`, `Mul`, `Div` (also `+ - * /`), `Minimum`
and `Maximum`. `Map(op)` takes an op by its kind, `Flatten()` lays a grid flat and `Symbol.Concat` joins. `Math.Abs(x)`
does not compile on a symbol.

</details>

## Write the network in C#

Extend `RLCsNetwork`, and override `Build` and `Forward`:

<!-- snippet: networks_layers.csharp -->
```csharp
[GlobalClass]
public partial class TinyCoinNetworkCs : RLCsNetwork
{
    Mlp _torso = null!;

    public override void Build() => _torso = new([32, 32], Ops.Tanh);

    public override Symbol Forward(NetworkInputs obs) => _torso.Forward(obs.Vector);
}
```
<!-- /snippet -->

`[GlobalClass]` puts it in the **Network** field's list after a **Build**. `[Export]` properties are its settings. The
layer classes have the GDScript names without `RL` (`Linear`, `Conv2D`, `Gru`), in `GodotRL.NN.Networks`. A field's
leading `_` is dropped, so this is the same network as `CoinNetwork`: same weight names, same hash.

A module in C# extends `SymbolModule` and overrides `Compute`:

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

You write `Compute`, and callers call `Forward`, which names the nodes under the module. A module can hold modules.
Use one by making it in `Build` and calling its `Forward`:

<!-- snippet: networks_layers.use_gated -->
```csharp
Linear _torso = null!;
GatedBlock _gate = null!;

public override void Build()
{
    _torso = new(32, Ops.Tanh);
    _gate = new GatedBlock(32);
}

public override Symbol Forward(NetworkInputs obs) => _gate.Forward(_torso.Forward(obs.Vector));
```
<!-- /snippet -->

### Read a map in C#

A tensor observation is read by its key. Here a scout sees a 9 by 9 map with two channels, and a few values:

<!-- snippet: research_networks.scout_fields -->
```csharp
public static readonly ObservationKey Terrain = ObservationKey.Tensor("terrain", 9, 9, 2);

public int Hidden { get; init; } = 64;
public int MemoryUnits { get; init; }

Sequential _eyes = null!;
Mlp _torso = null!;
GatedBlock _gate = null!;
Lstm? _memory;
```
<!-- /snippet -->

<!-- snippet: research_networks.scout_build -->
```csharp
protected override void Build()
{
    _eyes = new(new Conv2D(8, 3, 3, strideHeight: 2, strideWidth: 2), Act.Relu, new Flatten());
    _torso = new([Hidden, Hidden], Ops.Tanh);
    _gate = new(Hidden);
    _memory = MemoryUnits > 0 ? new Lstm(MemoryUnits) : null;
}
```
<!-- /snippet -->

<!-- snippet: research_networks.scout_forward -->
```csharp
public override Symbol Forward(NetworkInputs inputs)
{
    var seen = _eyes.Forward(inputs[Terrain]);
    var x = _gate.Forward(_torso.Forward(Symbol.Concat(seen, inputs.Vector)));
    return _memory is null ? x : _memory.Forward(x);
}
```
<!-- /snippet -->

The layers are found through the fields that hold them, also in an array or a list, so there is nothing to register.
`Sequential` runs its parts in order, `Act.Relu` is an activation as a part of it, and `Mlp` is a stack of linear layers.
`inputs.Vector` is every value observation in one row. `inputs[Terrain]` is the map of that key, the agent's or a
sensor's. `inputs.Observations()` gives the row, then the maps in name order. Only what `Forward` reads becomes an input
of the network.

<details>
<summary><b>Read more:</b> the shapes of this network</summary>

The image layer turns the 9 by 9 by 2 map into 4 by 4 by 8, with 152 weights. Joined with 4 values it is 132 numbers
wide. With `MemoryUnits = 32` there is one more node, `actor_memory`, which keeps 64 numbers between decisions.

</details>

A behavior takes a C# network as an `RLCsNetwork` resource. The plain `Network` class, as here, is for code that
[trains without Godot](training-loop-and-modules.md#train-without-godot).

### Make the heads in C#

Heads of your own go in `Heads`, and their layers are made in `Build`:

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

## See what your network became

`NetworkTracer.Trace` runs `Forward` once on stand-in values and records a graph. It needs to know what the algorithm
asks for: the observations, the actions and the heads.

<!-- snippet: research_networks.context -->
```csharp
var actions = new ActionSpec(ActionBranch.Discrete("move", Moves)).ResolveHeads(HeadCaps.None, new DiagnosticList());
var context = new PolicyContext(observations, actions!.Layout, [Std.Heads.Policy, Std.Heads.Value], [], new DiagnosticList());
```
<!-- /snippet -->

<!-- snippet: research_networks.trace -->
```csharp
TracedNetwork traced = NetworkTracer.Trace(new ScoutNetwork(), context);
NetworkGraph graph = traced.Graph;
```
<!-- /snippet -->

The graph lists the inputs, the nodes and the outputs by head. It is what a model file stores and the editor draws.

<!-- snippet: research_networks.hash -->
```csharp
string networkHash = graph.Hash();
string signatureHash = GraphPolicy.Exported(graph).Hash();
```
<!-- /snippet -->

The first hash covers the whole trained network, and a resume refuses a run whose hash changed. The second covers what a
model plays, without the critic: it is `signature.network`, checked when a model loads, a run resumes or a worker joins.

<details>
<summary><b>Read more:</b> what the hashes ignore, and the built-in layers</summary>

The nodes are kept in a fixed order, walked from the outputs, so the order your script calls things in does not matter.
Each node also remembers its path, stream and the source line that made it. The hashes leave that out, so moving a line
changes nothing. A GDScript network and its C# twin give the same hash. A different setting gives another.

The same call reads GodotRL's default network:

<!-- snippet: research_layers.compile -->
```csharp
var context = new PolicyContext(observation, actions.Layout, [Std.Heads.Policy, Std.Heads.Value], [], new DiagnosticList());
var graph = NetworkTracer.Trace(new MlpNetwork([32, 32], Ops.Tanh), context).Graph;
```
<!-- /snippet -->

A node is a layer type plus its settings. These are the built-in layer types:

<!-- snippet: research_layers.builtin_layers -->
```csharp
var ids = Catalog<LayerType>.All.Where(layer => layer.IsBuiltin).Select(layer => layer.Id);
```
<!-- /snippet -->

They are `linear`, `conv1d`, `conv2d`, `max_pool2d`, `flatten`, `concat`, `layer_norm`, `lstm`, `gru`, `map` (math on each
number), `binary` (two inputs) and `constant`. A layer type knows its output shape and weight count from the input shapes
alone, so a layer that cannot take its input stops the run before any weight exists:

<!-- snippet: research_layers.layer_of -->
```csharp
var layer = LayerType.Of(new LayerNormSettings());
var report = layer.Analyze(new LayerNormSettings(), ShapeList.Of(16));
```
<!-- /snippet -->

The GDScript names of the C# classes are `RLNetwork` for `Network`, `RLModule` for `SymbolModule`, `RLTensor` for
`Symbol`, `RLHeadMap` for `HeadMap` and `RLRename` for `Rename`.

</details>

## Know which parts have weights of their own

`Sharing` decides how many times `Forward` is traced. Each trace is a stream with its own weights:

<!-- snippet: research_networks.sharing -->
```csharp
var shared = NetworkTracer.Trace(new ScoutNetwork { Sharing = Sharing.Shared }, context).Graph;
var separate = NetworkTracer.Trace(new ScoutNetwork { Sharing = Sharing.Separate }, context).Graph;
```
<!-- /snippet -->

- `Shared`: one stream, `shared`. The policy and the value read the same layers.
- `Separate` (the default): `actor` and `critic`.
- `PerHead`: `actor`, and one stream for each critic head, named after it.

A head that reads the action, as SAC's Q heads do, always gets its own stream. There `inputs.HasAction` is true and
`inputs.Action` is the action. A network does not have to read it:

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

<details>
<summary><b>Read more:</b> the action joined for you</summary>

<!-- snippet: research_networks.sac_context -->
```csharp
var actions = new ActionSpec(ActionBranch.Continuous("aim", 2, new ContinuousRange(-1f, 1f))).ResolveHeads(HeadCaps.Reparameterized | HeadCaps.Bounded, new DiagnosticList());
var context = new PolicyContext(observations, actions!.Layout, [Std.Heads.Policy, Std.Heads.Q, Sac.Q2], [], new DiagnosticList());
var graph = NetworkTracer.Trace(new VectorOnlyNetwork { Sharing = Sharing.PerHead }, context).Graph;
```
<!-- /snippet -->

The streams are `actor`, `q` and `q2`. This network never reads the action, so GodotRL joins it to the features before
each Q head (the node `q_join`). `MlpNetwork` reads the action at its input, so it gets no join.

</details>

## Give a network to an algorithm

In code, put it in the config's `Policy`:

<!-- snippet: research_networks.config -->
```csharp
var config = new PpoConfig { Policy = new ScoutNetwork { MemoryUnits = 32 }, SequenceLength = 8 };
```
<!-- /snippet -->

An algorithm takes the config's `Policy`, else the behavior's **Network** field, else its own default. A network with
memory trains on runs of `SequenceLength` consecutive steps of one agent. SAC has no memory: an LSTM stops the run with
`algorithm.no_memory`.

## Add a layer of your own

The guide [Write a layer](../guides/write-a-layer.md) builds this from start to end, then trains and plays it.

To add a layer, add these files. Nothing else changes: the layer is found by itself. The smallest built-in layer built
the same way is `LayerNorm`. The example is PReLU, which multiplies negative numbers by a slope the network learns.

**1. The settings**, a record of `[Hyper]` properties:

<!-- snippet: research_layers.settings -->
```csharp
public sealed record PreluSettings(
    [property: Hyper(Min = 0, Max = 1, Help = "The slope every feature starts with below zero.")] float InitialSlope = 0.25f,
    [property: Hyper(Min = 0, SoftMax = 4, Help = "Multiplies the positive side.")] float Gain = 1f) : LayerSettings;
```
<!-- /snippet -->

**2. The layer.** It names itself with an id that no other layer has:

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

`Compute` is the forward pass. Gradients come from autograd, so you write no backward pass:

<!-- snippet: networks_layers.layer_compute -->
```csharp
protected override Tensor Compute(LayerInputs x, in ForwardContext ctx)
{
    var positive = x[0].Relu();
    return positive * Settings.Gain + (x[0] - positive) * _slope;
}
```
<!-- /snippet -->

**3. The C# kernel**, plain loops that play a trained model. The layer hands it out from a static `Kernel` method,
which is found by its name:

<!-- snippet: networks_layers.kernel_factory -->
```csharp
public static IInferenceKernel Kernel(PreluSettings settings, KernelContext context) => PreluKernel.Create(settings, context);
```
<!-- /snippet -->

The kernel is an `IInferenceKernel`. It says how many numbers it gives and reads the weights once:

<!-- snippet: networks_layers.kernel_create -->
```csharp
public static IInferenceKernel Create(PreluSettings settings, KernelContext context) =>
    new Kernel(context.InputSize, settings.Gain, context.Weights(PreluLayer.Slope, context.InputSize));

sealed class Kernel(int width, float gain, ReadOnlyMemory<float> slope) : IInferenceKernel
{
    public int OutputSize => width;
```
<!-- /snippet -->

Its `Run` computes the same as `Compute`, for `rows` agents at once:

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

**4. The GDScript kernel**, for web and non-.NET builds:

<!-- snippet: networks_layers.gd_kernel_id -->
```gdscript
class_name GuidePreluKernel
extends RLLayerKernel
```
<!-- /snippet -->

It returns the layer's id:

<!-- snippet: networks_layers.gd_kernel_op -->
```gdscript
func id() -> StringName:
	return &"guide.prelu"
```
<!-- /snippet -->

It reads the settings and weights once:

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

And computes the same numbers as C#:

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

**5. Check it.** The conformance kit compares shapes, parameter count and gradients:

<!-- snippet: research_layers.conformance -->
```csharp
LayerConformance.Check(LayerType.Of(new PreluSettings()), new PreluSettings(0.25f, 1.5f), ShapeList.Of(Width), Tolerance.Gradient, InputDomain.Grid);
```
<!-- /snippet -->

**6. Use it.** **Project > Tools > GodotRL: Generate code** writes a class for your layer into
`godot_rl_generated/networks/`, `RLPrelu` in GDScript and `Prelu` in C#:

<!-- snippet: networks_layers.layer_use -->
```gdscript
func _build() -> void:
	hidden = RLLinear.new(16)
	prelu = RLPrelu.new(0.25, 1.5)


func forward(obs: RLInputs) -> RLTensor:
	return prelu.forward(hidden.forward(obs.vector()))
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> what each part must do</summary>

- The settings record's name, without `Settings`, names the generated class. So the class that computes the layer ends
  in `Layer`.
- `Export = LayerExport.Node` writes the layer into the model file as one node with your id. Such a layer needs a
  GDScript kernel to play in a non-.NET or web build.
- `Expect` checks how many inputs there are and `Flat` reads the width of a flat input. For an input the layer cannot
  take, throw `Problem(...)`; it is reported as `layer.bad_input` at the line that made the layer.
- `Param` makes a trainable tensor. A `ParamSpec` has a name, which is its key in the model file, and a role (weight,
  bias, ...) that the network's initialization fills. It can carry its own initializer, as the slope does.
- The C# kernel gets the weights with `context.Weights(spec, count)`. In GDScript, `context.number("gain", 1.0)` reads a
  setting and `context.weights_of_size(SLOPE, output_size)` reads a weight.
- With a kink at zero (a ReLU), pass `InputDomain.Grid` to the conformance kit, so no finite-difference step crosses it.
  `Tolerance` and `InputDomain` are in `GodotRL.Testing`.

</details>

## Rename a layer without losing a run

Weights are saved under the layer's name. If you rename the variable `torso` to `body`, say so:

<!-- snippet: networks.renames -->
```gdscript
func _renames() -> Array[RLRename]:
	return [RLRename.of("torso", body)]
```
<!-- /snippet -->

With this, **Resume last run** goes on with a run saved before the rename. Without it the run stops with
`signature.network`, and the message writes the line you need. A model you already play keeps working either way,
because it carries its own network.

In C#, `Rename.Of` takes the old path and the field it is now:

<!-- snippet: research_networks.renames -->
```csharp
public override IEnumerable<Rename> Renames() => [Rename.Of("body", _torso)];
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> how a saved network is matched</summary>

<!-- snippet: research_networks.match -->
```csharp
var diagnostics = new DiagnosticList();
RenamedGraph? match = new NetworkRenames(traced.Graph, traced.Renames, traced.Language).Match(saved, diagnostics);
```
<!-- /snippet -->

`Match` moves the saved names (`actor_body_layers_0` becomes `actor_torso_layers_0`, and its weights with it), then the two
graphs must be equal node for node. If they are not, it returns `null` and reports `signature.network`, with the rename
that would fix it in your script's language. A rename that names nothing saved is the warning `network.stale_rename`.

The renames are a history. A path one rename moved moves on while a later rename names it: after renaming `body` to
`torso`, then `torso.layers.2` to `memory`, a run saved before both still resumes. Renames apply only when a run resumes
from its checkpoint. A model file and worker processes need none.

</details>

---

# Fix a problem

When a network cannot be built, the card under the **Network** field turns red and names the line of your script.
**Train** stops with the same message in the **Output** panel.

## The network cannot look at a value

`network.data_branch`: `forward()` used a value as a number.

❌ **Wrong**

<!-- snippet: networks.data_branch -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x = torso.forward(obs.vector())
	if x > 0.0:
		x = careful.forward(x)
	return x
```
<!-- /snippet -->

✅ **Right:** send each part of the values its own way, and add the two

<!-- snippet: networks_layers.choice -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x := torso.forward(obs.vector())
	var positive := x.clamp(0.0)
	var negative := x.clamp(-INF, 0.0)
	return careful.forward(positive).add(negative)
```
<!-- /snippet -->

> [!WARNING]
> GDScript cannot report `if x:` or `x in [...]`. The condition always comes out the same, so the network silently takes
> one path.

## A number function stops the script

`network.script_error` at a line with `abs(x)`, `clamp(x, -1, 1)` or `max(x, y)`: GDScript's number functions cannot
take a value.

❌ **Wrong**

<!-- snippet: networks.number_function -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x = torso.forward(obs.vector())
	return abs(x)
```
<!-- /snippet -->

✅ **Right:** call `x.abs()`, `x.clamp(-1.0, 1.0)` or `x.maximum(y)`.

## A layer cannot take its input

`layer.bad_input`: for example, an image window larger than the grid. To catch a wrong input size early, say what a
layer expects:

<!-- snippet: networks.expected_input -->
```gdscript
var first: RLLinear
var second: RLLinear


func _build() -> void:
	first = RLLinear.new(width, RLOp.TANH)
	first.expected_input = PackedInt32Array([2])
	second = RLLinear.new(width, RLOp.TANH)
```
<!-- /snippet -->

## Other messages

- `network.layer_called_twice`: make a second layer for the second call.
- `network.not_traced`: make every layer in `_build()` and keep it in a variable.
- `network.no_action`: read `obs.action()` only where `obs.has_action()` is true.
- `network.missing_head`: set every head the algorithm needs in `_heads()`.
- `network.head_size`: make the head's last layer as wide as the message says.
- `network.bad_node`: read only observations the agent writes, and give variables different names.
- `network.no_call_stack`: a release export cannot train; turn on **Always Track Call Stacks**
  (`debug/settings/gdscript`) or use a debug export.
- `network.not_a_network`: the **Network** field holds a resource that is no network.
- `algorithm.no_memory`: SAC with a memory layer; see [memory](#give-it-memory).

---

# Reference

## Networks

### RLNetwork

<!-- api: RLNetwork -->
**Settings in the Inspector**

- **Sharing** (`sharing`, default `SEPARATE`): Whether the actor and the critic have their own layers. A network with `_heads()` ignores it.

**Functions you override**

- `_build()`: Make the layers here and keep each one in a variable. Its name becomes the name of its weights in the model.
- `forward(inputs: RLInputs) -> RLTensor` (required): Connect the layers here and return what the last one gives. GodotRL adds the actor's and the critic's last layers. Look at no values here: it runs once, before training.
- `_heads(inputs: RLInputs) -> RLHeadMap`: Override to make the last layers yourself: return every head the algorithm needs, and `forward()` is then only what you call from here. Return null (the default) to let GodotRL add them.
- `_renames() -> Array[RLRename]`: Return one `RLRename` for each layer variable you renamed, so a stopped run still resumes.

**Functions you call**

- `traced_inputs() -> RLInputs`: What the network reads, for a `_build()` that needs it, such as one encoder for each image.

**Enums**

- `RLSharing`: Whether the actor (picks the actions) and the critic (judges them, only while training) have their own layers: SHARED is one set for both, SEPARATE one set each, `PER_HEAD` one for the actor and one for each critic output.
  - `SHARED`
  - `SEPARATE`
  - `PER_HEAD`
<!-- /api -->

### RLCsNetwork (C#)

<!-- api: RLCsNetwork -->
**Settings in the Inspector**

- **Sharing** (`Sharing`, default `Separate`): Whether the actor and the critic have their own layers. A network with its own heads ignores it.

**Functions you override**

- `Build()` (required): Make the layers here and keep each one in a field.
- `Forward(NetworkInputs inputs) -> Symbol` (required): Connect the layers here and return what the last one gives.
- `Heads(NetworkInputs inputs) -> HeadMap?`: Override to make the last layers yourself; null (the default) lets GodotRL add them.
- `Renames() -> IEnumerable<Rename>`: One `Rename` for each field you renamed, so a stopped run still resumes.
<!-- /api -->

## Modules

`RLModule` is the base of everything that goes into a network. `RLLayer` is the base of the layers.

### RLModule

<!-- api: RLModule -->
**Functions you override**

- `_build()`: Make the module's layers here. Arguments of your `_init()` are already set.
- `forward(x: RLTensor) -> RLTensor` (required): Connect the module's layers: take `x`, return the result.
<!-- /api -->

### RLLayer

<!-- api: RLLayer -->
**Properties**

- `expected_input`: The input shape you expect, to catch a mistake early: another shape stops with layer.bad_input. Empty (the default) checks nothing.

**Functions you call**

- `forward(x: RLTensor) -> RLTensor`: Puts this layer after `x` and returns its output. Call it once, inside `forward()` or `_heads()`.
<!-- /api -->

### RLSequential

<!-- api: RLSequential -->
**Create**

- `new(modules: Array = [])`: Takes the layers and modules in the order they run.

**Properties**

- `layers`: The layers or modules, in the order they run.

**Functions you call**

- `forward(x: RLTensor) -> RLTensor`: Runs `x` through every layer in order.
<!-- /api -->

### RLMlp

<!-- api: RLMlp -->
**Create**

- `new(sizes: Array = [], activation: RLOpKind = RELU)`: One linear layer for each size, each followed by `activation`.

**Properties**

- `sizes`: The output size of each layer, in order.
- `activation`: The function after each layer, an elementwise op of `RLOp`; null for none.
- `layers`: The linear layers, made in `_build()`.

**Functions you call**

- `forward(x: RLTensor) -> RLTensor`: Runs `x` through every layer in order.
<!-- /api -->

## Layers

### RLLinear

<!-- api: RLLinear -->
**Create**

- `new(units: int, activation: RLOpKind = null, bias: bool = true)`: Makes the layer; call it in `_build()`.

**Properties**

- `units`: Output features.
- `activation`: The function applied to the output, an elementwise op of `RLOp`; null for none.
- `bias`: Add a learned offset.
<!-- /api -->

### RLConv1D

<!-- api: RLConv1D -->
**Create**

- `new(filters: int, kernel: int, stride: int = 1, padding: RLConvPadding = VALID, activation: RLOpKind = null, bias: bool = true)`: Makes the layer; call it in `_build()`.

**Properties**

- `filters`: Output channels.
- `kernel`: Window length.
- `stride`: Steps between windows.
- `padding`: Valid: windows inside the sequence. Same: zero ends, ceil(length / stride) outputs.
- `activation`: The function applied to the output, an elementwise op of `RLOp`; null for none.
- `bias`: Add a learned offset per filter.

**Enums**

- `RLConvPadding`: The choices of ConvPadding.
  - `VALID`
  - `SAME`
<!-- /api -->

### RLConv2D

<!-- api: RLConv2D -->
**Create**

- `new(filters: int, kernel_height: int, kernel_width: int, stride_height: int = 1, stride_width: int = 1, padding: RLConvPadding = VALID, activation: RLOpKind = null, bias: bool = true)`: Makes the layer; call it in `_build()`.

**Properties**

- `filters`: Output channels.
- `kernel_height`: Window rows.
- `kernel_width`: Window columns.
- `stride_height`: Rows between windows.
- `stride_width`: Columns between windows.
- `padding`: Valid: windows inside the grid. Same: zero border, ceil(size / stride) outputs.
- `activation`: The function applied to the output, an elementwise op of `RLOp`; null for none.
- `bias`: Add a learned offset per filter.

**Enums**

- `RLConvPadding`: The choices of ConvPadding.
  - `VALID`
  - `SAME`
<!-- /api -->

### RLMaxPool2D

<!-- api: RLMaxPool2D -->
**Create**

- `new(pool_height: int, pool_width: int, stride_height: int = 0, stride_width: int = 0)`: Makes the layer; call it in `_build()`.

**Properties**

- `pool_height`: Window rows.
- `pool_width`: Window columns.
- `stride_height`: Rows between windows; 0 is the window's height.
- `stride_width`: Columns between windows; 0 is the window's width.
<!-- /api -->

### RLFlatten

<!-- api: RLFlatten -->
**Create**

- `new()`: Makes the layer; call it in `_build()`.
<!-- /api -->

### RLLayerNorm

<!-- api: RLLayerNorm -->
**Create**

- `new(epsilon: float = 1e-05)`: Makes the layer; call it in `_build()`.

**Properties**

- `epsilon`: Added to the variance before its square root.
<!-- /api -->

### RLGru

<!-- api: RLGru -->
**Create**

- `new(units: int)`: Makes the layer; call it in `_build()`.

**Properties**

- `units`: Memory size: the output's values and the state's.
<!-- /api -->

### RLLstm

<!-- api: RLLstm -->
**Create**

- `new(units: int)`: Makes the layer; call it in `_build()`.

**Properties**

- `units`: Memory size: the output's values, and each half of the state.
<!-- /api -->

### RLMap

<!-- api: RLMap -->
**Create**

- `new(op: RLOpKind, low: float = -INF, high: float = INF, scale: float = 1.0, shift: float = 0.0, exponent: float = 1.0)`: Makes the layer; call it in `_build()`.

**Properties**

- `op`: The elementwise op of `RLOp` that every value goes through.
- `low`: Lower bound (clamp).
- `high`: Upper bound (clamp).
- `scale`: Multiplier (affine).
- `shift`: Offset (affine).
- `exponent`: Exponent (pow).
<!-- /api -->

### RLActivation

<!-- api: RLActivation -->
**Functions you call**

- `gelu() -> RLMap`: The gelu activation as a layer of its own.
- `identity() -> RLMap`: The identity activation as a layer of its own.
- `relu() -> RLMap`: The relu activation as a layer of its own.
- `sigmoid() -> RLMap`: The sigmoid activation as a layer of its own.
- `silu() -> RLMap`: The silu activation as a layer of its own.
- `tanh() -> RLMap`: The tanh activation as a layer of its own.
<!-- /api -->

## Values

### RLInputs

<!-- api: RLInputs -->
**Functions you call**

- `vector() -> RLTensor`: Every number observation in one row, in the order the agent writes them.
- `tensor(key: RLObservationKey) -> RLTensor`: One tensor observation, such as an image, by its key: the agent's own, or a sensor's.
- `observations() -> Array[RLTensor]`: Every observation: the vector first, then each tensor in name order. The action is not among them.
- `observation_shapes() -> Array[PackedInt32Array]`: The shape of each observation, in the order of `observations()`, without reading any.
- `has_action() -> bool`: Whether the action can be read here: only for a head that judges an action, such as SAC's.
- `action() -> RLTensor`: The action. Check `has_action()` first, or the network stops with network.no_action.
<!-- /api -->

### RLTensor

<!-- api: RLTensor -->
**Functions you call**

- `add(other: RLTensor) -> RLTensor`: Adds `other`, value by value.
- `sub(other: RLTensor) -> RLTensor`: Subtracts `other`, value by value.
- `mul(other: RLTensor) -> RLTensor`: Multiplies by `other`, value by value.
- `div(other: RLTensor) -> RLTensor`: Divides by `other`, value by value.
- `minimum(other: RLTensor) -> RLTensor`: The smaller of this value and `other`, value by value.
- `maximum(other: RLTensor) -> RLTensor`: The larger of this value and `other`, value by value.
- `identity() -> RLTensor`: The value unchanged.
- `relu() -> RLTensor`: Negative values become 0.
- `tanh() -> RLTensor`: The hyperbolic tangent of each value, between -1 and 1.
- `sigmoid() -> RLTensor`: The sigmoid of each value, between 0 and 1.
- `gelu() -> RLTensor`: The GELU activation of each value.
- `silu() -> RLTensor`: The SiLU activation of each value.
- `exp() -> RLTensor`: e to the power of each value.
- `log() -> RLTensor`: The natural logarithm of each value.
- `sqrt() -> RLTensor`: The square root of each value.
- `square() -> RLTensor`: Each value times itself.
- `abs() -> RLTensor`: Each value without its sign.
- `affine(scale: float, shift: float) -> RLTensor`: Each value times `scale` plus `shift`: affine(-1.0, 0.0) flips the sign.
- `pow(exponent: float) -> RLTensor`: Each value to the power `exponent`.
- `clamp(low := -INF, high := INF) -> RLTensor`: Each value limited to [low, high]; clamp(0.0) is max(x, 0).
- `flatten() -> RLTensor`: Every value in one row, such as an image before a linear layer.
- `shape() -> PackedInt32Array`: The shape of an observation or of the action; empty for a value a layer or op made.
- `map(op: RLOpKind) -> RLTensor`: Applies an elementwise op of `RLOp` to every value.
- `map_with(settings: RLMap) -> RLTensor`: Applies an elementwise op together with its numbers, such as a clamp's limits.
- `binary(op: RLOpKind, other: RLTensor) -> RLTensor`: Combines this value and `other` with a two-value op of `RLOp`.
- `concat(parts: Array[RLTensor]) -> RLTensor`: Joins the parts end to end along their last axis.
<!-- /api -->

### RLOp

<!-- api: RLOp -->
**Properties**

- `ABS`: Absolute value
- `ADD`: Add: takes two values
- `AFFINE`: Affine
- `CLAMP`: Clamp
- `DIV`: Divide: takes two values
- `EXP`: Exp
- `GELU`: GELU
- `IDENTITY`: Identity
- `LOG`: Log
- `MAXIMUM`: Maximum: takes two values
- `MINIMUM`: Minimum: takes two values
- `MUL`: Multiply: takes two values
- `POW`: Power
- `RELU`: ReLU
- `SIGMOID`: Sigmoid
- `SILU`: SiLU
- `SQRT`: Square root
- `SQUARE`: Square
- `SUB`: Subtract: takes two values
- `TANH`: Tanh
- `ALL`: Every op above.

**Functions you call**

- `of(id: StringName) -> RLOpKind`: The op of an id, such as an Inspector choice of `ACTIVATION_HINT`; null for an id that is none of them.
<!-- /api -->

### RLOpKind

<!-- api: RLOpKind -->
**Properties**

- `id`: The op's name in the model file.

**Functions you call**

- `named(id: StringName) -> RLOpKind`: An op from outside the plugin, by its id.
- `id_of(op: RLOpKind) -> StringName`: The id of `op`; empty when `op` is null.
<!-- /api -->

## Heads and renames

### RLHead

<!-- api: RLHead -->
**Properties**

- `name`: The head's name.

**Functions you call**

- `named(name: StringName) -> RLHead`: The head of an algorithm from outside the plugin, by its name.
<!-- /api -->

### RLHeadMap

<!-- api: RLHeadMap -->
**Functions you call**

- `set_head(head: RLHead, value: RLTensor) -> RLHeadMap`: Sets the value of one head. Returns the map, so calls chain.
- `get_head(head: RLHead) -> RLTensor`: The value set for a head, or null.
<!-- /api -->

### RLRename

<!-- api: RLRename -->
**Properties**

- `old_path`: The name it was saved under.
- `module`: The layer or module that has it now.

**Functions you call**

- `of(path: String, now: RLModule) -> RLRename`: What was saved as `path` is now the module `now`.
<!-- /api -->

## Settings of a trained policy

### RLSetting

<!-- api: RLSetting -->
**Create**

- `new(name: StringName, default_value: float, min_value := -INF, max_value := INF, kind: RLScalarKind = FLOAT)`: Makes a setting. The plugin declares them; see `RLStd.RLSettings`.

**Properties**

- `name`: The setting's name.
- `kind`: Whether it is a float, an int or a bool.
- `default_value`: The value when nothing is set.
- `min_value`: The smallest value it takes.
- `max_value`: The largest value it takes.

**Functions you call**

- `allows(value: float) -> bool`: Whether `value` is in the range.

**Enums**

- `RLScalarKind`: The kind of number a setting holds.
  - `FLOAT`
  - `INT`
  - `BOOL`
<!-- /api -->

## The complete examples

<details>
<summary><code>ScoutNetwork.cs</code></summary>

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

</details>

<details>
<summary>The mistake in C#: a value used as a condition</summary>

<!-- snippet: research_networks.data_branch -->
```csharp
public override Symbol Forward(NetworkInputs inputs)
{
    var x = _torso.Forward(inputs.Vector);
    return x ? _careful.Forward(x) : x;
}
```
<!-- /snippet -->

</details>

<details>
<summary>The smallest network</summary>

<!-- snippet: networks.coin_network -->
```gdscript
class_name CoinNetwork
extends RLNetwork

@export var width := 32

var torso: RLMlp


func _build() -> void:
	torso = RLMlp.new([width, width], RLOp.TANH)


func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(obs.vector())
```
<!-- /snippet -->

</details>

<details>
<summary>A network with memory</summary>

<!-- snippet: networks_layers.whole_memory -->
```gdscript
class_name RecallCoinNetwork
extends RLNetwork
## A coin chaser that remembers what it saw at earlier decisions.

var torso: RLLinear
var memory: RLGru


func _build() -> void:
	torso = RLLinear.new(32, RLOp.TANH)
	memory = RLGru.new(32)


func forward(obs: RLInputs) -> RLTensor:
	return memory.forward(torso.forward(obs.vector()))
```
<!-- /snippet -->

</details>

<details>
<summary>A network that reads a grid</summary>

<!-- snippet: networks_layers.whole_images -->
```gdscript
class_name MapCoinNetwork
extends RLNetwork
## Reads the radar grid with image layers, then joins it with the other values.

var eyes: RLSequential
var torso: RLMlp


func _build() -> void:
	var look := RLConv2D.new(8, 3, 3, 2, 2)
	eyes = RLSequential.new([look, RLActivation.relu(), RLFlatten.new()])
	torso = RLMlp.new([32, 32])


func forward(obs: RLInputs) -> RLTensor:
	var seen := eyes.forward(obs.tensor(RadarCoinAgent.RADAR))
	var joined := RLTensor.concat([seen, obs.vector()])
	return torso.forward(joined)
```
<!-- /snippet -->

</details>

<details>
<summary>A module and the network that uses it</summary>

<!-- snippet: networks_layers.whole_block -->
```gdscript
class_name ShortcutBlock
extends RLModule

var line: RLLinear


func _build() -> void:
	line = RLLinear.new(32, RLOp.TANH)


func forward(x: RLTensor) -> RLTensor:
	return x.add(line.forward(x))
```
<!-- /snippet -->

<!-- snippet: networks_layers.whole_shortcut -->
```gdscript
class_name ShortcutCoinNetwork
extends RLNetwork

var torso: RLLinear
var block: ShortcutBlock


func _build() -> void:
	torso = RLLinear.new(32, RLOp.TANH)
	block = ShortcutBlock.new()


func forward(obs: RLInputs) -> RLTensor:
	return block.forward(torso.forward(obs.vector()))
```
<!-- /snippet -->

</details>

---

**Next:** [Observations](observations.md) · [Algorithms](algorithms.md) ·
[Behaviors and models](behaviors-and-models.md)
