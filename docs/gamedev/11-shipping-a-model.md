# 11. Shipping a model

A trained agent is a file. Your game loads it and plays it, with no training, no Academy and no .NET. This chapter
shows how to get the file out of a run, put it into your game, switch between models, and ship the result, also to
the web.

## What you'll build

A play scene for the coin chase that:

- plays a trained model in **Inference** mode,
- switches between a weak model and a strong one while it plays, and loads a model file from disk,
- warns when the agent decides at another rate than the model was trained at,
- runs as a web export without .NET.

## Before you start

You need a trained coin chase from [Getting started](01-getting-started.md): a run on the **Runs** page. The screenshots
show a sample game named `reach_target`, not the coin chase. The pages look the same for every game.

## Steps

### 1. Know the model files

A model is a `.rlmodel` file. It holds the trained network and a header that says what the network expects: the names
and number of its observations, its actions, and how it was trained. The coin chase's model is about 21 KB.

Each run folder holds up to four kinds of model:

| File | What it is | Pick it when |
| --- | --- | --- |
| `best.rlmodel` | The **Best model**: saved when the mean reward over the last **Progress Episodes** episodes was at its highest. | You want the strongest player. This is the default. |
| `model.rlmodel` | The **Latest model**: rewritten after every update. It is the end of training. | The reward was still rising when the run ended. |
| `best_stage_<n>.rlmodel` | The **Best of a lesson**, when you train with a curriculum. | You want the strongest player of an earlier lesson. |
| `stage_<n>_complete.rlmodel` | **Lesson completed**: the model at the moment a lesson was passed. | You want a weaker player of a known level, such as an easy opponent. |

`<n>` counts lessons from 0: `stage_0_complete.rlmodel` is **Lesson 1 complete** in the **Use Model…** dialog, and
`best_stage_0.rlmodel` is **Best of lesson 1**. Lessons are in [Curriculum](07-curriculum.md). When you put a `.rlmodel` file into your project, the editor imports it as
a resource of type `RLModel`. You can then pick it in the Inspector wherever a **Model** is asked for.

### 2. Put a model into the project, or export it

1. Open the **GodotRL** tab, choose **Runs** and click your run.
2. Click **Use Model…** to copy a model into the project and set a behavior to play it. ([Getting started](01-getting-started.md)
   did this once.) Click **Export…** to save a model, or the whole run, outside the project.

**Use Model…** asks, from top to bottom:

- **Model**: **Best model** with its reward, **Best of a lesson**, **Lesson completed** or **Latest model**, each with
  the step it was saved at. The best model is chosen first.
- **Behavior**: the behavior file that will play it. A note under it names the model it plays now, which is replaced.
- **Copied to**: where the file goes, next to the behavior's other models.

The behavior then gets **Mode** Inference and the copied file as its **Model**. The change can be undone with
**Edit > Undo**. When the file or the behavior cannot be written, the dialog stays open and says why.

![The Export dialog: Save, Model, Save to and a note that it saves outside the project](images/11-export-dialog.png)

**Export…** never changes the project. It asks:

- **Save**: **Model file** or **Whole run**.
- **Model**: which model, for a model file.
- **Save to**: the file to write, outside the project. Pick it with the folder button.
- **Contents**: for a whole run, a `.zip` of the run folder, with its checkpoints if you tick **Include the checkpoints**. Use
  it to share a run or to open it in another project.

The **Models** page also lists the models of your project, and **Use for behavior…** there opens the same **Use Model**
dialog for a model that is already in the project.

You can also copy a file by hand from the run folder ([Training](06-training.md), step 7) into your project.

### 3. Play the model

A behavior plays a model when its **Mode** is **Inference** and its **Model** is set. In the Inspector of the behavior
file:

- **Mode**: **Inference**.
- **Model**: the `.rlmodel` file.
- **Decision Period**: the number the model was trained with (step 6).
- **Deterministic** (on): the agent always takes its most likely action. Turn it off to let it vary.

Every agent that uses the behavior file plays the model. The scene needs no Academy, so it plays at normal speed and
runs in any build of your game.

The example scene `coin_play.tscn` is the coin chase with `coin_player.tres`: Inference mode, the strong model,
**Decision Period** 4. Run it with F6. The strong model finds the coin in at least 80 of 100 episodes.

### 4. Switch models while the game plays

A model is a value on the behavior, so a script can change it. Here is a node that holds a weak model and a strong one,
for example as an easy and a hard setting:

<!-- snippet: shipping.models -->
```gdscript
@export var behavior: RLBehavior
@export var rookie: RLModel
@export var expert: RLModel
```
<!-- /snippet -->

Set both in the Inspector: **Behavior** to `coin_player.tres`, **Rookie** to a model from the first updates of a run, and
**Expert** to the best model. Switch with:

<!-- snippet: shipping.switch -->
```gdscript
func play_as_rookie() -> void:
	behavior.model = rookie


func play_as_expert() -> void:
	behavior.model = expert
```
<!-- /snippet -->

The change reaches every agent that uses the behavior. In the example, the rookie finds the coin in fewer than 60 of
100 episodes. The expert, switched in while the same game plays, finds it in at least 80.

### 5. Load a model from a file

A player may download a model, or a modder may drop one into a folder. Load it from disk with `RLModel.load_file`. It
returns `null` and fills a list of problems when the file is not a model:

<!-- snippet: shipping.load_file -->
```gdscript
func play_downloaded(path: String) -> bool:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.load_file(path, problems)
	for problem in problems:
		RLLog.report(problem)
	if model == null:
		return false
	behavior.model = model
	return true
```
<!-- /snippet -->

A file that is no model gives [`model.bad_magic`](12-troubleshooting.md#model), and a missing file `model.unreadable`. A model written by a newer
GodotRL gives `model.too_new`. The problems are logged, and the model in use stays. Use `load_file` for files outside
your project. For a model that is in your project, use the **Model** property or `load()`.

### 6. Match the decision period

An agent does not decide on every physics tick. **Decision Period** is the number of ticks between two decisions. The
model learned to act at one rate, and it records it in its header: the decision period, whether the agent repeated its
action between decisions, and the physics rate. The coin chase's model says 4 ticks at 60 per second, which is 15
decisions per second.

Play it at another rate and it acts as if time runs faster or slower than it learned. The agent warns about it, once per
model:

```text
WARNING: GodotRL: res://models/coin_chaser.rlmodel: The model was trained deciding every 4 physics tick(s); this agent decides every 1, so it may act poorly. [model.decision_period_differs]
```

To fix it, set the behavior's **Decision Period** to the number in the warning. To check from a script, ask the model:

<!-- snippet: shipping.mismatch -->
```gdscript
func warning_for(model: RLModel) -> RLDiagnostic:
	if model.header.training == null:
		return null
	return model.header.training.mismatch_with(behavior.decision_period, model.resource_path)
```
<!-- /snippet -->

It returns `null` when the periods match, and the warning otherwise.

The **Models** page of the **GodotRL** tab shows the same. Choose a model in the list. Its **Decision rate** card gives
**Trained at**, **Decision period** and **Repeat actions**. Its **Used by** card lists the behavior files and scenes that
hold it, and marks a behavior that decides at another period in the warning colour.

![The Models page: Origin, Runs on, Used by, Observations it expects, Actions it chooses and Decision rate for a model of a run (shown for a sample game)](images/11-models-page.png)

The other cards of the page:

- **Origin**: the behavior, the run, when it was saved, the mean reward and the lesson.
- **Runs on**: **GDScript / Web** says that the model plays without .NET. **Format** is the file format
  version and size, and **Decision cost** the time of one decision in GDScript.
- **Observations it expects** and **Actions it chooses**: the header's list. They must match your agent
  ([Observations and sensors](03-observations-and-sensors.md#1-know-the-rules), [Actions](04-actions.md#6-check-and-train)).
- **Network**: the layers of the network, read-only.

The buttons **Use for behavior…** and **Play in current scene** do what they say. **Play in current scene** needs a scene
that already plays the model.

### 7. Ship to any platform, including the web

Agents play models with GDScript, so a model plays in every Godot build, also the standard one, with no .NET. Training
is the only part that needs .NET.

Godot 4 cannot export a C# project to the web. A web game is therefore a GDScript-only project that holds your play
scenes and the models. To make one:

1. Make a new project. Copy these from your project, keeping the paths: `addons/godot_rl/runtime`,
   `addons/godot_rl/editor`, `addons/godot_rl/plugin.cfg` and `addons/godot_rl/plugin.gd`.
2. Turn the plugin on in **Project > Project Settings > Plugins**. It imports `.rlmodel` files.
3. Copy your play scenes, their scripts, the behavior files and the `.rlmodel` files, with their paths.
4. Check that nothing you copied needs C#: no `.cs` script, and no behavior that names an algorithm. A behavior with an
   algorithm holds a C# resource. Give the play behavior none: a training scene holds the algorithm, as in
   [Training](06-training.md). Training scenes stay out of the web project.
5. Open the new project in the standard Godot editor, not the .NET one, of the same version you train with. The .NET
   editor cannot export to the web, even a project without C#: it shows "Exporting to Web is currently not supported
   in Godot 4 when using C#/.NET" and only **Export PCK/ZIP…** works.
6. Install the standard export templates for that version, not the .NET ones: the **Web** templates come only with
   the standard set.
7. Add a **Web** preset in **Project > Export** and click **Export Project…**. Export to a folder outside the
   project, or put an empty `.gdignore` file in the export folder, so the next export does not pack the last one.
8. Open the game from a web server, not as a file. A browser does not load the `.wasm` and `.pck` files of a page
   opened from disk, so the game does not start and the console fills with errors. In the editor, click
   **Run in Browser** (the button at the top right; the preset must be **Runnable**). Or serve the export folder
   yourself, for example with `python3 -m http.server 8000 --directory <export folder>`, and open
   `http://localhost:8000/<name>.html`. A web host such as itch.io serves the files the same way.

The example is checked this way: its play scene depends on no `.cs` file, a project of only these files exports a pack
with the **Web** preset, and the exported pack plays the model and reaches the coin.

## What you see

- The behavior file shows **Mode: Inference** and your model.
- The play scene runs at normal speed and plays the model, in any build of Godot.
- With another **Decision Period** than the model's, the log shows `model.decision_period_differs` once, and the
  **Models** page marks the behavior.
- In the web project, the exported game plays the same model.

## Next

- [Troubleshooting](12-troubleshooting.md): what `model.too_new`, `model.decision_period_differs` and the other model
  messages mean.
- [Training](06-training.md): train a better model, and choose which one to ship.
