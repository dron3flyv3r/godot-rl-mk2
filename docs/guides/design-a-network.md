# Design a network

Give the coin chaser a network of your own: bigger, one that sees an image, one with blocks and memory.

<!-- snippet: networks_layers.smallest -->
```gdscript
func _build() -> void:
	torso = RLMlp.new([width, width], RLOp.TANH)


func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(obs.vector())
```
<!-- /snippet -->

**Steps:** [see the default](#see-the-network-you-have) · [make it bigger](#make-it-bigger) · [add a radar](#add-a-radar-image) · [write your own](#write-your-own-network) · [add blocks and memory](#add-blocks-and-memory) · [split the heads](#give-the-policy-and-the-value-their-own-layers) · [bound a value](#keep-a-value-in-bounds) · [rename a layer](#rename-a-layer) · [look inside](#look-inside-the-network)

## What you'll build

The coin chase of [Your first agent](first-agent.md). Each network goes in the **Network** field of its behavior,
`coin_chaser.tres`; its **Decision Period** stays 4:

```text
CoinChase (Node2D)
├── Coin (Node2D)
└── Player (CharacterBody2D)
    └── Agent (RLAgent2D)      Behavior: coin_chaser.tres
                               └── Network: CoinNetwork
```

A **network** turns what the agent sees into what it does. [Networks and layers](../systems/networks-and-layers.md)
explains it; this guide builds the examples. You need the coin chase and its training scene.

## See the network you have

Select your behavior file and look under its **Network** field. While the field is empty, the card reads:

```text
PPO's default network: MLP 64, 64, tanh, actor and critic apart.
9,094 weights · vector 2 · no memory
```

Two hidden layers of 64 numbers, separate ones for the [actor and the critic](../systems/networks-and-layers.md#let-the-actor-and-the-critic-share-layers),
reading the two numbers of `to_coin`. The card needs an open scene whose agents use the behavior.

## Make it bigger

Pick **New RLMlpNetwork** in the **Network** field and change two settings:

```text
coin_chaser.tres (RLBehavior)
└── Network: RLMlpNetwork
    ├── Hidden Layers: [128, 128]
    └── Activation: relu
```

The card now says 34,566 weights. The coin chase learns with the default already, so this only makes updates slower.
See [make the default network bigger](../systems/networks-and-layers.md#make-the-default-network-bigger).

## Add a radar image

Give the agent an 8 by 8 picture of the field. Make a new script, `radar_coin_agent.gd`, that extends your coin agent and
declares the grid:

<!-- snippet: design_network.radar_header -->
```gdscript
class_name RadarCoinAgent
extends CoinAgent
## The coin chaser with a radar: an 8 by 8 grid of the field with the coin's cell lit, a tensor observation.

const CELLS := 8

static var RADAR := RLObservationKey.tensor(&"radar", PackedInt32Array([CELLS, CELLS, 1]), 0.0, 1.0)

var radar := PackedFloat32Array()
```
<!-- /snippet -->

It lights the cell the coin is in, and writes the grid after the values the coin agent already writes:

<!-- snippet: design_network.radar_write -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	super(obs)
	radar.resize(CELLS * CELLS)
	radar.fill(0.0)
	var cell := (coin.position / FIELD_SIZE * CELLS).floor().clamp(Vector2.ZERO, Vector2(CELLS - 1, CELLS - 1))
	radar[int(cell.y) * CELLS + int(cell.x)] = 1.0
	obs.add(RADAR, radar)
```
<!-- /snippet -->

Save the script and set it as the **Script** of the `Agent` node, in place of the coin agent's. Then pick **New
RLConvNetwork** in the **Network** field, which gives each grid its own image layers:

```text
coin_chaser.tres (RLBehavior)
└── Network: RLConvNetwork
```

Its defaults are **Conv Channels** `[16, 32]`, **Conv Kernel** 3, **Conv Stride** 2 and **Conv Activation** `relu`.
The kernel is the window in cells (1 to 9) and the stride is how far it moves (1 to 4). A kernel of 9 does not fit an
8 by 8 grid, and the card says so. In your own script, `obs.tensor(key)` reads a grid; for a sensor's grid, pass the
key the sensor declares, without the sensor's name in front. See [read images](../systems/networks-and-layers.md#read-images).

## Write your own network

A script that extends `RLNetwork` names its settings and layers:

<!-- snippet: networks_layers.header -->
```gdscript
class_name CoinNetwork
extends RLNetwork

@export var width := 32

var torso: RLMlp
```
<!-- /snippet -->

It makes the layers in `_build()` and connects them in `forward()`:

<!-- snippet: networks_layers.smallest -->
```gdscript
func _build() -> void:
	torso = RLMlp.new([width, width], RLOp.TANH)


func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(obs.vector())
```
<!-- /snippet -->

Pick **New CoinNetwork** in the **Network** field. The card says 2,502 weights. Change **Width** to 64 and it redraws,
as it does every time you save the script. The script needs no `@tool`.

Train the training scene: it reaches a mean reward of 1.3 in well under a minute, like the default network.

The same network in C#, listed in the **Network** field after a **Build**:

<!-- snippet: networks.coin_network_cs -->
```csharp
[GlobalClass]
public partial class CoinNetworkCs : RLCsNetwork
{
    [Export] public int Width { get; set; } = 32;

    Mlp _torso = null!;

    public override void Build() => _torso = new([Width, Width], Ops.Tanh);

    public override Symbol Forward(NetworkInputs obs) => _torso.Forward(obs.Vector);
}
```
<!-- /snippet -->

## Add blocks and memory

A module groups layers behind one input and one output. Save this one as `skip_block.gd`. It takes its width in
`_init()`:

<!-- snippet: design_network.skip_fields -->
```gdscript
class_name SkipBlock
extends RLModule

var width: int
var first: RLLinear
var second: RLLinear


func _init(width_: int) -> void:
	width = width_
```
<!-- /snippet -->

It adds what came in to what its layers computed, a shortcut that helps deep networks train:

<!-- snippet: design_network.skip_body -->
```gdscript
func _build() -> void:
	first = RLLinear.new(width, RLOp.TANH)
	second = RLLinear.new(width)


func forward(x: RLTensor) -> RLTensor:
	return x.add(second.forward(first.forward(x))).tanh()
```
<!-- /snippet -->

A network can then let a setting decide how many blocks it has, and whether it remembers:

<!-- snippet: design_network.deep_fields -->
```gdscript
class_name DeepCoinNetwork
extends RLNetwork

@export var width := 32
@export_range(0, 4) var block_count := 2
@export_range(0, 256) var memory_units := 0

var torso: RLLinear
var blocks: Array[SkipBlock] = []
var memory: RLLstm
```
<!-- /snippet -->

<!-- snippet: design_network.deep_build -->
```gdscript
func _build() -> void:
	torso = RLLinear.new(width, RLOp.TANH)
	for i in block_count:
		blocks.append(SkipBlock.new(width))
	if memory_units > 0:
		memory = RLLstm.new(memory_units)
```
<!-- /snippet -->

<!-- snippet: design_network.deep_forward -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x := torso.forward(obs.vector())
	for block in blocks:
		x = block.forward(x)
	if memory_units > 0:
		x = memory.forward(x)
	return x
```
<!-- /snippet -->

Pick **New DeepCoinNetwork** in the **Network** field. The layers and math are named by the block's place in the list: `blocks.0.first`, `blocks.0.add_0`, `blocks.1.second`.
The network view shows each block as one box that opens. Set **Memory Units** to 32 to give
the agent [memory](../systems/networks-and-layers.md#give-it-memory). See also
[group layers into a module](../systems/networks-and-layers.md#group-layers-into-a-module).

## Give the policy and the value their own layers

Here both read one `torso`, then each goes its own way. Make a new script with a variable for each part:

<!-- snippet: design_network.heads_fields -->
```gdscript
class_name TwoBranchCoinNetwork
extends RLNetwork

const MOVES := 5

var torso: RLMlp
var choose: RLLinear
var judge: RLSequential
```
<!-- /snippet -->

Make a layer for each head:

<!-- snippet: networks_layers.head_layers -->
```gdscript
func _build() -> void:
	torso = RLMlp.new([32], RLOp.TANH)
	choose = RLLinear.new(MOVES)
	judge = RLSequential.new([RLLinear.new(16, RLOp.TANH), RLLinear.new(1)])
```
<!-- /snippet -->

`forward()` runs the part they share:

<!-- snippet: design_network.heads_forward -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(obs.vector())
```
<!-- /snippet -->

And `_heads()` connects each head to it:

<!-- snippet: networks_layers.heads -->
```gdscript
func _heads(obs: RLInputs) -> RLHeadMap:
	var body := forward(obs)
	var policy := choose.forward(body)
	var value := judge.forward(body)
	return RLHeadMap.new().set_head(RLStd.RLHeads.POLICY, policy).set_head(RLStd.RLHeads.VALUE, value)
```
<!-- /snippet -->

Pick **New TwoBranchCoinNetwork** in the **Network** field. `MOVES` is 5, one number for each of the coin chase's moves. The network view now says **Shared**, because both heads
read `torso`. `RLSequential` runs its layers in order, named `judge.layers.0` and `judge.layers.1`. A layer's op is typed (`RLOp.TANH`); an exported field holds an op's id, and `RLOp.of(activation)` turns
it into the op. See [make the heads yourself](../systems/networks-and-layers.md#make-the-heads-yourself).

## Keep a value in bounds

Math on a value uses the value's own methods, not GDScript's `clamp()` or `abs()`:

<!-- snippet: networks.tensor_methods -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x := torso.forward(obs.vector())
	var bounded := careful.forward(x).clamp(-1.0, 1.0)
	return bounded.abs().maximum(x)
```
<!-- /snippet -->

`careful` is one more layer as wide as `torso`, and `maximum` keeps the larger of two values, so this needs no `if`.
See [do math on values](../systems/networks-and-layers.md#do-math-on-values).

## Rename a layer

Rename the variable `torso` to `body`, and a stopped run no longer matches. **Resume last run** stops with
`signature.network` and writes the fix:

```text
In the script, not saved: body.layers.0, body.layers.1. Saved, not in the script: torso.layers.0, torso.layers.1.
To load it, _renames() returns: RLRename.of("torso", body)
```

Add that line:

<!-- snippet: networks.renames -->
```gdscript
func _renames() -> Array[RLRename]:
	return [RLRename.of("torso", body)]
```
<!-- /snippet -->

The run resumes and goes on training. The old name is text, because it is gone from the script; the new one is the
module itself. Keep the rename while you have runs from before it. One that matches nothing saved only warns
(`network.stale_rename`).

## Look inside the network

**Show network** on the card opens the whole network. Click a module to open it, and a box to see its settings and
**Defined at**, the line of your script that made it.

![The network window of a shooter network: a camera input through image layers, joined with the vector, a torso module opened to two layers, an LSTM with a memory ring and a dashed policy box; settings of the selected layer on the right (not the coin chase)](images/design-a-network-view.png)

- **Actor** and **Critic** switch between the two parts. **Expand all** and **Collapse all** open and close the modules.
- Dashed boxes are added by GodotRL. A ring marks memory. **Open script** opens the script.
- An input says where its keys are declared, such as a static variable of your agent.
- The **Hash** is a fingerprint. The same layers, settings and names give the same hash, in GDScript or C#. A run
  resumes only with the same network, or a renamed one that [lists its renames](#rename-a-layer).

A run's **Network** tab on the **Runs** page shows what that run trains, and **Show network** on its **Overview** tab
opens it. The **Models** page shows a model's network: the actor only, with a dashed **preprocessing** box for the
scaling of each observation.

## What you see

- The card names your script and its weights, and training reaches the reward goal as before.
- A network that cannot be built turns the card red, with the line of your script. See
  [Fix a problem](../systems/networks-and-layers.md#fix-a-problem). In a statement over several lines, the line is its
  first one.

<details>
<summary>The whole radar agent, module, deep network and two-headed network</summary>

<!-- snippet: networks.whole_radar_agent -->
```gdscript
class_name RadarCoinAgent
extends CoinAgent
## The coin chaser with a radar: an 8 by 8 grid of the field with the coin's cell lit, a tensor observation.

const CELLS := 8

static var RADAR := RLObservationKey.tensor(&"radar", PackedInt32Array([CELLS, CELLS, 1]), 0.0, 1.0)

var radar := PackedFloat32Array()


func _collect_observations(obs: RLObservationWriter) -> void:
	super(obs)
	radar.resize(CELLS * CELLS)
	radar.fill(0.0)
	var cell := (coin.position / FIELD_SIZE * CELLS).floor().clamp(Vector2.ZERO, Vector2(CELLS - 1, CELLS - 1))
	radar[int(cell.y) * CELLS + int(cell.x)] = 1.0
	obs.add(RADAR, radar)
```
<!-- /snippet -->

<!-- snippet: networks.skip_block -->
```gdscript
class_name SkipBlock
extends RLModule

var width: int
var first: RLLinear
var second: RLLinear


func _init(width_: int) -> void:
	width = width_


func _build() -> void:
	first = RLLinear.new(width, RLOp.TANH)
	second = RLLinear.new(width)


func forward(x: RLTensor) -> RLTensor:
	return x.add(second.forward(first.forward(x))).tanh()
```
<!-- /snippet -->

<!-- snippet: networks.deep_coin_network -->
```gdscript
class_name DeepCoinNetwork
extends RLNetwork

@export var width := 32
@export_range(0, 4) var block_count := 2
@export_range(0, 256) var memory_units := 0

var torso: RLLinear
var blocks: Array[SkipBlock] = []
var memory: RLLstm


func _build() -> void:
	torso = RLLinear.new(width, RLOp.TANH)
	for i in block_count:
		blocks.append(SkipBlock.new(width))
	if memory_units > 0:
		memory = RLLstm.new(memory_units)


func forward(obs: RLInputs) -> RLTensor:
	var x := torso.forward(obs.vector())
	for block in blocks:
		x = block.forward(x)
	if memory_units > 0:
		x = memory.forward(x)
	return x
```
<!-- /snippet -->

<!-- snippet: networks.two_branch_coin_network -->
```gdscript
class_name TwoBranchCoinNetwork
extends RLNetwork

const MOVES := 5

var torso: RLMlp
var choose: RLLinear
var judge: RLSequential


func _build() -> void:
	torso = RLMlp.new([32], RLOp.TANH)
	choose = RLLinear.new(MOVES)
	judge = RLSequential.new([RLLinear.new(16, RLOp.TANH), RLLinear.new(1)])


func forward(obs: RLInputs) -> RLTensor:
	return torso.forward(obs.vector())


func _heads(obs: RLInputs) -> RLHeadMap:
	var body := forward(obs)
	var policy := choose.forward(body)
	var value := judge.forward(body)
	return RLHeadMap.new().set_head(RLStd.RLHeads.POLICY, policy).set_head(RLStd.RLHeads.VALUE, value)
```
<!-- /snippet -->

</details>

---

**Next:** [Ship a model](ship-a-model.md) · [Write a layer](write-a-layer.md) · [Observations](../systems/observations.md)
