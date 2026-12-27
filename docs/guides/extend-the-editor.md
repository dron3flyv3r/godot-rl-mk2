# Extend the editor

Show your own numbers on the GodotRL screen, and teach **Check scene** to find your game's mistakes. Each is one new
script:

<!-- snippet: editor_views.card_show -->
```gdscript
func show(entry: RLRunEntry) -> void:
	var plateau := entry.section(PlateauSection) as PlateauSection
	var best := "-" if plateau.best_reward == null else "%.2f" % plateau.best_reward
	grid.set_value(BEST, best, "The best mean reward the watch has seen")
	grid.set_value(SINCE_BEST, "%d of %d" % [plateau.updates_since_best, plateau.patience], "The run ends when this reaches the second number")
```
<!-- /snippet -->

**Steps:** [read the section](#read-the-section) · [show it on a card](#show-it-on-a-card) · [add a check](#add-a-check) · [say how to fix it](#say-how-to-fix-it) · [pick another place](#pick-another-place) · [test it](#test-it)

## What you'll build

Four GDScript files for the staircase scene of [Write an Academy module](write-a-module.md):

```text
plateau_section.gd        reads what PlateauWatch wrote
plateau_run_card.gd       a card on a run's Overview tab
line_reachable_rule.gd    fails the check when a target is too far
line_reachable_advice.gd  says how to fix that
```

An editor **view** is a script that extends the base of the place it appears in. The editor finds views by `class_name`.

> [!WARNING]
> Start every editor script with `@tool`. Without it the editor does not run its methods, and they return nothing.

## Read the section

`PlateauWatch` writes a [run section](../systems/training-loop-and-modules.md#add-a-section-to-the-run) into `run.json`.
Its GDScript reader extends `RLRunSection` and names the same key:

<!-- snippet: editor_views.section_keys -->
```gdscript
class Keys:
	const SECTION := "research.plateau"
	const PATIENCE := "patience"
	const UPDATES_SINCE_BEST := "updates_since_best"
	const BEST_REWARD := "best_reward"
```
<!-- /snippet -->

<!-- snippet: editor_views.section_read -->
```gdscript
func key() -> StringName:
	return Keys.SECTION


func read(data: Dictionary) -> void:
	present = not data.is_empty()
	patience = int(data.get(Keys.PATIENCE, 0))
	updates_since_best = int(data.get(Keys.UPDATES_SINCE_BEST, 0))
	best_reward = number_or_null(data.get(Keys.BEST_REWARD))
```
<!-- /snippet -->

<details>
<summary>The whole reader</summary>

<!-- snippet: editor_views.reader_file -->
```gdscript
@tool
class_name PlateauSection
extends RLRunSection


class Keys:
	const SECTION := "research.plateau"
	const PATIENCE := "patience"
	const UPDATES_SINCE_BEST := "updates_since_best"
	const BEST_REWARD := "best_reward"


var present := false
var patience := 0
var updates_since_best := 0
var best_reward: Variant = null


func key() -> StringName:
	return Keys.SECTION


func read(data: Dictionary) -> void:
	present = not data.is_empty()
	patience = int(data.get(Keys.PATIENCE, 0))
	updates_since_best = int(data.get(Keys.UPDATES_SINCE_BEST, 0))
	best_reward = number_or_null(data.get(Keys.BEST_REWARD))
```
<!-- /snippet -->

</details>

`best_reward` stays `null` when the section lacks it, so an unknown reward never shows as zero. Nothing generates this twin, so keep the names in step by
hand, and [test it](#test-it) on a section a real run wrote.

## Show it on a card

A card extends `RLRunCard`, says where it goes, and makes its nodes once:

<!-- snippet: editor_views.card_body -->
```gdscript
func build_body(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


func is_relevant(entry: RLRunEntry) -> bool:
	return (entry.section(PlateauSection) as PlateauSection).present
```
<!-- /snippet -->

`is_relevant` hides it for a run without the section. `show()`, at the top of this page, only sets values, so it can run on
every update. `entry.section(PlateauSection)` reads the live status while the run trains and `run.json` afterwards.

The **Overview** tab puts each card in the column its `column()` names (left unless you say), in `order()`, under its
`heading()` and `hint()`.

<details>
<summary>The whole card</summary>

<!-- snippet: editor_views.card_file -->
```gdscript
@tool
class_name PlateauRunCard
extends RLRunCard

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")

const BEST := "Best reward"
const SINCE_BEST := "Updates since best"

var grid: ValueGrid


func title() -> String:
	return "Plateau watch"


func order() -> int:
	return 40


func build_body(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


func is_relevant(entry: RLRunEntry) -> bool:
	return (entry.section(PlateauSection) as PlateauSection).present


func show(entry: RLRunEntry) -> void:
	var plateau := entry.section(PlateauSection) as PlateauSection
	var best := "-" if plateau.best_reward == null else "%.2f" % plateau.best_reward
	grid.set_value(BEST, best, "The best mean reward the watch has seen")
	grid.set_value(SINCE_BEST, "%d of %d" % [plateau.updates_since_best, plateau.patience], "The run ends when this reaches the second number")
```
<!-- /snippet -->

</details>

> [!NOTE]
> Make nodes in `build()` or `build_body()`, never in a field initializer: the editor makes every view when it starts and
> drops the ones it does not use.

<details>
<summary><b>Read more:</b> the controls you can use</summary>

`ValueGrid` is part of the UI kit in `addons/godot_rl/editor/ui`. The kit scripts have no `class_name`, so preload them by
path. Take colors and sizes from `RLTheme`, so your view follows the user's theme.

- `ValueGrid`: captions and values in two columns, a tooltip per row.
- `SectionHeader`: a title bar like the Inspector's. `ViewHeader`: the row over a view, with its controls.
- `StatTile`: a caption over a value. `Chip`: a small pill with a short word. `InfoBox`: a titled box of lines.
- `ColumnFlow`: as many equal columns as fit. `ActionBar`: buttons for one subject, with a "⋯" menu.
- `SideList`: the list with a filter and colour squares of the **Runs** and **Models** pages.
- `RangeBar`: where a value sits in a range. `SegmentedControl`: one choice of a row. `RLChart`: a line chart, one series per run.

`set_value` and the other kit controls only touch a node whose text differs.

</details>

## Add a check

The [scene check](../systems/editor-and-debugging.md#check-your-scene-before-you-train) calls a rule after every tick, for
every agent. A rule extends `RLSceneCheckRule`:

<!-- snippet: editor_views.rule_observe -->
```gdscript
func observe_agent(agent: Node, _core: RefCounted, _writer: RLObservationWriter, _check: RLSceneCheck) -> void:
	if agent is LineAgent and agent.max_decisions > 0 and absf(agent.target) > agent.max_decisions:
		_unreachable[agent.get_path()] = [absf(agent.target), agent.max_decisions]
```
<!-- /snippet -->

`UNREACHABLE` is a `StringName` constant on the rule, so code never types the code as a string. Once, at the end, report
what you found:

<!-- snippet: editor_views.rule_finish -->
```gdscript
func finish(_status: RefCounted, check: RLSceneCheck) -> void:
	for path in _unreachable:
		var found: Array = _unreachable[path]
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, UNREACHABLE, str(path),
				"The target is %s away and the agent has %d decisions per episode: it can never reach it." % found))
```
<!-- /snippet -->

An `ERROR` fails the check. A rule runs in every check of your project, so test for your own agent class first.

<details>
<summary>The whole rule</summary>

<!-- snippet: editor_views.rule_file -->
```gdscript
class_name LineReachableRule
extends RLSceneCheckRule

const UNREACHABLE := &"line_chase.unreachable"

var _unreachable := {}


func observe_agent(agent: Node, _core: RefCounted, _writer: RLObservationWriter, _check: RLSceneCheck) -> void:
	if agent is LineAgent and agent.max_decisions > 0 and absf(agent.target) > agent.max_decisions:
		_unreachable[agent.get_path()] = [absf(agent.target), agent.max_decisions]


func finish(_status: RefCounted, check: RLSceneCheck) -> void:
	for path in _unreachable:
		var found: Array = _unreachable[path]
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, UNREACHABLE, str(path),
				"The target is %s away and the agent has %d decisions per episode: it can never reach it." % found))
```
<!-- /snippet -->

</details>

Rules live in `runtime/`, not only in the editor, so a game or a test can run them. The rule above needs no `@tool`: the
check runs it in the game.

## Say how to fix it

An advice extends `RLCheckAdvice` and gives your code its **Fix:** line in the dialog:

<!-- snippet: editor_views.advice -->
```gdscript
func codes() -> Array[StringName]:
	return [LineReachableRule.UNREACHABLE]


func how_to_fix(_diagnostic: RLDiagnostic) -> String:
	return "Raise Max Decisions on the agent, or draw a shorter distance."
```
<!-- /snippet -->

<details>
<summary>The whole advice</summary>

<!-- snippet: editor_views.advice_file -->
```gdscript
@tool
class_name LineReachableAdvice
extends RLCheckAdvice


func codes() -> Array[StringName]:
	return [LineReachableRule.UNREACHABLE]


func how_to_fix(_diagnostic: RLDiagnostic) -> String:
	return "Raise Max Decisions on the agent, or draw a shorter distance."
```
<!-- /snippet -->

</details>

The plugin's own codes need none: each declares its fix in `## Fix:` doc lines beside its constant.

## Pick another place

Every view has `title()`, `order()` (lower is first), `icon_name()` and `is_available(context)`. Each base adds the
methods of its place, and a built-in view to read:

<details>
<summary><b>Read more:</b> every base</summary>

| To add | Extend | Override | Read |
|---|---|---|---|
| A page of the GodotRL screen | `RLScreenPage` | `build`, `build_toolbar`, `shown`, `hidden` | `RLRunsPage` |
| A tab of a run | `RLRunTab` | `build`, `is_relevant`, `show`, `focus`, `poll` | `RLChartsTab` |
| A card on a run's Overview tab | `RLRunCard` | `build_body`, `column`, `is_relevant`, `show` | `RLRunSetupCard` |
| A card on a run's Workers tab | `RLWorkersCard` | `build_body`, `is_relevant`, `show` | `RLWorkerLayoutCard` |
| A tile above a training run's charts | `RLRunStat` | `label`, `value_text`, `width_chars`, `is_relevant` | `RLStepsStat` |
| A button on a run | `RLRunAction` | `activate`, `is_shown`, `is_enabled`, `in_menu` | `RLPauseRunAction` |
| A button on a model row of a run | `RLRunModelAction` | `activate`, `is_shown`, `is_enabled` | `RLUseModelRowAction` |
| A tab of a model on the Models page | `RLModelTab` | `build`, `is_relevant`, `show` | `RLModelDetailsTab` |
| A card on the Models page | `RLModelCard` | `show`, `row`, `build_body` | `RLModelTrainedAtCard` |
| A button on a model | `RLModelAction` | `activate`, `is_shown`, `is_enabled`, `in_menu` | `RLPlayModelAction` |
| A chart under **+ Chart** | `RLChartEntry` | `menu_label`, `build_editor`, `problem`, `build` | `RLMetricChart` |
| A kind of model file a run keeps | `RLRunModelKind` | `id`, `label`, `models_in` | `RLLessonModelKind` |
| A section of the Agent dock | `RLAgentDockSection` | `build`, `show_state`, `receive`, `clear` | `RLAgentRewardSection` |
| An entry of the Train menu | `RLLauncherEntry` | `activate`, `detail`, `disabled_reason`, `group` | `RLCheckSceneEntry` |
| Rows in the Inspector | `RLInspectorSection` | `handles`, `parse_begin`, `parse_property`, `parse_end` | `RLAcademyInspector` |
| A problem check in the Inspector | `RLInspectionCheck` | `handles`, `problems` | `RLAcademyCheck` |
| The Academy Inspector's lines about your module | `RLModuleSummary` | `handles`, `lines` | built-ins beside it |
| Settings that show what they inherit | `RLInheritRule` | `handles`, `settings`, `inherited_text` | built-ins beside it |
| A card beside the network view | `RLNetworkCard` | `build_body`, `is_relevant`, `show` | built-ins beside it |
| A command in **Project > Tools** | `RLEditorAction` | `activate`, `before_run` | `RLGenerateCodeAction` |
| A button that makes what a tool needs | `RLToolInputMaker` | `input_kind`, `button_text`, `open`, `file_of` | `RLRecordingMaker` |
| A way to launch a scene | `RLLaunchMode` | `id`, `label`, `writes_run`, `is_check` | `RLTrainMode` |
| A scene-check rule | `RLSceneCheckRule` | `observe_agent`, `finish` | `RLObservationRangeRule` |
| The fix for your rule | `RLCheckAdvice` | `codes`, `how_to_fix` | none built in |
| A reader of a run section | `RLRunSection` | `key`, `read` | `RLRunProgress` |

Pages and tabs share `RLTabView`, cards share `RLCard`, buttons share `RLAction` (`is_shown`, `title_for`, `is_enabled`,
`tooltip`, `activate`, `in_menu`). The subject they get is the chosen run (`RunEntry`), the chosen model (`ModelDetails`)
or a model row (`ModelRow`).

A launch mode has rules for its id and for check modes: see
[add a launch mode](../systems/training-loop-and-modules.md#add-a-launch-mode).

</details>

## Test it

A view can be built in a headless test, with no editor running:

- Build it, look for the labels and buttons it should show, and check nothing is clipped at the dock's width.
- For a run's card, send a status on a loopback channel, the dictionary of sections a running game sends.
- Use a section a real run wrote, so a renamed key fails.
- Run a rule through the real launcher in check mode, on a scene that should pass and one that should fail.

Look at a change to the editor's looks too: open it in the editor, or screenshot it on a virtual display (`xvfb-run`).

## What you see

- A run of the staircase scene has a **Plateau watch** card with **Best reward** (such as `0.98`) and **Updates since best**
  (such as `12 of 40`). A run without the section shows no card.
- In a copy of the scene without the Staircase module (the target is then 3 away), an agent with **Max Decisions** 2 fails
  **Check scene**, with **Fix: Raise Max Decisions on the agent, or draw a shorter distance.**

The editor looks for views when it builds the screen that holds them. To see a new one, restart the editor, or turn the
plugin off and on. Outside the editor,
run this once so a new `class_name` is known:

```sh
godot --headless --path . --import
```

**Next:** [Test an extension](test-an-extension.md) ·
[Editor and debugging](../systems/editor-and-debugging.md)
