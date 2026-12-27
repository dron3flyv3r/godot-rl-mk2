# Behaviors and models

A **behavior** (`RLBehavior`) says whether your agents learn, play a trained **model** (a `.rlmodel` file) or obey your keys.

<!-- snippet: behaviors_and_models.play_trained -->
```gdscript
@export var behavior: RLBehavior
@export var expert: RLModel


func play_trained() -> void:
	behavior.model = expert
	behavior.mode = RLBehavior.BehaviorMode.INFERENCE
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [add a behavior](#add-a-behavior) · [choose who plays](#choose-who-plays) · [play with your keyboard](#play-with-your-keyboard) · [use a trained model](#use-a-trained-model) · [switch models](#switch-models-while-the-game-plays) · [play difficulty levels](#play-difficulty-levels) · [give one agent its own model](#give-one-agent-its-own-model) · [load a player's model](#load-a-players-model-file) · [keep the decision rate](#keep-the-decision-rate) · [share a model](#share-a-model) · [look inside a model](#look-inside-a-model) · [ship your game](#ship-your-game-also-to-the-web)
- **Advanced:** [read a model](#read-what-a-model-expects) · [run a model yourself](#run-a-model-yourself) · [use C#](#use-a-model-from-c) · [the model file](#the-model-file) · [check an export](#check-a-model-against-its-training) · [write a layer kernel](#write-a-layer-kernel) · [write a memory kernel](#write-a-memory-kernel) · [write a head kernel](#write-a-head-kernel) · [check a kernel](#check-a-kernel-against-c)
- **Fix a problem:** [the agent moves at random](#the-agent-moves-at-random) · [the agent does not move](#the-agent-does-not-move) · [it plays worse than in training](#it-plays-worse-than-in-training) · [the model file does not load](#the-model-file-does-not-load)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Add a behavior

Make a new `RLBehavior` resource, save it as a file, and drop it in the **Behavior** field of your agent:

```text
coin_chaser.tres (RLBehavior)
├── used by: Level 1 / Player / Agent
└── used by: Level 2 / Player / Agent
```

Every agent that holds the same file shares its settings and its model. The name of the file is the name of the behavior,
unless you fill in **Behavior Name**.

## Choose who plays

Set **Mode** on the behavior:

- **Train**: the agents learn. It needs an `RLAcademy` in the scene, see [Academy and training](academy-and-training.md).
- **Inference**: the agents play the behavior's **Model**.
- **Heuristic**: your code plays, in the agent's `_heuristic()`.

A script can change it while the game runs:

<!-- snippet: behaviors_and_models.keyboard -->
```gdscript
func take_over(keyboard: bool) -> void:
	if keyboard:
		behavior.mode = RLBehavior.BehaviorMode.HEURISTIC
	else:
		behavior.mode = RLBehavior.BehaviorMode.INFERENCE
```
<!-- /snippet -->

The new mode applies from each agent's next decision.

> [!NOTE]
> An agent with no behavior at all plays in **Heuristic** mode.

## Play with your keyboard

Set the actions from input in `_heuristic()`:

<!-- snippet: basic_setup.heuristic -->
```gdscript
func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
```
<!-- /snippet -->

Use it to check that your game, rewards and episodes work before you train. See [Actions](actions.md).

## Use a trained model

A trained model is in the folder of its training **run**. To put one into your game:

1. Open the **GodotRL** tab, choose **Runs** and click your run.
2. Click **Use Model…**.
3. Pick the **Model** and the **Behavior**, then confirm.

The model is copied into your project, to the place **Copied to** shows, next to the behavior's other models. The
behavior gets **Mode** Inference and that file as its **Model**. **Edit > Undo** takes the change back. You can also set
both fields by hand in the Inspector, or copy a `.rlmodel` file from the run folder yourself. The editor imports it as an
`RLModel` resource.

**Best model** is chosen first: it was saved when the reward was highest. **Latest model** is the end of training. With a
[curriculum](curriculum.md) you can also pick a model of one lesson, for example as an easy opponent.

> [!NOTE]
> Playing needs no `RLAcademy` and no .NET. The game runs at its normal speed.

<details>
<summary><b>Read more:</b> the files in a run folder, and Deterministic</summary>

`best.rlmodel` is the best model, saved when the mean reward over the last **Progress Episodes** episodes was at its
highest, and `model.rlmodel` the latest one, rewritten after every update. A curriculum adds `best_stage_0.rlmodel` (the best
of lesson 1) and `stage_0_complete.rlmodel` (lesson 1 completed), counting from 0. In the dialog, point at **Best model** or **Latest
model** in the **Model** list to see the step it was saved at. The dialog stays open with the reason when a file or the behavior cannot be written.

With **Deterministic** on, the agent always takes its most likely action. Turn it off to make it less predictable. Set it
before the game starts: an agent reads it when it starts to play a model.

The **Train** menu also has **Preview model**. It plays your scene with the models your behaviors name, and trains nothing.

</details>

## Switch models while the game plays

Keep the models in exported variables, for example an easy one and a hard one:

<!-- snippet: shipping.models -->
```gdscript
@export var behavior: RLBehavior
@export var rookie: RLModel
@export var expert: RLModel
```
<!-- /snippet -->

Then give the behavior the one you want:

<!-- snippet: shipping.switch -->
```gdscript
func play_as_rookie() -> void:
	behavior.model = rookie


func play_as_expert() -> void:
	behavior.model = expert
```
<!-- /snippet -->

Every agent that uses the behavior changes at its next decision.

## Play difficulty levels

An `RLModelSet` holds the same agent at several strengths. You make one from a self-play run, with
[**Export opponents…**](self-play.md#make-difficulty-levels). Drag the file onto an `@export`, and choose a level:

<!-- snippet: shipping.play_level -->
```gdscript
func play_level(index: int) -> void:
	behavior.model = levels.entry(index).model_for(behavior)
```
<!-- /snippet -->

Each level knows its rating, so you can also find a fair opponent for your player:

<!-- snippet: shipping.play_near -->
```gdscript
func play_near(player_rating: float) -> void:
	behavior.model = levels.closest_to_rating(player_rating).model_for(behavior)
```
<!-- /snippet -->

`strongest()` and `weakest()` give the ends of the list. It all works in a web game too.

## Give one agent its own model

Copy the behavior first, so the other agents keep theirs:

<!-- snippet: behaviors_and_models.own_model -->
```gdscript
func give_own_model(agent: RLAgent2D, model: RLModel) -> void:
	var own: RLBehavior = agent.behavior.duplicate()
	own.model = model
	agent.behavior = own
```
<!-- /snippet -->

`RLAgent3D` works the same way.

## Load a player's model file

A player can download a model or make one. Load it from disk with `RLModel.load_file()`:

<!-- snippet: behaviors_and_models.player_model -->
```gdscript
func use_player_model(path: String) -> void:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.load_file(path, problems)
	if model != null:
		behavior.model = model
	for problem in problems:
		RLLog.report(problem)
```
<!-- /snippet -->

A file that cannot be read returns `null`, and `problems` says why, for example `model.bad_magic` for a file that is no
model or `model.unreadable` for a missing one. The model in use stays.

> [!WARNING]
> Use `load_file()` only for files from outside your project. An exported game does not hold your project's `.rlmodel`
> files as they were, so use the **Model** field or `load()` for those.

The new model must fit the agent: the same number of observation values and the same actions.

## Keep the decision rate

A model learns to decide at one rate. Ask it whether your behavior uses the same:

<!-- snippet: shipping.mismatch -->
```gdscript
func warning_for(model: RLModel) -> RLDiagnostic:
	if model.header.training == null:
		return null
	return model.header.training.mismatch_with(behavior.decision_period, model.resource_path)
```
<!-- /snippet -->

The answer is `null` when **Decision Period** matches, and also when the model file records no decision rate. An agent
that plays a model at another period also warns by itself, once per model (`model.decision_period_differs`).

<details>
<summary><b>Read more:</b> why the rate matters</summary>

**Decision Period** is the number of physics ticks between two decisions. A model trained at 4 ticks, at 60 ticks a second,
expects to decide 15 times a second. If it decides every tick, its actions last a quarter as long as it learned, so it
overshoots or reacts to changes that look too small.

The file records the period, whether the action repeated between decisions, and the physics rate. The **Models** page of
the **GodotRL** tab shows them, and marks behaviors that use another period.

</details>

## Share a model

A model is one file, so you can send it to someone. On the **Runs** page, click your run and then **Export…**:

- **Save**: **Model file** for one model, or **Whole run** for a `.zip` of the run folder.
- **Model**: which one, for a model file.
- **Save to**: a place outside the project.
- **Contents**: for a whole run, tick **Include the checkpoints** to add them. Use it to open the run in another project.

**Export…** never changes your project. The other person copies the `.rlmodel` file into their project and sets it as **Model**. Their agent needs the same
observations and actions.

## Look inside a model

Open the **GodotRL** tab, choose **Models** and click a model:

![The Models page, with the cards Origin, Runs on, Used by, Observations it expects, Actions it chooses and Decision rate (a model of a sample game)](images/behaviors-and-models-page.png)

- **Origin**: the behavior, the run, when it was saved, the mean reward and the lesson.
- **Runs on**: whether it plays without .NET (**GDScript / Web**), the file format and size, and the **Decision cost** in GDScript.
  A game with .NET decides much faster.
- **Used by**: the behavior files and scenes that hold it. One that decides at another rate is marked.
- **Observations it expects** and **Actions it chooses**: these must match your agent.
- **Decision rate**: **Trained at**, **Decision period** and **Repeat actions**.

The **Network** tab draws the model's layers. **Use for behavior…** opens the same dialog as **Use Model…**.
**Play in current scene** runs the open scene with this model. The scene can use the model already, or have agents with the behavior it
was trained for, so you can look at a model a run kept before you use it. Your scene and behaviors stay as they are.

## Ship your game, also to the web

A game for desktop needs nothing extra: export it as usual. The .NET editor's export carries .NET along, so players install nothing,
and its agents run their models in C#. The standard editor's export runs them in GDScript.

The .NET editor cannot export to the web, and its desktop exports carry .NET along. **Export without .NET** does both without it:

1. Install the standard Godot, not the .NET one, of the version you train with, and its export templates (**Editor > Manage
   Export Templates** in that Godot).
2. In your own project, add a preset in **Project > Export**, such as **Web**, and set its **Export Path**. Export to a folder
   outside the project, or put an empty `.gdignore` file in the export folder, so the next export does not pack the last one.
3. Choose **Project > Tools > GodotRL: Export without .NET…**, pick the preset, and click **Export**.

GodotRL finds the standard Godot on your PATH or beside the editor. If it does not, click **Choose…**.

The dialog lists what is different in the exported game:

- **Arena copies stop the export.** `RLArenaCopies` always trains, so its agents would act at random. Add your training scenes to the
  preset's exclude filter (**Resources** tab), for example `*/train*.tscn`.
- **Training types become empty stand-ins.** An `RLAcademy` in a game scene and an **Algorithm** on a behavior may stay: they still
  load, but nothing trains, and a method you call on one does nothing.
- **A behavior in Train mode** acts at random in the game. Set its **Mode** to Inference and give it a model.
- **Your own C# stops the export.** Write it in GDScript. If the game does not need the script, such as a test, add it to the
  preset's exclude filter.

Your project is not changed: the export is made from a copy.

A browser does not open the game from disk. Put the folder on a web host such as itch.io, or serve it yourself and open
`http://localhost:8000/<name>.html`:

```sh
python3 -m http.server 8000 --directory <export folder>
```

<details>
<summary><b>Read more:</b> export from the command line</summary>

A build server can do the same. Build the C# project first:

```sh
godot-mono --headless --path . --script res://addons/godot_rl/editor/export/export_cli.gd -- Web
```

Add `--debug` for a debug build and `--godot=<path>` to name the standard Godot. It exits with 1 when the game was not exported.

</details>

---

# Advanced

## Read what a model expects

`RLModel.header` lists the observations and actions of the model:

<!-- snippet: behaviors_and_models.read_header -->
```gdscript
static func print_shape(model: RLModel) -> void:
	var header := model.header
	print(header.observation_names)
	for action in header.actions:
		print(action["name"], " ", action["size"])
```
<!-- /snippet -->

`header.training` holds the decision rate, and `header.metadata` where the model came from. `training` is `null` when the
file does not record it.

A model you got as bytes, such as a download, needs no file:

<!-- snippet: behaviors_and_models.from_bytes -->
```gdscript
static func from_download(body: PackedByteArray) -> RLModel:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.from_bytes(body, problems)
	for problem in problems:
		RLLog.report(problem)
	return model
```
<!-- /snippet -->

## Run a model yourself

`shared_policy()` gives the model ready to run. Ask it for a policy agent (`RLPolicyAgent`), and ask that for actions:

<!-- snippet: models.act_gd -->
```gdscript
static func act(model: RLModel, observation: PackedFloat32Array, problems: Array[RLDiagnostic]) -> float:
	var policy := model.shared_policy(problems)
	if policy == null:
		return NAN
	var agent := policy.new_agent(1)
	return agent.act(observation, PackedByteArray())[0]
```
<!-- /snippet -->

Load the file first, and show what was wrong with it:

<!-- snippet: models.load -->
```gdscript
static func load_model(path: String) -> RLModel:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.load_file(path, problems)
	for problem in problems:
		push_warning(problem.format())
	return model
```
<!-- /snippet -->

An `RLPolicy` is shared by every agent that plays the model. In a game with .NET it runs the network in
C#, in every other game in GDScript, so it runs wherever Godot runs. Both choose the same actions, except when two choices are so close that
rounding decides. `RLPolicy.from_model()` always gives the GDScript one.

A model with a layer of your own needs that layer's kernel in the language it runs in. If C# cannot run a model, the game uses GDScript
and warns once with `inference.csharp_unavailable`. If GDScript cannot either, the policy is `null` and `problems` names the node, with
`inference.no_kernel`.

To let an agent in a scene play it, give it a copy of its behavior:

<!-- snippet: models.behavior -->
```gdscript
static func inference_behavior(file: RLBehavior, model: RLModel) -> RLBehavior:
	var behavior: RLBehavior = file.duplicate()
	behavior.mode = RLBehavior.BehaviorMode.INFERENCE
	behavior.model = model
	return behavior
```
<!-- /snippet -->

The observation values are in the order of the header's names. The actions come back in the order of its actions: a choice
is the number of the chosen option, a range is its value.

A policy agent also keeps the memory of a model that has one:

<!-- snippet: behaviors_and_models.memory -->
```gdscript
static func play_episode(policy: RLPolicy, observations: Array[PackedFloat32Array]) -> PackedFloat32Array:
	var agent := policy.new_agent(1)
	var chosen := PackedFloat32Array()
	for observation in observations:
		chosen.append(agent.act(observation, PackedByteArray())[0])
	return chosen
```
<!-- /snippet -->

Call `agent.reset_memory()` when a new episode starts. `act()` returns an array that the next call overwrites, so copy
what you keep.

For many observations at once, without memory, use the policy itself:

<!-- snippet: behaviors_and_models.act_rows -->
```gdscript
static func act_rows(model: RLModel, observations: PackedFloat32Array, rows: int) -> PackedFloat32Array:
	var policy := model.shared_policy()
	var rng := RandomNumberGenerator.new()
	var no_masks := PackedByteArray()
	var deterministic := true
	var temperature := 1.0
	return policy.act(observations, no_masks, rows, deterministic, temperature, rng).duplicate()
```
<!-- /snippet -->

<details>
<summary><b>Read more:</b> masks and temperature</summary>

A mask has one byte per choice of every choice action: 0 forbids that choice. An empty array allows everything.

The fourth argument of `policy.act()` is `deterministic`. When it is `false`, the next one, the temperature,
controls how much choices vary: below 1 favours the likely ones, above 1 evens them out.

</details>

## Use a model from C#

`GodotRL.Models.ModelFile` reads the same file without Godot. A bad file returns `null` and fills the diagnostics:

<!-- snippet: models.read -->
```csharp
var diagnostics = new DiagnosticList();
var model = ModelFile.Read(_path, diagnostics);
var header = model!.Header;
```
<!-- /snippet -->

`GodotRL.Inference.Policy` runs it. `Policy.Load` throws a `DiagnosticException` when the file cannot run:

<!-- snippet: models.act -->
```csharp
var policy = Policy.Load(_path, new DiagnosticList());
var agent = new PolicyAgent(policy, new Rng(1));
float[] observation = [0f, 0f, 1f];
float action = agent.Act(observation, mask: default)[0];
```
<!-- /snippet -->

A `Policy` is one per behavior and not thread-safe. It also writes what is wrong into the list you pass. A `PolicyAgent`
is one agent's use of it, with its own random numbers and memory. The actions come back in the order of the header's
actions.

A file that is no model is a diagnostic, never an exception:

<!-- snippet: models.broken -->
```csharp
var diagnostics = new DiagnosticList();
var model = ModelFile.FromBytes("not a model"u8, diagnostics);
```
<!-- /snippet -->

To play a model in an environment with no training, give `TrainingLoop.Evaluate` a `PolicyDecider`. It returns the mean
reward and length of the episodes:

<!-- snippet: models.evaluate -->
```csharp
var result = TrainingLoop.Evaluate(new CueEnv(count: 8), new PolicyDecider(policy), episodes: 50, SeedSequence.Root(9));
```
<!-- /snippet -->

## The model file

An `.rlmodel` file is, in this order: the four bytes `GDRL`, a 16-bit format version (now 5), a 32-bit header length,
a JSON header of that length, and the weights as 32-bit floats. Numbers are little endian.

The header holds:

- `observation`: the size, the name of each value and the inputs.
- `actions`: one entry for each action, with its `kind` (`discrete` or `continuous`), `head`, `size` and labels.
- `graph`: every node of the computation, with its inputs and where its weights are. It is all a model needs, the
  observation scaling included.
- `settings`: values that may change when it plays, such as the sampling `temperature`.
- `weight_count`, `signature`, `level` (`final` or `intermediate`) and `training` (the decision rate).
- `metadata`: text by text. The plugin writes `origin_run`, `origin_behavior`, `origin_scene`, `origin_steps`,
  `origin_reward` and `verified_by`. A [curriculum](curriculum.md) adds its lesson, and a callback adds its own keys in
  `OnExport`.

## Check a model against its training

Every model a run writes is checked against the network that trained it. You can run the check yourself:

<!-- snippet: models.verify -->
```csharp
var report = ModelExport.Verify(model, _trained, new VerifyCases(Rows: 32));
var gaps = ModelExport.GdScriptGaps(model.Header.Graph);
```
<!-- /snippet -->

`Verify` plays the same random observations and masks through the file and through the training network. Every output
must be within `ModelExport.Tolerance` (`1e-4`, relative). `VerifyCases` sets the rows (64 by default), the seed and the
masks. Its `RequireGdScript` is on by default, so an op without a GDScript kernel fails; turn it off for a model that
only plays in C#. `GdScriptGaps` lists those ops.

## Write a layer kernel

A **kernel** is the GDScript code that runs one part of a model. A network layer you added in C#
([Networks and layers](networks-and-layers.md)) needs one, or its models play only in games with .NET.

To add it, add one file: a `class_name` script that extends `RLLayerKernel`, whose `id()` is the layer's id. The built-in
one to read beside it is the kernel of `LayerNorm`, in `addons/godot_rl/runtime/inference/kernels/norm_kernels.gd`.

<!-- snippet: behaviors_and_models.layer_class -->
```gdscript
class_name GuidePreluKernel
extends RLLayerKernel

const SLOPE := &"slope"

var _gain := 1.0
var _slope := PackedFloat32Array()


func id() -> StringName:
	return &"guide.prelu"
```
<!-- /snippet -->

Read the layer's settings and weights once:

<!-- snippet: behaviors_and_models.layer_setup -->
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

Then compute the output, for every row:

<!-- snippet: behaviors_and_models.layer_run -->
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

GodotRL finds the class by itself. There is nothing to register.

> [!NOTE]
> Write into `output_rows(rows)` and keep other arrays in variables. Then playing allocates nothing.

## Write a memory kernel

For a layer that remembers, extend `RLRecurrentKernel`. Say how much it remembers and how it starts:

<!-- snippet: behaviors_and_models.memory_state -->
```gdscript
func state_size() -> int:
	return 1


func reset_state() -> PackedFloat64Array:
	return PackedFloat64Array([0.0])
```
<!-- /snippet -->

Then compute the output from the input and the old state, and keep the new state:

<!-- snippet: behaviors_and_models.memory_step -->
```gdscript
func run_step(inputs: Array[PackedFloat64Array], state: PackedFloat64Array, rows: int) -> PackedFloat64Array:
	var output := output_rows(rows)
	_next.resize(rows)
	for row in rows:
		_next[row] = maxf(state[row], inputs[0][row])
		output[row] = _next[row]
	return output


func next_state() -> PackedFloat64Array:
	return _next
```
<!-- /snippet -->

Each agent holds its own state. It starts again at every episode.

## Write a head kernel

A **head** turns the network's numbers into one action. A head you added in C# needs a GDScript twin that extends
`RLHeadKernel`. It says how many numbers it reads and writes:

<!-- snippet: behaviors_and_models.head_sizes -->
```gdscript
func id() -> StringName:
	return &"guide.clipped_mean"


func parameter_size() -> int:
	return branch.size


func value_size() -> int:
	return branch.size
```
<!-- /snippet -->

And it writes the action:

<!-- snippet: behaviors_and_models.head_act -->
```gdscript
func act(parameters: PackedFloat64Array, p_offset: int, _mask: PackedByteArray, _m_offset: int,
		_deterministic: bool, _temperature: float, _rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void:
	for k in branch.size:
		var unit := clampf(parameters[p_offset + k], -1.0, 1.0)
		action[a_offset + k] = remap(unit, -1.0, 1.0, branch.low, branch.high)
```
<!-- /snippet -->

`branch` is the action it decides, with its `size`, `low` and `high`.

## Check a kernel against C#

A **golden** is a file with inputs and the answers C# gives for them. Write one, with its model beside it, from a C# test:

<!-- snippet: models.golden -->
```csharp
ModelExport.WriteGoldens(model, new VerifyCases(Rows: 16), golden);
```
<!-- /snippet -->

Then run the same rows in GDScript and compare:

<!-- snippet: models.golden_replay -->
```gdscript
## What the GDScript runtime answers differently from the golden's C# answers; empty when it agrees.
static func mismatches(golden: Dictionary, folder: String) -> PackedStringArray:
	var problems := PackedStringArray()
	var diagnostics: Array[RLDiagnostic] = []
	var model := RLModel.load_file(folder.path_join(golden["model"]), diagnostics)
	var policy: RLPolicy = RLPolicy.from_model(model, diagnostics) if model != null else null
	if policy == null:
		for diagnostic in diagnostics:
			problems.append(diagnostic.format())
		return problems
	var rows := int(golden["rows"])
	var tolerance := float(golden["tolerance"])
	var observations := PackedFloat32Array(_flat(golden["observations"]))
	var expected := _flat(golden["parameters"])
	var parameters := policy.parameters(observations, rows)
	for i in expected.size():
		if absf(parameters[i] - float(expected[i])) > tolerance * (1.0 + absf(float(expected[i]))):
			problems.append("parameter %d is %s, the golden says %s" % [i, parameters[i], expected[i]])
	var masks := PackedByteArray(_flat(golden["masks"]))
	var actions := policy.act(observations, masks, rows, true, 1.0, RandomNumberGenerator.new())
	var chosen := _flat(golden["actions"])
	for i in chosen.size():
		if actions[i] != float(chosen[i]):
			problems.append("action %d is %s, the golden says %s" % [i, actions[i], chosen[i]])
	return problems
```
<!-- /snippet -->

`golden` is the golden file read with `JSON.parse_string()`, and `folder` the folder it is in. It holds the observation
rows, the masks, C#'s raw network outputs and its deterministic actions, and how close the two must be,
`ModelExport.GoldenTolerance` (`1e-5`). GodotRL's own tests in its repository keep goldens this way: one fails when a
committed file is stale, another replays them all in GDScript. To check a new op or layer, write a golden that uses it.

---

# Fix a problem

## The agent moves at random

Its **Mode** is **Train**, and nothing is training. The log says `agent.random_without_training`. Train from the **Train**
menu, or set **Mode** to **Inference** to play a model.

## The agent does not move

Read the log. With `agent.no_model`, the **Mode** is **Inference** and **Model** is empty. With a `binding.` code, the
model does not fit the agent: it was trained with other observations or actions. Use a model of this agent, or train again.

## It plays worse than in training

Look for `model.decision_period_differs` in the log. Set **Decision Period** to the number it names.

## The model file does not load

- `model.unreadable`: the file is not there. In an exported game, use `load()` for your project's models.
- `model.bad_magic`: it is not a model file.
- `model.too_new`: a newer GodotRL wrote it. Update the plugin.
- `model.too_old`: its format is no longer read. Export it again from its run.
- `model.truncated` or `model.bad_header`: the file is cut short or damaged. Export or copy it again.
- `inference.no_kernel`: a layer has no GDScript kernel, and the game has no .NET. [Write one](#write-a-layer-kernel).

## The game has .NET, but a decision is slow

Look for `inference.csharp_unavailable` in the log: C# could not run the model, so it plays in GDScript. The message says why.

---

# Reference

## RLBehavior

<!-- api: RLBehavior -->
**Settings in the Inspector**

- **Behavior Name** (`behavior_name`): The name of the behavior in training, runs and model files. Empty: the name of the resource file.
- **Mode** (`mode`, default `TRAIN`): Whether the agents train, play the Model or obey your `_heuristic()`. A change applies from the next decision.
- **Model** (`model`): The trained model the agents play in Inference mode.
- **Deterministic** (`deterministic`, default `true`): Always take the most likely action. Off: the agent draws its actions by their probabilities, so it varies. An agent reads it when it starts to play a model, so set it before that.
- **Decision Mode** (`decision_mode`, default `PERIODIC`): Whether the agents decide at a steady rate or only when the game asks. An agent can set its own.
- **Decision Period** (`decision_period`, default `1`): Physics ticks between two decisions, in **Periodic** mode. An agent can set its own.
- **Repeat Actions** (`repeat_actions`, default `true`): Call `_on_actions()` with the last actions on the ticks between two decisions too, in **Periodic** mode. An agent can set its own.
- **Spread Decisions** (`spread_decisions`, default `false`): Share the agents' decisions out over the ticks of a **Decision Period**, so many agents do not all decide in one tick. Each agent's first decision in an episode waits for its turn, less than one period. For a finished game: training ignores it.
- **Override Algorithm** (`override_algorithm`, default `false`): Train this behavior with its own Algorithm instead of the Academy's **Default Algorithm**.
- **Algorithm** (`algorithm`): The algorithm that trains this behavior, used while Override Algorithm is on. Playing a model does not use it, and it may stay set in a game you export without .NET.
- **Network** (`network`): The network to train: a script that extends `RLNetwork` (GDScript) or `RLCsNetwork` (C#). Empty: the algorithm's default network.

**Functions you call**

- `get_display_name() -> String`: The Behavior Name, or the file name of the resource when that is empty.

**Enums**

- `BehaviorMode`: What the agents do: TRAIN learns under an `RLAcademy`, INFERENCE plays the Model, HEURISTIC runs your `_heuristic()`.
  - `TRAIN`
  - `INFERENCE`
  - `HEURISTIC`
- `DecisionMode`: When the agents decide. PERIODIC: every **Decision Period**. `ON_REQUEST`: only when the game calls `request_decision()`, for turns.
  - `PERIODIC`
  - `ON_REQUEST`
<!-- /api -->

## RLModel

<!-- api: RLModel -->
**Settings in the Inspector**

- **Header** (`header`): What the model expects and how it was trained.
- **Weights** (`weights`): The learned numbers of the network, all layers in one array.

**Functions you call**

- `from_bytes(bytes: PackedByteArray, diagnostics: Array[RLDiagnostic] = []) -> RLModel`: The model in `bytes`, such as a download. Null when it is not a model that can be read; `diagnostics` then says why.
- `load_file(path: String, diagnostics: Array[RLDiagnostic] = []) -> RLModel`: Reads a model file from disk, such as one a player brings. Null when it cannot; `diagnostics` then says why.
- `block(offset: int, count: int) -> PackedFloat32Array`: A copy of `count` weights starting at `offset`.
- `shared_policy(diagnostics: Array[RLDiagnostic] = []) -> RLPolicy`: The `RLPolicy` that runs this model, shared by everyone who asks while one of them holds it. Null when the model cannot run; `diagnostics` then says why.
<!-- /api -->

## RLModelSet

<!-- api: RLModelSet -->
**Settings in the Inspector**

- **Entries** (`entries`): The opponents, in any order.

**Functions you call**

- `size() -> int`: How many levels there are.
- `entry(index: int) -> RLModelSetEntry`: The opponent at `index`; null when there is none.
- `closest_to_rating(rating: float) -> RLModelSetEntry`: The opponent whose rating is nearest to `rating`; null when the set is empty. Of two as near, the weaker one.
- `weakest() -> RLModelSetEntry`: The opponent with the lowest rating; null when the set is empty.
- `strongest() -> RLModelSetEntry`: The opponent with the highest rating; null when the set is empty.
<!-- /api -->

## RLModelSetEntry

<!-- api: RLModelSetEntry -->
**Settings in the Inspector**

- **Label** (`label`, default `""`): The name your game shows, such as "Hard".
- **Rating** (`rating`, default `0.0`): How strong it is. Ratings compare only within one training run.
- **Models** (`models`): One model; for a team of several behaviors, one for each.

**Functions you call**

- `model_for(behavior: RLBehavior) -> RLModel`: The model that plays `behavior`; null when the entry has none. A single model plays any behavior.
<!-- /api -->

## RLModelHeader

<!-- api: RLModelHeader -->
**Settings in the Inspector**

- **Version** (`version`, default `0`): The version of the file format.
- **Level** (`level`, default `&"final"`): `final`, or `intermediate` for a model saved on the way, such as at the end of a lesson.
- **Observation Size** (`observation_size`, default `0`): How many observation values the model reads at each decision.
- **Observation Names** (`observation_names`): One name per observation value, when the file has them.
- **Observation Inputs** (`observation_inputs`): The parts of an observation row, each with a `name` and a `shape`, in row order.
- **Actions** (`actions`): One dictionary per action, with its `name`, `kind` (discrete or continuous), `head` and `size`, and where the file has them `low`, `high` and `labels`.
- **Graph** (`graph`): The network as a list of nodes, each with its `op`, its inputs and where its weights are.
- **Settings** (`settings`): Settings the model lists for playing it, each with `name`, `default`, `min` and `max`. Agents do not read them.
- **Signature** (`signature`): What the model was made for, to tell whether two models fit the same agent.
- **Weight Count** (`weight_count`, default `0`): How many weights the model holds.
- **Training** (`training`): The decision rate the model was trained at; null when the file does not say.
- **Metadata** (`metadata`): Text about where the model came from, such as its run and reward.

**Functions you call**

- `trained_as() -> String`: The name of the behavior the model was trained as; empty when the file does not say.
- `observation_offsets() -> Dictionary`: Where each observation part starts in a row, by the part's name.
<!-- /api -->

## RLTrainingConditions

<!-- api: RLTrainingConditions -->
**Settings in the Inspector**

- **Decision Period** (`decision_period`, default `1`): Physics ticks between two decisions.
- **Repeat Actions** (`repeat_actions`, default `false`): Whether the agents repeated their last action on the ticks between decisions.
- **Physics Ticks Per Second** (`physics_ticks_per_second`, default `60`): Physics ticks in a second of game time.
- **On Request** (`on_request`, default `false`): The agents decided only when the game asked, so they had no steady rate.

**Functions you call**

- `decisions_per_second() -> float`: How many decisions a second the model was trained at: 4 ticks at 60 per second give 15. It says nothing when `on_request` is on.
- `mismatch_with(period: int, model_path: String, asked := false) -> RLDiagnostic`: The warning for playing the model at the decision period `period`, or only when the game asks (`asked`); null when it matches. `model_path` names the model in the warning.
<!-- /api -->

## RLPolicy

<!-- api: RLPolicy -->
**Properties**

- `model`: The model this policy runs.

**Functions you call**

- `from_model(model: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLPolicy`: Makes a policy of its own for `model` that runs in GDScript, also in a .NET game. Null when the model cannot run so; `diagnostics` then says why. To play a model, `RLModel.shared_policy()` is what you want: it is faster in a .NET game.
- `new_agent(seed: int) -> RLPolicyAgent`: A policy agent (`RLPolicyAgent`), with its own random numbers (started from `seed`) and its own memory. Call its `act(observation, mask)` for the actions of one decision, and `reset_memory()` when an episode starts.
- `act(observations: PackedFloat32Array, masks: PackedByteArray, rows: int, deterministic: bool, temperature: float, rng: RandomNumberGenerator, state := PackedFloat64Array()) -> PackedFloat32Array`: The actions for `rows` observation rows laid end to end, in the order of the header's actions. An empty `masks` allows every choice. The array is reused by the next call: copy it to keep it.
- `parameters(observations: PackedFloat32Array, rows: int) -> PackedFloat64Array`: The network's raw output for `rows` rows, before actions are picked (such as one score per choice). Use it to check a kernel against the numbers you expect. Memory starts empty.
<!-- /api -->

## RLLayerKernel

<!-- api: RLLayerKernel -->
**Properties**

- `output_size`: Values the layer gives for one row. Set it in `setup()`.
- `output_shape`: The shape of one output row when it is not a flat list, such as [height, width, filters] after a convolution.

**Functions you override**

- `id() -> StringName` (required): The name of the layer in the model file, the same as the C# layer's.
- `setup(context: RLKernelSetup)` (required): Read the layer's settings and weights and set `output_size`. Called once.
- `run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array` (required): Compute the output of `rows` rows. `inputs` holds one array per input of the layer, rows end to end.

**Functions you call**

- `state_size() -> int`: Numbers the layer remembers for one row: 0 for a layer without memory.
- `output_rows(rows: int) -> PackedFloat64Array`: The array to write the output into and return. It is reused, so playing allocates nothing.
<!-- /api -->

## RLRecurrentKernel

<!-- api: RLRecurrentKernel -->
**Functions you override**

- `state_size() -> int` (required): How many numbers the layer remembers for one row.
- `reset_state() -> PackedFloat64Array` (required): The state at the start of an episode, `state_size()` numbers.
- `run_step(inputs: Array[PackedFloat64Array], state: PackedFloat64Array, rows: int) -> PackedFloat64Array` (required): Compute the output of `rows` rows from `inputs` and `state` (the rows' states end to end), and keep the new state for `next_state()`.
- `next_state() -> PackedFloat64Array` (required): The state the last `run_step()` produced.
<!-- /api -->

## RLKernelSetup

<!-- api: RLKernelSetup -->
**Properties**

- `node`: The layer as the model file describes it.
- `input_sizes`: Values per row of each input.
- `input_shapes`: The shape of one row of each input, such as [height, width, channels] for a grid and [size] for a flat one.
- `model`: The model being loaded.
- `diagnostics`: The problems found so far; `fail()` adds to it.
- `failed`: True after `fail()`, also from the helpers below.

**Functions you call**

- `weights(name: StringName) -> PackedFloat32Array`: The layer's weights called `name`. Fails when there are none.
- `has_weights(name: StringName) -> bool`: Whether the layer has weights called `name`, for an optional one such as a bias.
- `weights_of_size(name: StringName, count: int) -> PackedFloat32Array`: The weights called `name`, which must hold exactly `count` values.
- `node_id() -> String`: The layer's name in the model, for messages.
- `whole(key: String, fallback := 0) -> int`: A whole-number setting of the layer; `fallback` when the layer does not have it.
- `number(key: String, fallback: float) -> float`: A number setting of the layer; `fallback` when the layer does not have it.
- `text(key: String, fallback := "") -> StringName`: A text setting of the layer; `fallback` when the layer does not have it.
- `require_inputs(count: int) -> bool`: Fails and returns false unless the layer has exactly `count` inputs.
- `fail(message: String)`: Stops the load: `message` is reported with the layer's name, and the model gets no policy.
<!-- /api -->

## RLHeadKernel

<!-- api: RLHeadKernel -->
**Properties**

- `branch`: The action this kernel decides: its `name`, `kind`, `size` (choices or values) and range `low` to `high`.

**Functions you override**

- `id() -> StringName` (required): The name of the head in the model file, the same as the C# head's.
- `parameter_size() -> int` (required): How many numbers the network gives this action.
- `value_size() -> int` (required): How many numbers the action is made of (1 for a choice).
- `mask_size() -> int`: Entries the action has in the mask: one per choice for a choice, none for a range. Override it when yours differs.
- `preview_size() -> int`: Numbers a preview of the action has: one per choice, or two per value of a range. Override it when yours differs.
- `act(parameters: PackedFloat64Array, p_offset: int, mask: PackedByteArray, m_offset: int, deterministic: bool, temperature: float, rng: RandomNumberGenerator, action: PackedFloat32Array, a_offset: int)` (required): Read `parameters` from `p_offset` and `mask` from `m_offset`, and write the action into `action` from `a_offset`, in the action's own range.
<!-- /api -->

## The complete example

<details>
<summary>A settings menu that chooses who plays</summary>

<!-- snippet: behaviors_and_models.whole_menu -->
```gdscript
class_name CoinModelMenu
extends Node
## The settings menu of a coin game: who plays, and with which model.

@export var behavior: RLBehavior
@export var expert: RLModel


func play_trained() -> void:
	behavior.model = expert
	behavior.mode = RLBehavior.BehaviorMode.INFERENCE


func take_over(keyboard: bool) -> void:
	if keyboard:
		behavior.mode = RLBehavior.BehaviorMode.HEURISTIC
	else:
		behavior.mode = RLBehavior.BehaviorMode.INFERENCE


func give_own_model(agent: RLAgent2D, model: RLModel) -> void:
	var own: RLBehavior = agent.behavior.duplicate()
	own.model = model
	agent.behavior = own


func use_player_model(path: String) -> void:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.load_file(path, problems)
	if model != null:
		behavior.model = model
	for problem in problems:
		RLLog.report(problem)
```
<!-- /snippet -->

</details>

<details>
<summary>A head kernel</summary>

<!-- snippet: behaviors_and_models.whole_head -->
```gdscript
class_name GuideClippedMeanHead
extends RLHeadKernel
## A head of its own for range actions: one number per value, clipped into the action's range.


func id() -> StringName:
	return &"guide.clipped_mean"


func parameter_size() -> int:
	return branch.size


func value_size() -> int:
	return branch.size


func act(parameters: PackedFloat64Array, p_offset: int, _mask: PackedByteArray, _m_offset: int,
		_deterministic: bool, _temperature: float, _rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void:
	for k in branch.size:
		var unit := clampf(parameters[p_offset + k], -1.0, 1.0)
		action[a_offset + k] = remap(unit, -1.0, 1.0, branch.low, branch.high)
```
<!-- /snippet -->

</details>

<details>
<summary>A memory kernel</summary>

<!-- snippet: behaviors_and_models.whole_memory -->
```gdscript
class_name GuidePeakKernel
extends RLRecurrentKernel
## A memory layer of its own: it remembers the largest value it has seen in the episode.

var _next := PackedFloat64Array()


func id() -> StringName:
	return &"guide.peak"


func setup(context: RLKernelSetup) -> void:
	if context.require_inputs(1) and context.input_sizes[0] != 1:
		context.fail("The peak layer reads one value.")
	output_size = 1


func state_size() -> int:
	return 1


func reset_state() -> PackedFloat64Array:
	return PackedFloat64Array([0.0])


func run_step(inputs: Array[PackedFloat64Array], state: PackedFloat64Array, rows: int) -> PackedFloat64Array:
	var output := output_rows(rows)
	_next.resize(rows)
	for row in rows:
		_next[row] = maxf(state[row], inputs[0][row])
		output[row] = _next[row]
	return output


func next_state() -> PackedFloat64Array:
	return _next
```
<!-- /snippet -->

</details>

---

**Next:** [Academy and training](academy-and-training.md) · [Networks and layers](networks-and-layers.md) ·
[Editor and debugging](editor-and-debugging.md)
