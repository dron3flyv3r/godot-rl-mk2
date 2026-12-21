@tool
extends HFlowContainer
## The Charts tab's toolbar: Steps / Time, the smoothing (a slider and its value in a field of fixed width), whether the
## raw values are drawn as a band, then at the right end how many small charts share a row and a help button whose
## tooltip tells how to zoom. No text in it changes width; a caption and its control stay together, and on a narrow
## screen the toolbar wraps onto a second row. The column count is the user's, kept for the project. Tools added later
## (+ Chart) go before the help button with add_tool(). Preloaded, no class_name.

const SegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")
const MonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

signal axis_changed(axis: MetricSeries.Axis)
signal smoothing_changed(smoothing: float)
signal raw_values_changed(raw: RawValues)
signal columns_changed(columns: int)

## How the raw values are drawn under each smoothed line.
enum RawValues { BAND, OFF }

## How many small charts share a row, for this user and project.
static var COLUMNS := RLUiStateKey.new(&"charts/columns", 3)

const COLUMN_CHOICES: Array[int] = [2, 3, 4]
const DEFAULT_SMOOTHING := 0.6
const MAX_SMOOTHING := 0.99
const SMOOTHING_STEP := 0.01
const SLIDER_WIDTH_LINES := 7.0
const HELP := "Drag across a chart to zoom, double-click to reset. Click a run's colour square to hide it."
const AXIS_LABELS := {MetricSeries.Axis.STEPS: "Steps", MetricSeries.Axis.TIME: "Time"}
const RAW_LABELS := {RawValues.BAND: "Band", RawValues.OFF: "Off"}

var axis_choice := SegmentedControl.new()
var smoothing_slider := HSlider.new()
var smoothing_value := MonoLabel.new(HORIZONTAL_ALIGNMENT_CENTER)
var raw_choice := OptionButton.new()
var columns_choice := SegmentedControl.new()
var help_button := Button.new()

var _editor: RLEditorPort
var _captions: Array[Label] = []


func _init(editor: RLEditorPort) -> void:
	_editor = editor
	for axis: MetricSeries.Axis in AXIS_LABELS:
		axis_choice.add_option(AXIS_LABELS[axis], null, axis)
	axis_choice.selected_changed.connect(func(_index: int) -> void: axis_changed.emit(axis()))
	add_child(axis_choice)
	smoothing_slider.min_value = 0.0
	smoothing_slider.max_value = MAX_SMOOTHING
	smoothing_slider.step = SMOOTHING_STEP
	smoothing_slider.value = DEFAULT_SMOOTHING
	smoothing_slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	smoothing_slider.value_changed.connect(_on_smoothing_chosen)
	smoothing_value.show_text(_smoothing_text(DEFAULT_SMOOTHING))
	add_child(_captioned("Smoothing", [smoothing_slider, smoothing_value]))
	for raw: RawValues in RAW_LABELS:
		raw_choice.add_item(RAW_LABELS[raw], raw)
	raw_choice.item_selected.connect(func(_index: int) -> void: raw_values_changed.emit(raw_values()))
	add_child(_captioned("Raw values", [raw_choice]))
	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(spacer)
	for count in COLUMN_CHOICES:
		columns_choice.add_option(str(count), null, count)
	columns_choice.select_id(int(_editor.project_state(COLUMNS)))
	columns_choice.selected_changed.connect(_on_columns_chosen)
	add_child(_captioned("Columns", [columns_choice]))
	help_button.text = "?"
	help_button.tooltip_text = HELP
	add_child(help_button)


func axis() -> MetricSeries.Axis:
	return axis_choice.selected_id() as MetricSeries.Axis


func smoothing() -> float:
	return smoothing_slider.value


func raw_values() -> RawValues:
	return raw_choice.get_selected_id() as RawValues


## How many small charts share a row.
func columns() -> int:
	return columns_choice.selected_id()


## Puts a tool (a button, a menu) in the toolbar's right end, before the help button.
func add_tool(tool: Control) -> void:
	add_child(tool)
	move_child(tool, help_button.get_index())


## A dim caption and the controls it names, kept on one row.
func _captioned(text: String, controls: Array[Control]) -> HBoxContainer:
	var row := HBoxContainer.new()
	var label := Label.new()
	label.text = text
	_captions.append(label)
	row.add_child(label)
	for control in controls:
		row.add_child(control)
	return row


static func _smoothing_text(value: float) -> String:
	return "%.2f" % value


func _on_smoothing_chosen(value: float) -> void:
	smoothing_value.show_text(_smoothing_text(value))
	smoothing_changed.emit(value)


func _on_columns_chosen(_index: int) -> void:
	_editor.set_project_state(COLUMNS, columns())
	columns_changed.emit(columns())


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var slider_width := RLTheme.line_height(self, SLIDER_WIDTH_LINES)
		if smoothing_slider.custom_minimum_size.x != slider_width:
			smoothing_slider.custom_minimum_size.x = slider_width
		for label in _captions:
			label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
