@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Measured values and how sure they are.

const RangesResult := preload("res://addons/godot_rl/editor/tools/results/ranges_result.gd")
const RangesChart := preload("res://addons/godot_rl/editor/ui/chart/ranges_chart.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const ValueText := preload("res://addons/godot_rl/editor/tools/results/value_text.gd")

const NO_ROWS := "No values."
const SHARE_LIMITS := Vector2(0.0, 1.0)

var chart := RangesChart.new()

var _note := NoteLabel.new()


func _init() -> void:
	chart.end_text = _end_text
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	var labels := PackedStringArray(tree[RangesResult.RLKeys.LABELS])
	var format: RLMetric.RLMetricFormat = tree[RangesResult.RLKeys.FORMAT]
	chart.limits = SHARE_LIMITS if format == RLMetric.RLMetricFormat.PERCENT else Vector2(-INF, INF)
	var values: PackedFloat32Array = tree[RangesResult.RLKeys.VALUES]
	chart.show_ranges(labels, values, tree[RangesResult.RLKeys.LOWS], tree[RangesResult.RLKeys.HIGHS], ValueText.of_all(values, format))
	_note.say(NO_ROWS if labels.is_empty() else "")


func csv() -> String:
	var lines := [["label", "value", "low", "high"]]
	for i in chart.row_count():
		lines.append([tree[RangesResult.RLKeys.LABELS][i], tree[RangesResult.RLKeys.VALUES][i], tree[RangesResult.RLKeys.LOWS][i], tree[RangesResult.RLKeys.HIGHS][i]])
	return CsvText.of(lines)


func _end_text(value: float) -> String:
	return ValueText.of(value, tree[RangesResult.RLKeys.FORMAT])
