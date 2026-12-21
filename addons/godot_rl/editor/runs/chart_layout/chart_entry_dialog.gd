@tool
extends RLPlanDialog
## The dialog + Chart and a chart's Edit… open: the entry kind's own form (RLChartEntry.build_editor) over the entry, the
## Group the chart is shown in (every kind has one), and a line saying what keeps it from being added; OK is disabled
## while there is something. Confirming hands the entry to the layout. Edits go to the entry it was given, so Edit… gives
## it a copy and Cancel leaves the layout as it was. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartEntryPlan := preload("res://addons/godot_rl/editor/runs/chart_layout/chart_entry_plan.gd")

## What the dialog does with its entry.
enum Purpose { ADD, EDIT }

const TITLES := {Purpose.ADD: "Add chart", Purpose.EDIT: "Edit chart"}
const OK_TEXTS := {Purpose.ADD: "Add", Purpose.EDIT: "Save"}
const GROUP_CAPTION := "Group"

var entry: RLChartEntry
## The kind's form, from build_editor().
var form: Control
var group_choice := OptionButton.new()

var _plan: ChartEntryPlan


## `apply` puts `entry_` in the layout when the dialog is confirmed (it is called with the entry).
func _init(entry_: RLChartEntry, context_: RLEditorContext, runs: RunSet, purpose: Purpose, apply: Callable) -> void:
	super(context_)
	entry = entry_
	width_in_lines = 34.0
	caption_width_in_lines = 4.0
	title = TITLES[purpose]
	ok_button_text = OK_TEXTS[purpose]
	form = entry.build_editor(context_, runs)
	add_content(form)
	for group: RLMetric.MetricGroup in RLMetric.MetricGroup.values():
		group_choice.add_item(RunText.group_label(group), group)
	group_choice.select(group_choice.get_item_index(entry.group))
	group_choice.item_selected.connect(_on_group_chosen)
	add_row(GROUP_CAPTION, group_choice)
	finish_rows()
	_plan = ChartEntryPlan.new(entry, apply)
	entry.changed.connect(refresh)
	refresh()


func plan() -> RLPlan:
	return _plan


func _on_group_chosen(index: int) -> void:
	entry.group = group_choice.get_item_id(index) as RLMetric.MetricGroup
	entry.emit_changed()
