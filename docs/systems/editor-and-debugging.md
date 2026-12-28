# Editor and debugging

Watch your agents learn, and find out what is wrong before you train. Your game can report its own problems to
**Check scene**:

<!-- snippet: editor_and_debugging.warn -->
```gdscript
const NO_BEACON := &"beacon.missing"

func _on_episode_begin() -> void:
	if beacon == null:
		RLLog.warn_once(NO_BEACON, "No beacon: set Beacon on this agent.", str(get_path()))
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [check a scene](#check-your-scene-before-you-train) · [read a problem](#read-a-problem) · [watch a run](#watch-a-run) · [read the charts](#read-the-charts) · [read the matches](#read-the-matches) · [compare runs](#compare-and-manage-runs) · [look into a run](#look-into-a-run-or-a-model) · [watch an agent play](#watch-an-agent-play) · [add a chart](#add-a-chart-of-your-own)
- **Advanced:** [report a problem](#report-a-problem-from-your-game) · [add a check](#add-a-check-of-your-own) · [say how to fix it](#say-how-to-fix-it) · [collect problems](#collect-problems-in-code) · [add a card](#add-a-card-to-a-run)
- **Fix a problem:** [my check never runs](#my-check-never-runs) · [my warning is not in the dialog](#my-warning-is-not-in-the-dialog) · [the Agent dock is empty](#the-agent-dock-is-empty) · [no run shows](#the-runs-page-shows-no-run)
- **Look up:** [reference](#reference) · [every code](../reference/diagnostic-codes.md) · [the complete example](#the-complete-example)

---

# Basic

## Check your scene before you train

Open your training scene and choose **Train > Check scene**:

![The Train menu: Train, Train headless, Resume, Preview model, Check scene and Training scene](images/editor-and-debugging-train-menu.png)

It plays the scene for about 200 physics ticks with random actions and trains nothing. A dialog lists what passed and what is
wrong.

![The Check scene dialog of a sample game: ticks beside the number of agents and behaviors, a tip on training speed, the behavior's algorithm, observations and actions, the arenas, and how long the check ran](images/editor-and-debugging-check-scene.png)

A warning lets you train. An error fails the check, and you should fix it first.
**Close** leaves the dialog. **Train**, or **Train anyway** when there are problems, starts the run.

Run it after every change to the agent or the scene.

## Read a problem

Each problem says what is wrong, where it came from, and how to fix it:

> The observation 'to_flag' went outside its range -400.0..400.0 in 196 of 200 steps (last -491.5499); the policy sees it
> clamped.\
> From: Training/Lane/Runner/Agent · to_flag [observation.out_of_range]\
> Fix: Widen the observation's range where its key is declared, so it holds every value the game makes, or scale the
> value into the range before adding it.

Click **Show agent** or **Show node** to select the node it names. The word in brackets is the problem's **code**, and
[every code is listed here](../reference/diagnostic-codes.md). A problem reported through `RLLog` also appears in the
Output panel with the same code. A problem that a check rule finds, such as this one, shows only in the dialog.

Problems show up where you are working:

- In the Inspector of an academy, an agent or a behavior: a **Check** box, before anything runs.
- In the **Check scene** dialog.
- In a dialog, when **Train** cannot start the scene or the game crashes. See [when a launch fails](#when-a-launch-fails).
- On a run's **Overview** tab, in the **Diagnostics** card.
- In the **Output** panel, after `GodotRL:`.

An **Error** means something cannot work. A **Warning** means it runs, but probably not as you meant. An **Info** line is a
summary, with nothing to fix.

## When a launch fails

A game that **Train** started and that crashes, before or during training, opens a dialog. It says when the game closed, shows the last lines it
printed with the errors in red, and names the checkpoint you can go on from. **Copy Output** copies all of the
output the editor kept (about the last million characters), for a bug report.

If you close the game's window yourself, no dialog opens. The status next to the **Train** menu says that the run stopped;
click it to see the same dialog.

## Watch a run

Press **Train**, then open the **GodotRL** tab at the top of the editor:

![The Runs page of sample games: the list of runs, the run's Use Model, Export and Resume buttons, and the episode reward, failure rate, length and success rate charts](images/editor-and-debugging-runs-page.png)

- **Runs** lists every run by scene and behavior. A run that trains is on top, under **Training now**, also when you started
  it with **F5** or **F6**. Click a run to read it. Click its colour square to show or hide its line in the charts.
- **Episode reward** and **Success rate** should rise. An [episode](environments-and-episodes.md) is one attempt, from start to end.
- **Pause** freezes the game. **Stop** ends the run and keeps it, so you can **Resume** it later.
- **Overview** shows the run's settings, network, warnings and files.
- **Models** lists the models of your project and your runs. A **model** is a trained agent saved as a file. See
  [Behaviors and models](behaviors-and-models.md).

A chip next to the **Train** menu shows the speed and progress from anywhere in the editor. Click it to open the run.

<details>
<summary><b>Read more:</b> what the chip says</summary>

While training it shows the behavior, the speed and how far the run is, such as `4.2k sps · 41 %`, plus `lesson 2/4` with a
curriculum. Then it says **Paused**, or how the run ended, such as **Goal reached** or **Finished · best 1.31**. After a
check it says **Scene check passed** or how many problems it found.

</details>

## Read the charts

A run's **Charts** tab plots what training records. **Episode reward** is the big one, and should rise. The tiles above it
show **Steps**, **Speed**, **Elapsed**, **Time left** and **Updates**.

- **Success rate**, **Failure rate**: the share of episodes that ended that way.
- **Length**: steps per episode. In a game won by being quick, it falls.
- **Entropy**: how random the agent still is. It falls as the agent becomes sure.
- **Explained variance**: how well the agent predicts the reward still to come. 1 is perfect, 0 or less is a guess.
- **Policy loss**, **Value loss**, **Gradient norm**: the size of what an update improves. Big jumps mean unstable training.
- **Buffer size**: the steps held for the next update.

Drag across a chart to zoom, and double-click to reset. **Smoothing** calms the lines, and **Raw values** shows the unsmoothed
ones behind them. **Steps** or **Time** picks the horizontal axis, and **Columns** how many charts share a row. Hover to read
the values, and click a group's header to fold it. A number that never changes is shown as text, not as a chart.

If the lines misbehave, see [when it does not learn](../guides/when-it-does-not-learn.md#the-charts-jump-fall-or-stop-rising).

## Read the matches

A run whose agents play [matches](matches-and-teams.md#end-a-match) fills its **Matches** tab: how often each side wins, how many
matches ended in a draw, and how long a match takes in game time. With [self-play](self-play.md#see-who-is-stronger) you also see
the ratings and the saved versions, and can play against them.

## Compare and manage runs

Click the colour squares of two runs to lay their lines over each other. The square beside **Filter runs** turns all of them off or on.
What you turn off stays off when you come back, and a new run starts turned on: turn all off, press **Train**, and you see only the
new one. **Filter runs** narrows the list.

The buttons above a run do the rest: **Use Model…** puts a model in your project, **Export…** saves it elsewhere, **Resume**
continues a stopped run, and **⋯** shows its folder or deletes it.

<details>
<summary><b>Read more:</b> the Overview tab</summary>

**Results** (steps, duration, episodes, final and best reward), **Setup** (the algorithm and settings in force, and the
seed), **Network** (with **Show network**), **Curriculum** and **Diagnostics** when there are any, **Models**, **Scene** and
**Files**. The **Network** tab draws the network layer by layer.

</details>

## Look into a run or a model

Open the **Tools** tab of a run or a model and pick a tool. **Weights** shows how each layer's weights are spread:

![The Weights tool: a table of the layers with their shape, mean, spread and largest value, one row chosen, and that layer's histogram and heatmap below](images/editor-and-debugging-weights.png)

- **Weights** says when something looks wrong, such as units that always give the same. Click a layer to see its histogram.
- **Training health** checks a run for bad signs, such as an agent that stopped exploring, and says what to try. It updates while
  the run trains.

![The Training health tool on a healthy run: a green line for each check, with the chart behind it](images/editor-and-debugging-training-health.png)

The other tools work on a **recording** of the agent playing. Press **Record…** on their page to make one.

- **Observations** finds mistakes in what the agent sees, such as a value that never changes. See
  [check what it saw](../guides/when-it-does-not-learn.md#the-agent-does-not-see-what-it-needs).
- **Play results** shows how well a model plays, and whether another one plays differently. See
  [Compare two models](../guides/compare-two-models.md).
- **Input attribution** shows which part of a picture, or which observations, made the agent act as it did. See
  [Why did the agent do that?](../guides/why-did-the-agent-do-that.md)
- **Filters** shows what the image layers of a network react to.

A grey tool says what it needs. Your options are kept for the next time. Each card's menu copies its data as CSV or saves a picture.
The tab needs the .NET build of Godot and a built project. To add a tool, see [Write a tool](../guides/write-a-tool.md).

## Watch an agent play

To see a trained model play, set the [behavior](behaviors-and-models.md#add-a-behavior)'s **Mode** to **Inference**, give it a **Model**, and play the scene.
**Train > Preview model** plays the scene too, with the models its behaviors name.

While the game runs, open the **Agent** dock next to the Inspector and pick an agent, in its list or in the scene tree:

![The Agent dock of a sample game: the agent picker, Episode, Reward by source with a graph, Observations with range bars, Actions, and the Continue, Step once and End episode buttons](images/editor-and-debugging-agent-dock.png)

It shows what the agent sees, what it is paid for and what it does.

- **Episode**: its number, the step out of **Max Decisions**, and the time.
- **Reward**: each source, for the last step and the episode. A source appears after it first pays.
- **Match**: the agent's side, its opponents and who plays each of them. It also says why an agent waits: it sits out, is paused,
  or it is not its turn. It shows when the environment has two sides.
- **Observations**: each value on a bar over its range.
- **Actions**: what it chose, and which choices were forbidden.

- The pause button on a reward row stops the game after a step that paid it.
- **Step once** runs one physics tick. **Continue** runs on.
- **End episode** ends this agent's episode.

To check what the agent sees, play it yourself. Give it [`_heuristic()`](agents.md#play-it-yourself), your own code that
picks its actions, and set **Mode** to **Heuristic**. Move around and watch **Observations**. A value outside its range
changes colour.

## Add a chart of your own

Name a number that only your game knows and record it: see
[Chart a number from your game](rewards.md#chart-a-number-from-your-game). The **Runs** page draws its chart in the
**Game** group.

<details>
<summary><b>Read more:</b> charting numbers you already have</summary>

On the **Charts** tab, **Chart > Chart of metrics…** puts any recorded metrics in one chart, as lines or stacked. The
charts you add are saved in `res://godot_rl/chart_layout.tres`, so your team sees them too. **Chart > Reset layout…**
returns to the default charts. A built-in chart can be hidden in its own menu, and **Chart > Hidden charts** brings it back.

</details>

---

# Advanced

## Report a problem from your game

Use `RLLog.warn_once()` with a code of your own and the node's path:

<!-- snippet: editor_and_debugging.warn -->
```gdscript
const NO_BEACON := &"beacon.missing"

func _on_episode_begin() -> void:
	if beacon == null:
		RLLog.warn_once(NO_BEACON, "No beacon: set Beacon on this agent.", str(get_path()))
```
<!-- /snippet -->

It warns once for each code and path, in the Output panel and in the **Check scene** dialog. Start the code with a word of
your own, so it never meets one of GodotRL's.

## Add a check of your own

Extend `RLSceneCheckRule` in a new script. The next **Check scene** runs it:

<!-- snippet: editor_and_debugging.rule -->
```gdscript
class_name BeaconTimeLimitRule
extends RLSceneCheckRule

const NO_TIME_LIMIT := &"beacon.no_time_limit"

func observe_agent(agent: Node, _core: RefCounted, _writer: RLObservationWriter, check: RLSceneCheck) -> void:
	if agent is BeaconAgent and agent.max_decisions == 0:
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NO_TIME_LIMIT,
				str(agent.get_path()), "Max Decisions is 0: an episode may never end."))
```
<!-- /snippet -->

You register nothing: the `class_name` is enough.

> [!NOTE]
> A rule runs in every scene check of your project. Test for your own agent class first.

<details>
<summary><b>Read more:</b> when a rule is called</summary>

A check makes a new rule object each time. `observe_agent()` runs after every physics tick, once for each agent.
`finish()` runs once at the end: report there what you counted over the whole check. `check.add()` keeps one diagnostic
for each code and path, so reporting every tick is fine. An `INFO` diagnostic shows as a passed line.

</details>

## Say how to fix it

Add an `RLCheckAdvice` script for your code. Its sentence shows as **Fix:** in the dialog:

<!-- snippet: editor_and_debugging.advice -->
```gdscript
@tool
class_name BeaconTimeLimitAdvice
extends RLCheckAdvice

func codes() -> Array[StringName]:
	return [BeaconTimeLimitRule.NO_TIME_LIMIT]

func how_to_fix(_diagnostic: RLDiagnostic) -> String:
	return "Set Max Decisions on the agent."
```
<!-- /snippet -->

The editor looks for advice once. After you add an advice, restart the editor, or turn the plugin off and on.

## Collect problems in code

Add a listener to get every reported diagnostic as an object, from GDScript and C# alike:

<!-- snippet: editor_and_debugging.listen -->
```gdscript
var problems: Array[RLDiagnostic] = []

func _enter_tree() -> void:
	RLLog.add_listener(remember)

func _exit_tree() -> void:
	RLLog.remove_listener(remember)

func remember(diagnostic: RLDiagnostic) -> void:
	problems.append(diagnostic)
```
<!-- /snippet -->

`diagnostic.format()` gives the one-line form, `<path>: <message> [<code>]`. Compare `code` in your logic, never the
message.

## Add a card to a run

Extend `RLRunCard` to show something of your own on a run's **Overview** tab:

<!-- snippet: editor_and_debugging.card -->
```gdscript
@tool
class_name BeaconRunCard
extends RLRunCard

func title() -> String:
	return "Beacon"
```
<!-- /snippet -->

Make its nodes in `build_body()`, and only change their values in `show()`:

<!-- snippet: editor_and_debugging.card_body -->
```gdscript
var label: Label

func build_body(_context: RLEditorContext) -> Control:
	label = Label.new()
	return label

func show(entry: RLRunEntry) -> void:
	label.text = "%d walks to the beacon" % entry.progress().episodes
```
<!-- /snippet -->

Hide it where it has nothing to say:

<!-- snippet: editor_and_debugging.card_relevant -->
```gdscript
func is_relevant(entry: RLRunEntry) -> bool:
	return entry.run.behavior == "beacon_walker"
```
<!-- /snippet -->

`entry` is the run you are looking at. A card is editor code, so it needs `@tool`, and so does the advice above. The
editor finds cards when the plugin starts: after you add one, restart the editor, or turn the plugin off and on.

<details>
<summary><b>Read more:</b> the other places you can add to</summary>

The editor is built from views, and it finds yours the same way. Extend the base of the place you want:

- `RLScreenPage`: a page beside **Runs** and **Models**.
- `RLRunTab`, `RLRunStat`, `RLRunAction`: a tab, a tile or a button of a run.
- `RLModelTab`, `RLModelCard`, `RLModelAction`: the same for the **Models** page.
- `RLAgentDockSection`: a section of the **Agent** dock.
- `RLLauncherEntry`: an entry of the **Train** menu.
- `RLInspectorSection`: rows in the Inspector.
- `RLEditorAction`: a command under **Project > Tools**.
- `RLChartEntry`: a new kind of chart in the **Chart** menu. `RLMetricChart` is the built-in one to read.

</details>

---

# Fix a problem

## My check never runs

The script needs a `class_name` and must extend `RLSceneCheckRule`. The editor learns a new `class_name` when it scans the
project. Outside the editor, run this once:

```sh
godot --headless --path . --import
```

## My warning is not in the dialog

`RLLog.warn()` only writes to the Output panel. The dialog shows diagnostics, which have a code.

❌ **Wrong**

<!-- snippet: editor_and_debugging.warn_wrong -->
```gdscript
RLLog.warn("No beacon: set Beacon on this agent.")
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: editor_and_debugging.warn -->
```gdscript
const NO_BEACON := &"beacon.missing"

func _on_episode_begin() -> void:
	if beacon == null:
		RLLog.warn_once(NO_BEACON, "No beacon: set Beacon on this agent.", str(get_path()))
```
<!-- /snippet -->

## The Agent dock is empty

The dock follows a game that the editor runs. Play the scene, then pick an agent or press the refresh button.

## The Runs page shows no run

The page says why:

- **No runs yet.** Nothing has trained. **Check scene** never makes a run.
- **Starting the run…** The game has not reported yet. If the game stops before it does, a dialog
  [shows what it printed](#when-a-launch-fails).
- **Training from the editor needs the .NET editor.** Open the project in the .NET build of Godot.

A scene you play with **F6** shows here only when it trains: it has an `RLAcademy` and a behavior in **Train** mode.

A run that shows but does not learn is covered in [When it does not learn](../guides/when-it-does-not-learn.md).

---

# Reference

## RLSceneCheckRule

<!-- api: RLSceneCheckRule -->
**Functions you override**

- `order() -> int`: Where the rule runs among the others, and so where its lines go: lower first.
- `observe_agent(agent: Node, core: RefCounted, writer: RLObservationWriter, check: RLSceneCheck)`: Look at an agent here. Runs after every physics tick of the check, once for each agent.
- `finish(status: RefCounted, check: RLSceneCheck)`: Report what you collected here. Runs once, when the check ends.
<!-- /api -->

## RLDiagnostic

<!-- api: RLDiagnostic -->
**Properties**

- `severity`: How bad the problem is.
- `code`: What kind of problem it is, such as `observation.out_of_range`. Code compares this, never the message.
- `path`: Where the problem is: a node path, a file or a setting's name. Empty when it has no place.
- `message`: What is wrong, in words.

**Functions you call**

- `make(severity: RLSeverity, code: StringName, path: String, message: String) -> RLDiagnostic`: A new diagnostic with the four values.
- `format() -> String`: The one-line form: `<path>: <message> [<code>]`, or `<message> [<code>]` without a path.

**Enums**

- `RLSeverity`: How bad a problem is.
  - `INFO`: A line that says something passed or what will run.
  - `WARNING`: Worth a look; the run goes on.
  - `ERROR`: Something is broken; it fails the scene check.
<!-- /api -->

## RLLog

For GDScript:

<!-- api: RLLog -->
**Functions you call**

- `info(message: String)`: Prints a line. It is no diagnostic: the scene check does not see it.
- `warn(message: String)`: Shows a warning. It is no diagnostic: the scene check does not see it.
- `error(message: String)`: Shows an error. It is no diagnostic: the scene check does not see it.
- `report(diagnostic: RLDiagnostic)`: Shows a diagnostic as its severity says and hands it to the listeners, every time it is called.
- `warn_once(code: StringName, message: String, path := "")`: Reports a warning the first time this code is seen at this path, and stays quiet after that.
- `error_once(code: StringName, message: String, path := "")`: Like `warn_once()`, for an error.
- `is_new(code: StringName, path := "") -> bool`: True the first time this code and path are asked about, and records them: `warn_once()` and `error_once()` then stay quiet for the pair.
- `add_listener(listener: Callable)`: Calls `listener(diagnostic: RLDiagnostic)` with every diagnostic reported from now on, the C# ones included.
- `remove_listener(listener: Callable)`: Stops calling a listener; remove yours before its node goes away.
<!-- /api -->

For C#, in the namespace `GodotRL.Diagnostics`. Subscribe to its `Reported` event to get every diagnostic reported from
C#. A GDScript listener (`add_listener()`) gets those and the GDScript ones.

<!-- api: RLLog (C#) -->
**Properties**

- `Writer`: Where messages go. Console by default; the Godot runtime installs a GD.* writer.

**Functions you call**

- `Info(string message)`: Writes a line. It is no diagnostic: the scene check does not see it.
- `Warn(string message)`: Writes a warning. It is no diagnostic: the scene check does not see it.
- `Error(string message)`: Writes an error. It is no diagnostic: the scene check does not see it.
- `Report(Diagnostic diagnostic)`: Writes a diagnostic and raises `Reported`, every time it is called.
- `WarnOnce(DiagnosticCode code, string message, string path = "")`: Reports a warning the first time this code is seen at this path, and stays quiet after that.
- `ErrorOnce(DiagnosticCode code, string message, string path = "")`: Like `WarnOnce`, for an error.
- `IsNew(DiagnosticCode code, string path = "") -> bool`: True when `code` has not been reported for `path` yet.
<!-- /api -->

## RLRunCard

A card of a run's **Overview** tab. It is built on `RLCard`, which is built on `RLEditorView`: override the required
functions of all three.

<!-- api: RLRunCard -->
**Functions you override**

- `column() -> RLColumn`: The column the card sits in; the left one unless overridden.
- `is_relevant(entry: RLRunEntry) -> bool`: False while the card has nothing to say about `entry` (Curriculum on a run without lessons): it is hidden.
- `show(entry: RLRunEntry)` (required): Shows `entry` in the body.

**Enums**

- `RLColumn`: The two columns of the Overview tab.
  - `LEFT`
  - `RIGHT`
<!-- /api -->

## RLCard

<!-- api: RLCard -->
**Functions you override**

- `heading() -> String`: The text of the card's header; the title by default.
- `hint() -> String`: Dim text at the right end of the header ("must match the agent"); empty for none.
- `build_body(context: RLEditorContext) -> Control` (required): The card's body, under its header; made once.
- `is_relevant(subject) -> bool`: False while the card has nothing to say about `subject`: the host hides it.
- `show(subject)` (required): Shows `subject` in the body.
<!-- /api -->

## RLEditorView

<!-- api: RLEditorView -->
**Functions you override**

- `title() -> String` (required): The view's name where the host shows one (a tab, a section header, a menu entry).
- `order() -> int`: Where the view goes among its host's views (lower first).
- `icon_name() -> StringName`: An editor icon's name (EditorIcons) shown beside the title; empty for none.
- `is_available(context: RLEditorContext) -> bool`: False to leave the view out (for example a view that needs something this editor lacks).
<!-- /api -->

## RLCheckAdvice

<!-- api: RLCheckAdvice -->
**Functions you override**

- `codes() -> Array[StringName]` (required): The diagnostic codes this advice answers for (`RLDiagnostic.code`).
- `how_to_fix(diagnostic: RLDiagnostic) -> String` (required): What to change to fix `diagnostic`, one sentence; empty when it has nothing to add.
<!-- /api -->

## The complete example

<details>
<summary>The agent that warns about a missing beacon</summary>

<!-- snippet: editor_and_debugging.whole_agent -->
```gdscript
class_name BeaconAgent
extends RLAgent2D
## Walks left or right to a beacon.

const SPEED := 200.0
const SIGHT := 400.0
const REACH := 16.0

static var TO_BEACON := RLObservationKey.scalar(&"to_beacon", -SIGHT, SIGHT)
static var ARRIVED := RLRewardSource.named(&"arrived")

class Actions:
	extends RLActionSet
	@export_range(-1.0, 1.0) var move := 0.0


var act := Actions.new()

@export var beacon: Node2D

@onready var walker := get_parent() as Node2D


const NO_BEACON := &"beacon.missing"

func _on_episode_begin() -> void:
	if beacon == null:
		RLLog.warn_once(NO_BEACON, "No beacon: set Beacon on this agent.", str(get_path()))


func _on_episode_ended(_summary: RLEpisodeSummary) -> void:
	walker.position.x = 0.0


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_BEACON, to_beacon())


func _on_actions() -> void:
	walker.position.x += act.move * SPEED * get_physics_process_delta_time()
	if beacon != null and absf(to_beacon()) < REACH:
		add_reward(1.0, ARRIVED)
		end_episode(RL.EpisodeResult.SUCCESS)


func to_beacon() -> float:
	return 0.0 if beacon == null else beacon.position.x - walker.position.x
```
<!-- /snippet -->

</details>

---

**Next:** [Academy and training](academy-and-training.md) · [Behaviors and models](behaviors-and-models.md) ·
[Rewards](rewards.md)
