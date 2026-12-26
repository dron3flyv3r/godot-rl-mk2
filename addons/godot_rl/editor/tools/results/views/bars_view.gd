@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## A labelled bar for each value.

const BarsResult := preload("res://addons/godot_rl/editor/tools/results/bars_result.gd")
const BarChart := preload("res://addons/godot_rl/editor/ui/chart/bar_chart.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")

const NO_BARS := "No values."

var chart := BarChart.new()

var _labels := PackedStringArray()
var _values := PackedFloat32Array()
var _note := NoteLabel.new()


func _init() -> void:
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	_values = tree[BarsResult.RLKeys.VALUES]
	_labels = PackedStringArray(tree[BarsResult.RLKeys.LABELS])
	var texts := PackedStringArray()
	for i in _values.size():
		if i >= _labels.size():
			_labels.append(str(i))
		texts.append(_text_of(_values[i], tree[BarsResult.RLKeys.FORMAT]))
	chart.show_bars(_labels, _values, texts)
	_note.say(NO_BARS if _values.is_empty() else "")


func csv() -> String:
	var lines := [["label", "value"]]
	for i in _values.size():
		lines.append([_labels[i], _values[i]])
	return CsvText.of(lines)


## In the metric's format; a plain number, or one too large for its format, with four digits.
static func _text_of(value: float, format: RLMetric.RLMetricFormat) -> String:
	if format == RLMetric.RLMetricFormat.NUMBER or not (absf(value) < ChartMath.LARGEST_IN_MILLIONS):
		return NumberText.short(value)
	return LiveText.metric_value(value, format)
