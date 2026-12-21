# 9. Extending the editor

In this chapter you add to the GodotRL editor screens. You show the plateau section of [chapter 5](05-training-loop.md)
on the Overview tab of a run, and you add a rule to the scene check that finds a mistake in a game. Each is one new file. You do
not edit the plugin, and you list the file nowhere.

The editor is a set of **views**. A view is a class that extends one base for the place it appears: a page, a tab, a
card, a button, a section of a dock, a menu entry, a rule. The editor finds every view among your project's global classes (`class_name`
scripts), so a view you add shows up by existing.

## What you'll build

Four files in a project, all GDScript, all with their own test:

- `PlateauSection`: reads the `research.plateau` section a C# callback wrote into `run.json`.
- `PlateauRunCard`: a card on a run's Overview tab that shows it, while a run trains and after.
- `LineReachableRule`: a scene-check rule that fails the check when a target is too far for the agent's **Max Steps**.
- `LineReachableAdvice`: the fix the check shows beside the rule's message.

## Before you start

You need [chapter 5](05-training-loop.md), which writes the section, and a project that builds. Editor code is GDScript.
Every editor script starts with `@tool`, because the editor runs it. A script without it is not run in the editor: its
methods return nothing.

## Steps

### 1. Pick the base for the place

Every view extends `RLEditorView`, which gives it `title()`, `order()` (lower is first), `icon_name()` and
`is_available(context)`. The kinds below add the methods of their place. Each row names a built-in view to read as the
reference.

Pages and tabs share a base, `RLTabView`: `is_relevant(subject)` (false hides the tab), `show(subject)`, `focus(target)`,
`poll()`, `shown()` and `hidden()`. Cards share `RLCard`: `heading()`, `hint()`, `build_body(context)`,
`is_relevant(subject)` and `show(subject)`. Buttons share `RLAction`: `in_menu()`, `is_shown`, `title_for`, `is_enabled`,
`tooltip` and `activate`. Each kind below names its subject: the chosen run (`RunEntry`), the chosen model
(`ModelDetails`) or a row of a run's Models card (`ModelRow`).

| To add | Extend | Override | Reference |
|---|---|---|---|
| A page of the GodotRL screen | `RLScreenPage` | `build`, `build_toolbar`, `shown`, `hidden` | `RLRunsPage` |
| A section of the Agent dock | `RLAgentDockSection` | `build`, `show_state`, `receive`, `clear` | `RLAgentRewardSection` |
| An entry of the Train menu | `RLLauncherEntry` | `activate`, `detail`, `disabled_reason`, `group` | `RLCheckSceneEntry` |
| Rows in the Inspector | `RLInspectorSection` | `handles`, `parse_begin`, `parse_property`, `parse_end` | `RLAcademyInspector` |
| A command in **Project > Tools** | `RLEditorAction` | `activate`, `before_run` | `RLGenerateCodeAction` |
| A tab of a run on the Runs page | `RLRunTab` | `build`, `is_relevant`, `show`, `focus`, `poll` | `RLChartsTab` |
| A card on a run's Overview tab | `RLRunCard` | `build_body`, `column`, `is_relevant`, `show` | `RLRunSetupCard` |
| A card on a run's Workers tab | `RLWorkersCard` | `build_body`, `is_relevant`, `show` | `RLWorkerLayoutCard` |
| A stat tile above the charts of a run that trains | `RLRunStat` | `label`, `value_text`, `width_chars`, `is_relevant` | `RLStepsStat` |
| A button on a run of the Runs page | `RLRunAction` | `activate`, `is_shown`, `is_enabled`, `in_menu` | `RLPauseRunAction` |
| A button on a model or checkpoint row of a run | `RLRunModelAction` | `activate`, `is_shown`, `is_enabled` | `RLUseModelRowAction` |
| A tab of a model on the Models page | `RLModelTab` | `build`, `is_relevant`, `show` | `RLModelDetailsTab` |
| A card on the Models page | `RLModelCard` | `show`, `row`, `build_body` | `RLModelTrainedAtCard` |
| A button on a model of the Models page | `RLModelAction` | `activate`, `is_shown`, `is_enabled`, `in_menu` | `RLPlayModelAction` |
| A chart you add to the Charts tab with **+ Chart** | `RLChartEntry` | `menu_label`, `build_editor`, `problem`, `build` | `RLMetricChart` |
| A kind of model file a run keeps | `RLRunModelKind` | `id`, `label`, `models_in` | `RLLessonModelKind` |
| A way to launch a scene | `RLLaunchMode` | `id`, `label`, `writes_run`, `is_check` | `RLTrainMode` |
| A scene-check rule | `RLSceneCheckRule` | `observe_agent`, `finish` | `RLObservationRangeRule` |
| The fix for a finding of your own rule | `RLCheckAdvice` | `codes`, `how_to_fix` | none built in (see step 4) |
| A reader of a run section | `RLRunSection` | `key`, `read` | `RLRunProgress` |

Two rules keep a view cheap:

- Make nodes in `build()`, never in a field initializer. The editor makes every view when it starts and drops the ones it
  does not use. A test makes and drops each view and counts the nodes left.
- Update controls when a value changed, not every frame. `ValueGrid.set_value` and the other kit controls only touch a
  node whose text differs.

The launch mode and the scene-check rule are not editor-only. They live in `runtime/`, so a game or a test can use
them. A launch mode's `id()` is snake_case and an outside mode starts with its owner (`lab.benchmark`). A check
mode (`is_check()`) acts randomly for a number of ticks and writes nothing.

### 2. Read the section in GDScript

A C# `IRunSection` has a GDScript twin that reads its object into typed fields. The twin names the same key and keeps
the key names as constants. A field the section lacks is `null` when it is a number: unknown is never zero.

<!-- snippet: editor_views.section_reader -->
```gdscript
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

There is no generated twin, so the two must agree by hand. The test below reads the section a real run wrote, so a
changed name fails.

### 3. Show it on the Overview tab

A run that trains is a run on the Runs page, so there is no page of its own: a card on the Overview tab follows a run while
it trains and shows the same values when it has ended. The Overview tab makes every `RLRunCard` it finds, puts each in the
column its `column()` names (`LEFT` by default) in `order()`, frames it with its `heading()` and `hint()`, and calls
`show(entry)` when another run is chosen and each time the run moved. `entry.section(PlateauSection)` returns the typed
reader, filled from the status while the run trains and from `run.json` after.

<!-- snippet: editor_views.run_card -->
```gdscript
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


func is_relevant(entry: RunEntry) -> bool:
	return (entry.section(PlateauSection) as PlateauSection).present


func show(entry: RunEntry) -> void:
	var plateau := entry.section(PlateauSection) as PlateauSection
	var best := "-" if plateau.best_reward == null else "%.2f" % plateau.best_reward
	grid.set_value(BEST, best, "The best mean reward the watch has seen")
	grid.set_value(SINCE_BEST, "%d of %d" % [plateau.updates_since_best, plateau.patience], "The run ends when this reaches the second number")
```
<!-- /snippet -->

`is_relevant` hides the card for a run without the section. `build_body` makes the grid once, and `show` only sets
values, so the tab can call it on every update. `ValueGrid` is part of the UI kit, in `addons/godot_rl/editor/ui`. Its scripts have no `class_name`: preload them by
path, as the snippet does. The kit:

| Control | Use |
|---|---|
| `ValueGrid` | Captions and values in two columns, with a tooltip for each row. |
| `SectionHeader` | A title bar like the Inspector's, with an icon and a hint. |
| `StatTile` | A caption over a monospace value. |
| `Chip` | A small rounded pill with a short word, such as a lesson name or a run's state. |
| `ViewHeader` | The row over a view: a name and a detail first, then groups of controls that wrap together. |
| `ColumnFlow` | Equal columns as many as fit; one column when narrow. |
| `ActionBar` | A row of `RLAction` buttons for one subject, with a "⋯" menu. |
| `SideList` | The collapsible list with a filter and colour squares, as the Runs and Models pages use. |
| `RangeBar` | Where a value sits in a range. |
| `InfoBox` | A titled box of text lines. |
| `SegmentedControl` | One choice out of a row of options. |
| `RLChart` | A line chart of series, one per run. |
| `RLTheme` | The editor's colors, fonts and icons, so a view follows the user's theme. |

Read colors and sizes from `RLTheme`, never hold your own.

### 4. Add a scene-check rule

The scene check runs the scene for a few ticks with random actions and reports problems before training. A rule is
called after every tick for every agent (`observe_agent`) and once at the end (`finish`), and it reports with
`check.add`. A diagnostic has a severity, a `code`, a node path and a message. An error fails the check.

<!-- snippet: editor_views.rule -->
```gdscript
const UNREACHABLE := &"line_chase.unreachable"

var _unreachable := {}


func observe_agent(agent: Node, _core: RefCounted, _writer: RLObservationWriter, _check: SceneCheck) -> void:
	if agent is LineAgent and agent.max_steps > 0 and absf(agent.target) > agent.max_steps:
		_unreachable[agent.get_path()] = [absf(agent.target), agent.max_steps]


func finish(_status: RefCounted, check: SceneCheck) -> void:
	for path in _unreachable:
		var found: Array = _unreachable[path]
		check.add(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, UNREACHABLE, str(path),
				"The target is %s away and the agent has %d decisions per episode: it can never reach it." % found))
```
<!-- /snippet -->

Rules are found among the global classes when a check starts. A rule runs in every scene check of the project, so test
for your own agent class first, as `agent is LineAgent` does here. The finding's `code` is a `StringName` constant on the
rule: code that refers to a finding never writes a string.

The advice is a second small class. The check dialog shows its sentence as **Fix** under the message, with a button to
show the node in the editor. The plugin's own codes need no advice class: each declares its fix text in `## Fix:` doc
lines beside its constant, and codegen collects them. A code declared outside the plugin gets its fix from an
`RLCheckAdvice`:

<!-- snippet: editor_views.advice -->
```gdscript
func codes() -> Array[StringName]:
	return [LineReachableRule.UNREACHABLE]


func how_to_fix(_diagnostic: RLDiagnostic) -> String:
	return "Raise Max Steps on the agent, or draw a shorter distance."
```
<!-- /snippet -->

### 5. Test a view

The test base classes build a view on a real editor context, with no editor running.

- `tests/godot/editor/view_test.gd` opens the screen, the dock, the run bar or an Inspector for an object, and finds
  what they show with `labels`, `buttons` and `find_all`. `assert_fits` fails when a control is clipped at the dock's
  width.
- `tests/godot/editor/runs/live_test.gd` adds `session(...)`, a status the way the Academy reports it (a dictionary of
  sections), `report(...)`, `launched(name)` for a launch the hub follows, and, from `runs_test.gd`, `open_runs` and `card_of(page, Card)`, which finds
  the card a page made. The test sends a status on a loopback channel, as a running game would, and reads the grid.
- A test that logs an error fails, unless it declares the error with `expect_error(text)`. `after_each()` runs after
  every test, also a failed one: undo what the test changed there, and call `super()`.

The card test sends two statuses. One has no `research.plateau` section, so the card is hidden. The other holds
the object a real training run wrote: the test trains the staircase scene of chapter 6 first, then reads its
`run.json`. The same test then changes `updates_since_best` and checks that the row follows.

The rule test runs the real launcher in check mode on two scenes: the line scene passes, and a scene whose agent has
**Max Steps** 2 and a target 3 away fails with the rule's code, names the agent, and gets the advice.

## What you see

- On the Overview tab of a run of the staircase scene, while it trains, a **Plateau watch** card with two
  rows: **Best reward** (such as `0.98`) and **Updates since best** (such as `12 of 40`). A run without the section
  shows no card.
- In the **Check scene** dialog, a scene with a target too far to reach reports an error on the agent, with the line
  **Fix: Raise Max Steps on the agent, or draw a shorter distance.**

When you add a view file in the editor, the editor lists it the next time it scans the project. In a test or a script,
run `godot --headless --import` once so the new `class_name` is known.

The tests are in `tests/godot/guide/research/editor_views/test_editor_views.gd`.

## Next

- [10. Testing extensions](10-testing-extensions.md): prove an extension works, with headless view tests among them.
- [5. The training loop](05-training-loop.md): where the section comes from.
- [6. Curriculum and modules](06-curriculum-and-modules.md): the module that adds the callback to the run.
- [8. Models and inference](08-models-and-inference.md): what a model card reads from a model.
