@tool
extends ConfirmationDialog
## The dialog + Chart and a chart's Edit… open: the entry kind's own form (RLChartEntry.build_editor) over the entry, the
## Group the chart is shown in (every kind has one), and a line saying what keeps it from being added; OK is disabled
## while there is something. Confirming emits finished(entry). Edits go to the entry it was given, so Edit… gives it a
## copy and Cancel leaves the layout as it was. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const DialogFit := preload("res://addons/godot_rl/editor/ui/dialog_fit.gd")

## What the dialog does with its entry.
enum Purpose { ADD, EDIT }

signal finished(entry: RLChartEntry)

const TITLES := {Purpose.ADD: "Add chart", Purpose.EDIT: "Edit chart"}
const OK_TEXTS := {Purpose.ADD: "Add", Purpose.EDIT: "Save"}
const GROUP_CAPTION := "Group"
const WIDTH_LINES := 34.0
const CAPTION_LINES := 4.0

var entry: RLChartEntry
## The kind's form, from build_editor().
var form: Control
var group_choice := OptionButton.new()
var problem_label := Label.new()

var _group_caption := Label.new()


func _init(entry_: RLChartEntry, context: RLEditorContext, runs: RunSet, purpose: Purpose) -> void:
	entry = entry_
	title = TITLES[purpose]
	ok_button_text = OK_TEXTS[purpose]
	exclusive = true
	var column := VBoxContainer.new()
	add_child(column)
	form = entry.build_editor(context, runs)
	form.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(form)
	for group: RLMetric.MetricGroup in RLMetric.MetricGroup.values():
		group_choice.add_item(RunText.group_label(group), group)
	group_choice.select(group_choice.get_item_index(entry.group))
	group_choice.item_selected.connect(_on_group_chosen)
	var row := HBoxContainer.new()
	_group_caption.text = GROUP_CAPTION
	row.add_child(_group_caption)
	group_choice.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(group_choice)
	column.add_child(row)
	problem_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(problem_label)
	entry.changed.connect(refresh)
	confirmed.connect(func() -> void: finished.emit(entry))
	refresh()


## Shows the dialog in the editor.
func open(context: RLEditorContext) -> void:
	context.host_dialog(self)
	var width := RLTheme.line_height(problem_label, WIDTH_LINES)
	problem_label.custom_minimum_size.x = width
	_group_caption.custom_minimum_size.x = RLTheme.line_height(problem_label, CAPTION_LINES)
	problem_label.add_theme_color_override(&"font_color", RLTheme.error(problem_label))
	popup_centered(Vector2i(ceili(width), 0))
	DialogFit.fit_later(self)


## Reads the entry's problem again: shown, and OK enabled only without one.
func refresh() -> void:
	var problem := entry.problem()
	problem_label.text = problem
	problem_label.visible = not problem.is_empty()
	get_ok_button().disabled = not problem.is_empty()
	DialogFit.fit_later(self)


func _on_group_chosen(index: int) -> void:
	entry.group = group_choice.get_item_id(index) as RLMetric.MetricGroup
	entry.emit_changed()
