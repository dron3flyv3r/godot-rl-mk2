@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## How values are spread over bins.

const HistogramResult := preload("res://addons/godot_rl/editor/tools/results/histogram_result.gd")
const HistogramChart := preload("res://addons/godot_rl/editor/ui/chart/histogram_chart.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")

const NO_BINS := "No values."

var chart := HistogramChart.new()

var _edges := PackedFloat32Array()
var _counts := PackedFloat32Array()
var _note := NoteLabel.new()


func _init() -> void:
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	_edges = tree[HistogramResult.RLKeys.EDGES]
	_counts = tree[HistogramResult.RLKeys.COUNTS]
	chart.show_bins(_edges, _counts, PackedInt32Array(tree.get(HistogramResult.RLKeys.WARNED_BINS, [])))
	chart.visible = chart.bin_count() > 0
	_note.say("" if chart.visible else NO_BINS)


func csv() -> String:
	var lines := [["from", "to", "count"]]
	for bin in chart.bin_count():
		lines.append([_edges[bin], _edges[bin + 1], int(_counts[bin])])
	return CsvText.of(lines)
