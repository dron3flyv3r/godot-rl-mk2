# 10. Change the network

A policy is a network: layers of numbers that turn what an agent sees into what it does. GodotRL gives every behavior
a network that works for most games, so you can train without ever opening this chapter. When you want a bigger
network, one that reads images, or one that remembers, this chapter shows you how: first with a ready network that
you tune in the Inspector, then with a short network script of your own.

A **layer** is one step of a network: it takes a list of numbers and gives another. A **weight** is one number a layer
learns. A network with more weights can learn more, and takes longer to train.

## What you'll build

The coin chase of [Getting started](01-getting-started.md), unchanged, with a network chosen on its behavior:

- the default network, then a ready network with bigger layers;
- a radar the agent sees as a small image, read by a ready network with image layers;
- `CoinNetwork`, a network script of your own, in GDScript and in C#, trained to the reward goal;
- a module of your own, memory, heads of your own, and a renamed field a stopped run still resumes with.

The game scene is the one from chapter 1. Only its behavior file changes:

```text
coin_chaser_net.tres (RLBehavior)
└── Network: CoinNetwork
```

## Before you start

You need the coin chase of [Getting started](01-getting-started.md) and its training scene. Read
[Training](06-training.md) for the algorithm, the Academy and **Resume last run**.

## Steps

### 1. See the network you have

Select the behavior file in the **FileSystem** dock. The Inspector shows its **Network** field. While it is
**&lt;empty&gt;**, the behavior trains with its algorithm's default network. Under the field, a card says what that
network is.

![The Network field of a behavior, empty, and the card under it: PPO's default network: MLP 64, 64, tanh, actor and critic apart; 9,606 weights, vector 6, no memory; and the Show network button (shown for a sample)](images/10-default-network.png)

For the coin chase the card says:

```text
PPO's default network: MLP 64, 64, tanh, actor and critic apart.
9,094 weights · vector 2 · no memory
```

Read it like this:

- **MLP 64, 64** is two hidden layers of 64 numbers each, one after the other. An MLP (a stack of plain layers) is the
  usual network for a list of values.
- **tanh** is the activation: a small function after each layer that lets the network learn curves, not only straight
  lines.
- **Actor and critic apart.** While it trains, the policy has two parts. The **actor** picks the actions. The
  **critic** guesses how much reward is still to come, which tells training whether an action went better than
  expected. Each has its own layers here. Only the actor is saved in the model; the critic is only needed to train.
- **vector 2** is what the network reads: the two values of `to_coin`.

A2C has the same default. SAC's is an MLP of 256 and 256 with the `relu` activation, with a critic per Q value.

The card needs a scene whose agents play the behavior: open the game scene or its training scene first.

### 2. Pick a ready network

To make the network bigger or smaller, click the **Network** field and pick **New RLMlpNetwork**. It is the default
network as a resource you can tune. Its fields:

| Inspector label | Default | What it does |
| --- | --- | --- |
| **Hidden Layers** | `[64, 64]` | The size of each hidden layer, in order. More or bigger layers can learn more and train slower. |
| **Activation** | `tanh` | The function after each hidden layer: `gelu`, `identity`, `relu`, `sigmoid`, `silu` or `tanh`. |
| **Memory Units** | 0 | Memory after the hidden layers (step 6); 0 is none. |
| **Sharing** | **Separate** | Whether the actor and the critic have their own layers (**Separate**), share one set (**Shared**), or have one set per critic value (**Per Head**). |

The example's `coin_chaser_mlp.tres` sets **Hidden Layers** to `[128, 128]` and **Activation** to `relu`. The card
then says 34,566 weights. **Shared** gives the actor and the critic one set of hidden layers. That saves weights, but
the two parts then pull the same weights two ways, which often trains worse. Keep **Separate** unless you have a reason.

Start small: the coin chase learns with the default, and a bigger network makes every update slower.

### 3. Give an image its own layers

Some observations are pictures, not lists: a small map, a radar, a camera. A tensor key ([Observations and
sensors](03-observations-and-sensors.md#3-pick-the-kind-of-each-value)) writes one. The example's radar agent adds an
8 by 8 grid of the field with the coin's cell lit:

<!-- snippet: networks.radar_key -->
```gdscript
static var RADAR := RLObservationKey.tensor(&"radar", PackedInt32Array([CELLS, CELLS, 1]), 0.0, 1.0)
```
<!-- /snippet -->

`RLMlpNetwork` lays such a grid out flat, as 64 values in a row, and loses which cells are next to each other. Pick
**New RLConvNetwork** instead. It gives each grid its own image layers first (convolutions: small windows that slide
over the grid and learn to spot patterns), then joins the result with the other values and goes on as `RLMlpNetwork`
does. It has all of `RLMlpNetwork`'s fields, plus:

| Inspector label | Default | What it does |
| --- | --- | --- |
| **Conv Channels** | `[16, 32]` | How many patterns each image layer learns, one layer per entry. |
| **Conv Kernel** | 3 | The size of the window, in cells, 1 to 9. |
| **Conv Stride** | 2 | How many cells the window moves each time, 1 to 4. A stride of 2 halves the grid. |
| **Conv Activation** | `relu` | The function after each image layer. |

The window must fit in the grid. With **Conv Kernel** 9 on the 8 by 8 radar, the card says the network cannot be
built and names the first image layer (step 10).

### 4. Write a network of your own

A ready network covers most games. When you want a shape it does not have, write a network script. A network script
extends `RLNetwork`. It makes its layers in `_build()` and wires them in `forward()`:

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

- `@export` fields are the network's settings. They show in the Inspector when the network is on a behavior, like any
  resource's.
- `_build()` makes the layers. It runs once each time the network is built, after the Inspector's values are set, so
  `width` already holds the value you chose. `RLMlp.new([width, width], RLOp.TANH)` is two hidden layers with the
  `tanh` activation. `RLLinear`, `RLConv2D`, `RLLstm` and the other `RL*` layer classes take their output size and
  their own settings, never the size of what comes in: that is found from the observations.
- `forward(obs)` says how the layers connect. `obs.vector()` is every value the agent writes; `obs.tensor(key)` is one
  tensor key: the agent's own, or a sensor's (the key the sensor declares, without the sensor's name in front). Return what the last layer gives. GodotRL adds the actor's and the critic's last layers for you.
- Each layer is a variable of the script. Its name becomes the name of its weights in the model (`torso.layers.0`).

To check a size you expect, set `expected_input` on a layer (`RLLinear`, `RLConv2D` and the other `RL*` layers; a module
such as `RLMlp` has none). The coin chase's agent writes two values:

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

Another size stops with `layer.bad_input` at the line that made the layer.

`forward()` does not run at every decision. It runs once, before training, on stand-in values that record which layer
reads which. What it records is the network. So `forward()` can never look at a value: there is none yet. It can
branch on its own settings (`if use_memory:`), because those are known.

For math on a value, call the value's own methods, named as in PyTorch: `x.abs()`, `x.clamp(-1.0, 1.0)`, `x.exp()`,
`x.log()`, `x.sqrt()`, `x.square()`, `x.pow(2.0)`, `x.relu()`, `x.tanh()`, `x.sigmoid()`, and with a second value
`x.add(y)`, `x.sub(y)`, `x.mul(y)`, `x.div(y)`, `x.minimum(y)`, `x.maximum(y)`. Each one is a step of the network, so it
trains and runs in every build. GDScript's own number functions (`abs(x)`, `clamp(x, -1, 1)`, `max(x, y)`) cannot take
a value and stop the script (step 10).

To use it, click the behavior's **Network** field and pick **New CoinNetwork**. The script needs no `@tool`: the
editor runs a copy of it to show the network. The card now says 2,502 weights. Change **Width** to 64: a moment later
the card shows the wider network. The card traces the network again after every change you make in the Inspector, an
undo included, and every time you save the script, so your fields need no setters for it.

The example's training scene trains this network to the reward goal of 1.3 in well under a minute, as fast as the
default network.

#### The same network in C#

A network in C# extends `RLCsNetwork`, overrides `Build` and `Forward`, and takes its settings as `[Export]`
properties. `[GlobalClass]` puts it in the **Network** field's list after a **Build**:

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

The C# layer classes have the same names without `RL` (`Mlp`, `Linear`, `Conv2D`). A field's name loses its leading
`_`, so `_torso` is `torso` as in GDScript. This network and the GDScript one are the same network: they give the same
weights' names and the same network hash (step 9).

### 5. Make a module of your own

When a few layers belong together, make them a module: a script that extends `RLModule`, with its own `_build()` and a
`forward(x)` that takes one value and returns one. This one adds what its two layers compute to what came in, a
shortcut that helps deep networks train:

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

`x.add(...)` and `.tanh()` are ops: math between values, with no weights of their own. The others are `sub`, `mul`,
`div`, `relu`, `sigmoid`, `flatten`, and `RLTensor.concat([a, b])`, which joins values into one list. A module's
arguments go to `_init()`; its layers are still made in `_build()`.

A network uses the module like a layer. Lists of modules work too, and a setting decides how many there are:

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

The blocks are named by their place in the list: `blocks.0.first`, `blocks.1.second`. The ops are named in the module
that runs them: `blocks.0.add_0`, `blocks.0.tanh_0`. The network view shows each block as one box that opens.

### 6. Add memory

A network without memory sees only the present decision. If the agent needs something it saw earlier (a coin that
blinks out, a door that was open), give it memory. An LSTM is a layer with memory: it keeps numbers from one decision
to the next and learns what to keep.

- In `RLMlpNetwork`, set **Memory Units** to the size of the memory, such as 32.
- In a script, add an `RLLstm.new(units)` as the last layer, as `DeepCoinNetwork` does when **Memory Units** is above
  0.

You write nothing else. Each agent keeps its own memory, and it is cleared when an episode begins. PPO and A2C train
memory on runs of consecutive decisions; their **Sequence Length** setting (16 by default) is how many. SAC cannot
train a network with memory (`algorithm.no_memory`).

Memory makes training slower. Add it only when the agent must remember. When the past fits in the observation (the
last four positions, say), write it there instead.

### 7. Make the heads yourself

The plugin puts the last layers on your network: for PPO, the actor's *policy head* (one value per choice) and the
critic's *value head* (one number). To build them yourself, add `_heads(obs)`. It returns an `RLHeadMap` with every
head the algorithm needs, by its `RLStd.Heads` name:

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
	return RLHeadMap.new().set_head(RLStd.Heads.POLICY, policy).set_head(RLStd.Heads.VALUE, value)
```
<!-- /snippet -->

- With `_heads()`, the network is built once and the plugin adds nothing. `forward()` is only what `_heads()` calls.
  **Sharing** no longer applies: the actor and the critic share whatever both heads read (here `torso`), and the
  network view says **Shared** when they share a layer, else **Separate**.
- `RLSequential.new([...])` runs its layers in order, one after the other: `judge` is a hidden layer of 16 and then one
  number. Its layers are named `judge.layers.0` and `judge.layers.1`.
- The policy head must give exactly the numbers the actions need. For a choice, that is one per option: `MOVES` is 5
  for the coin chase's five moves.
- PPO and A2C need `POLICY` and `VALUE`; SAC needs `POLICY`, `Q` and `Q2`, and its Q heads read the action
  (`obs.action()`). A missing one is `network.missing_head`.
- The heads (`RLStd.Heads.POLICY`) and the ops (`RLOp.TANH`) are typed, so a misspelled one is an error in the script
  editor, before anything runs. A field the Inspector shows holds an op's id instead: `RLOp.of(activation)` turns it
  into the op, as `RLMlpNetwork` does.

Most games never need this. Use it when the two parts should share some layers and not others.

### 8. Rename a field without losing a run

Each weight is saved under its layer's name, such as `torso.layers.0`. If you rename the variable `torso` to `body`,
a run you stopped no longer matches: with **Resume last run** the run stops at once with `signature.network`. Its
message lists the old names, the new ones, and the line that fixes it:

```text
In the script, not saved: body.layers.0, body.layers.1. Saved, not in the script: torso.layers.0, torso.layers.1.
To load it, _renames() returns: RLRename.of("torso", body)
```

Add that line to `_renames()`:

<!-- snippet: networks.renames -->
```gdscript
func _renames() -> Array[RLRename]:
	return [RLRename.of("torso", body)]
```
<!-- /snippet -->

`RLRename.of("torso", body)` says: what was saved as `torso` is now the module in `body`, with everything under it.
The old side is a name, because it no longer exists in the script. The new side is the module itself, so it cannot go
out of date. With the rename, the stopped run resumes and goes on training.

Keep a rename until no run you want to resume was trained before it. A rename that matches nothing saved is a warning
(`network.stale_rename`), never an error. A model you already play keeps working either way: a model carries its own
network.

### 9. Read the network view

There are four places to see a network:

- **The Inspector card** under the behavior's **Network** field (step 1): the weights, the inputs, the memory, and any
  problem.
- **Show network** on that card opens the whole network in a window. Each box is a layer or a module, with the shape
  it gives and its weights. An input says where its keys are declared: `ShooterAgent.CAMERA` for one static variable
  of your agent, or a count such as `4 keys, 1 ray cast sensor`. Click a module (a box with an arrow) to open it, or use **Expand all** and **Collapse
  all**. **Actor** and **Critic** switch between the two parts. Dashed boxes are added by the plugin; a ring marks
  memory. Click a box to see its settings, what it reads, and **Defined at**: the line of your script that made it.
  **Open script** opens that script.

  ![The network window for a shooter network: a camera input through an eyes module of image layers, joined with the vector, a torso module opened to show its two linear layers, an LSTM with a memory ring, and the dashed policy added by the plugin; on the right the selected layer's settings and the network's script, sharing, weights, memory, observations and hash](images/10-network-dialog.png)

- **The run's Network tab.** On the **Runs** page, a run's **Network** tab shows the network the run trains, the actor
  and the critic, from the moment the run starts, and **Show network** on the **Overview** tab's network card opens it.
- **The Models page.** Select a model and open its **Network** tab.

  ![A run's Network tab: the vector input, a dashed preprocessing box, the torso module and the dashed policy (shown for a sample run)](images/10-run-network.png)

The run tab and the Models page show the network as the model holds it: the actor only, and a dashed
**preprocessing** box, the scaling of each observation the model does before its first layer.

The **Hash** in the view is a short fingerprint of the network. Two networks with the same layers, settings and
names have the same hash, whatever language they are written in. A run can only resume with the network of its hash
(step 8), and a model's file names the hash of the network that trained it.

### 10. Fix a network that cannot be built

When a network cannot be built, the Inspector card turns red and says why: the layer, the message, a link to the line
of your script, and a code. **Train** stops the behavior's run with the same code and line in the **Output** panel.
These are the codes you meet:

| Code | What happened | Fix |
| --- | --- | --- |
| `network.data_branch` | `forward()` used a value as a number, such as `if x > 0.0:`. | Branch on the network's `@export` settings only. |
| `network.layer_called_twice` | One layer was called twice in `forward()`. | Make a second layer for the second call. |
| `network.not_traced` | A layer was made outside `_build()` (in `forward()`, say), or a value came from another network. | Make every layer in `_build()` and keep it in a variable. |
| `network.no_action` | `obs.action()` was read where the network has no action, or by the policy head in `_heads()`. | Check `obs.has_action()` first; only SAC's critic has one, and only its Q heads may read it. |
| `network.missing_head` | `_heads()` lacks a head the algorithm needs. | Set every head the algorithm needs (step 7). |
| `network.head_size` | A head from `_heads()` has another width than the algorithm needs. | Make its last layer as wide as the message says. |
| `network.bad_node` | `forward()` reads an observation no agent writes, or two variables give one layer name (`torso_layers_0` and `torso.layers[0]`). | Read only keys the agents write; rename one of the variables. |
| `layer.bad_input` | A layer cannot take what comes in, such as a window larger than the grid. | Change the layer's settings, or the observation. |
| `network.script_error` | The script stopped on an error while it was built, such as `abs(x)` on a value. | Fix the error at the line the message names. For math on a value, call its method: `x.abs()`, `x.clamp(-1.0, 1.0)`, `x.maximum(y)`. |
| `network.no_call_stack` | The game was exported as a release build, which tracks no script call stacks. | Train from the editor or a debug export, or turn on **Always Track Call Stacks** (`debug/settings/gdscript`). |
| `network.not_a_network` | The **Network** field holds a resource that is no network. | Pick a network, or clear the field. |
| `signature.network` | A stopped run's network differs from the behavior's now. | Add the renames the message names (step 8), or start a new run. |

The first one is the easy mistake. This `forward()` looks at a value to decide what to do:

<!-- snippet: networks.data_branch -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x = torso.forward(obs.vector())
	if x > 0.0:
		x = careful.forward(x)
	return x
```
<!-- /snippet -->

It fails with `network.data_branch` at the `if` line. There is no value to look at while the network is recorded,
and a network does the same math for every decision. To let the network choose, give it both paths as layers and let
training weigh them. Writing `if x:` without a comparison, or `x in [...]`, is the same mistake, and GDScript cannot
report it: the condition always comes out the same, so the network silently takes one path.

The other easy mistake is math with GDScript's number functions:

<!-- snippet: networks.number_function -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x = torso.forward(obs.vector())
	return abs(x)
```
<!-- /snippet -->

It fails with `network.script_error` at the `abs` line, and the message names the method that works. GDScript does not
say what the function got, so the same code covers `abs("two")`. Call the value's methods instead. They are steps of
the network, so a choice between two paths can be one too: `maximum` keeps the larger value of each.

<!-- snippet: networks.tensor_methods -->
```gdscript
func forward(obs: RLInputs) -> RLTensor:
	var x := torso.forward(obs.vector())
	var bounded := careful.forward(x).clamp(-1.0, 1.0)
	return bounded.abs().maximum(x)
```
<!-- /snippet -->

An error inside a statement written over several lines points at the statement's first line: GDScript reports no
other. Put a call on a line of its own to find which one failed.

[Troubleshooting](12-troubleshooting.md#network) lists every `network` code.

## What you see

- With the **Network** field empty, the card says which default the algorithm uses and how many weights it has.
- With `CoinNetwork` on the behavior, the card names the script and its 2,502 weights, and the training scene trains
  to the reward goal as before.
- **Show network** opens the network, with each layer's shape, weights and the line that made it.
- After a rename in `_renames()`, **Resume last run** goes on with the run you stopped.

## Next

- [Shipping a model](11-shipping-a-model.md): put the trained model in your game.
- [Observations and sensors](03-observations-and-sensors.md): what the network reads, declared up front.
- [Networks and layers](../research/03-networks-and-layers.md) in the research guide: networks in C#, how a network is
  recorded and stored, and layers of your own.
