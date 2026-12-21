# 8. Models and inference

In this chapter you read a trained model from code, play it without any training, and check that the two inference
runtimes, C# and GDScript, give the same answers. A **model** is a trained policy saved as a file that agents can
play. Playing a model is called **inference**.

A game developer drops a model on an agent's behavior and plays. You do the same steps by hand, which is what you need
to evaluate a model in a script, to ship it in a build without .NET, or to add a layer that must run in both runtimes.

## What you'll build

- A C# check that trains the cue game from [chapter 5](05-training-loop.md), reads the model file the run wrote, plays it,
  compares it with the training network, and writes a golden file for the GDScript runtime.
- A GDScript player that loads the model of a real training run of the line scene, asks it for actions, and plays it in
  an agent.
- A GDScript replay of a golden: the check that the GDScript runtime agrees with C#.

## Before you start

You need [chapter 5](05-training-loop.md). For the GDScript half you need a trained model; the example trains one
with the Academy and reads `model.rlmodel` from the run folder.

## Steps

### 1. Know the file

A `.rlmodel` file is a header and then numbers:

| Part | Content |
|---|---|
| `GDRL` | Four bytes: the magic. |
| version | A 16-bit number, little endian. The format is at version 5. |
| header length | A 32-bit number, little endian. |
| header | UTF-8 JSON of that length. |
| weights | 32-bit floats, little endian, to the end of the file. |

The JSON header holds:

- `observation`: the size, the names of each value, and the inputs.
- `actions`: one entry per action branch, with its `kind` (`discrete` or `continuous`), `head`, `size` and labels.
- `graph`: the computation. A list of nodes (`linear`, an activation, a Gaussian head, and so on), each with its inputs
  and where its weights are in the weights part (`offset` and `count`). The graph is the whole model: the observation
  normalization is part of it. There is no other code a model needs.
- `settings`: values an agent may change when it plays, such as the sampling temperature.
- `weight_count`, `signature`, `level` (`final` or `intermediate`), `training` (the decision period it was trained at,
  written by the Academy) and `metadata`.

The `metadata` is a map of text to text. The plugin writes `origin_run`, `origin_behavior`, `origin_scene`,
`origin_steps`, `origin_reward`, and `verified_by` (see step 4). A curriculum adds `curriculum_lesson`, and a
callback adds its own keys in `OnExport` (the `research_best_reward` key of `PlateauWatch`).

Read it in C# with `ModelFile.Read`. A bad file is never an exception. The method returns `null` and fills the
`DiagnosticList` you pass:

<!-- snippet: models.read -->
```csharp
var diagnostics = new DiagnosticList();
var model = ModelFile.Read(_path, diagnostics);
var header = model!.Header;
```
<!-- /snippet -->

<!-- snippet: models.broken -->
```csharp
var diagnostics = new DiagnosticList();
var model = ModelFile.FromBytes("not a model"u8, diagnostics);
```
<!-- /snippet -->

### 2. Play a model in C#

`Policy.Load` turns a file into a `Policy`, the inference runtime (one per behavior; it is not thread-safe). Unlike
`ModelFile.Read` it throws a `DiagnosticException` when the file cannot run, and writes the same problems into the
`DiagnosticList`. A `PolicyAgent` is one agent's use of a policy: its own random numbers and, for a policy with memory,
its own state. It returns the action values in the order of the header's branches:

<!-- snippet: models.act -->
```csharp
var policy = Policy.Load(_path, new DiagnosticList());
var agent = new PolicyAgent(policy, new Rng(1));
float[] cueTwo = [0f, 0f, 1f];
float button = agent.Act(cueTwo, mask: default)[0];
```
<!-- /snippet -->

To play a model in an environment, give `TrainingLoop.Evaluate` a `PolicyDecider`. It plays episodes with no training
and returns their mean reward and length:

<!-- snippet: models.evaluate -->
```csharp
var result = TrainingLoop.Evaluate(new CueEnv(count: 8), new PolicyDecider(policy), episodes: 50, SeedSequence.Root(9));
```
<!-- /snippet -->

### 3. Play a model in GDScript

The GDScript runtime is what runs in a build that has no .NET, such as a web export ([Shipping a
model](../gamedev/11-shipping-a-model.md) shows the game's side). It reads the same file. It is
written in GDScript with no native code, so it runs wherever Godot runs. Three classes make it:

- `RLModel`: the file. `RLModel.load_file(path, problems)` returns `null` and fills `problems` (an array of
  `RLDiagnostic`) when it cannot read it. `RLModel.from_bytes` reads bytes you have in memory, from a download for
  example.
- `RLPolicy`: the runtime of one model, shared by every agent that plays it. `model.shared_policy(problems)` makes it
  once. It returns `null` and fills `problems` when the model cannot run in GDScript: a file with a layer that has no
  GDScript kernel loads, and its policy reports `inference.no_kernel` with the node.
- `RLPolicyAgent`: one agent's use of a policy, from `policy.new_agent(seed)`.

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

The array `act` returns belongs to the policy and the next call overwrites it. Copy it when you keep it.

An agent in a scene plays a model without your code. Set its behavior's **Mode** to **Inference** and give it the
model:

<!-- snippet: models.behavior -->
```gdscript
static func inference_behavior(file: RLBehavior, model: RLModel) -> RLBehavior:
	var behavior: RLBehavior = file.duplicate()
	behavior.mode = RLBehavior.BehaviorMode.INFERENCE
	behavior.model = model
	return behavior
```
<!-- /snippet -->

### 4. Check a model against its training

Export runs a check on every model it writes, and you can run it yourself. `ModelExport.Verify` plays the same
random observation rows (and masks) through the file, on the C# runtime, and through the network that trained it. It
reports the largest difference. A model passes when every output is within `ModelExport.Tolerance` (`1e-4`, relative).
It also checks that the GDScript runtime has a kernel for every op in the graph:

<!-- snippet: models.verify -->
```csharp
var report = ModelExport.Verify(model, _trained, new VerifyCases(Rows: 32));
var gaps = ModelExport.GdScriptGaps(model.Header.Graph);
```
<!-- /snippet -->

`VerifyCases` sets how many rows (64 by default), the seed, and whether masks are used. `RequireGdScript` is true by
default. Turn it off for a model that only ever plays in C#, such as one with an op that has no GDScript kernel.

### 5. Check the GDScript runtime against C#

A **golden** is a file that records what the C# runtime answers for a set of inputs. The GDScript runtime must give the
same numbers, within `ModelExport.GoldenTolerance` (`1e-5`). `WriteGoldens` writes `<name>.golden.json` and the model
beside it:

<!-- snippet: models.golden -->
```csharp
ModelExport.WriteGoldens(model, new VerifyCases(Rows: 16), golden);
```
<!-- /snippet -->

The golden holds the observation rows and masks, the C# runtime's parameter rows (logits, means and log standard
deviations) and its deterministic actions. A GDScript test loads the model beside it, runs the same rows, and compares:

<!-- snippet: models.golden_replay -->
```gdscript
## What the GDScript runtime answers differently from the golden's C# answers; empty when it agrees.
static func mismatches(golden: Dictionary, folder: String) -> PackedStringArray:
	var problems := PackedStringArray()
	var diagnostics: Array[RLDiagnostic] = []
	var model := RLModel.load_file(folder.path_join(golden["model"]), diagnostics)
	var policy: RLPolicy = model.shared_policy(diagnostics) if model != null else null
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

The repository's own goldens are in `tests/fixtures/goldens/`. `GoldenTests` regenerates each one and fails when the committed
file is stale (`GODOTRL_UPDATE_GOLDEN=1` rewrites them). `tests/godot/inference/test_goldens.gd` replays every file
on the GDScript runtime. To check a new op or layer, add a golden that uses it and replay it the same way. A layer of your
own needs a GDScript kernel first ([Networks and layers](03-networks-and-layers.md#14-write-the-gdscript-kernel)), and
[Testing extensions](10-testing-extensions.md) shows the other checks.

## What you see

- `ModelFile.Read` returns the header: one branch named `button` of size 3, and the metadata keys, including
  `verified_by` set to `csharp`.
- `PolicyAgent` presses the button of the lit cue every time, and `TrainingLoop.Evaluate` returns a mean reward above 7 of
  8 over 50 episodes.
- The GDScript player walks to the target on the right or on the left, in at least 80% of 30 episodes, and the golden
  replay finds no mismatch.

The C# parts run in `tests/GodotRL.Core.Tests/Research/Models/ModelGuideTests.cs`. The GDScript parts run in
`tests/godot/guide/research/models/test_models.gd`: it trains a model with a real Academy, loads it with the player,
plays it in an agent, and replays a golden. The test also shows that a broken file is a diagnostic and that a golden
that disagrees is reported.

## Next

- [9. Extending the editor](09-extending-the-editor.md): add a card to a model on the Models page.
- [5. The training loop](05-training-loop.md): the run that wrote the model.
- [6. Curriculum and modules](06-curriculum-and-modules.md): the lesson a model was trained in is in its metadata.
