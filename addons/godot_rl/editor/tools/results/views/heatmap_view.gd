@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Values as colours in a grid.

const HeatmapResult := preload("res://addons/godot_rl/editor/tools/results/heatmap_result.gd")
const Heatmap := preload("res://addons/godot_rl/editor/ui/chart/heatmap.gd")
const ColorScale := preload("res://addons/godot_rl/editor/ui/chart/color_scale.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")

const NO_CELLS := "No values."
const KINDS := {HeatmapResult.RLColorScale.SEQUENTIAL: ColorScale.RLKind.SEQUENTIAL, HeatmapResult.RLColorScale.DIVERGING: ColorScale.RLKind.DIVERGING}

var chart := Heatmap.new()

var _note := NoteLabel.new()


func _init() -> void:
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	chart.show_values(PackedStringArray(tree[HeatmapResult.RLKeys.ROWS]), PackedStringArray(tree[HeatmapResult.RLKeys.COLUMNS]),
			tree[HeatmapResult.RLKeys.VALUES], KINDS[tree[HeatmapResult.RLKeys.SCALE] as HeatmapResult.RLColorScale])
	chart.visible = not chart.is_empty()
	_note.say("" if chart.visible else NO_CELLS)


func csv() -> String:
	var lines := [[""] + range(chart.column_count()).map(chart.column_label)]
	for row in chart.row_count():
		lines.append([chart.row_label(row)] + range(chart.column_count()).map(func(column: int) -> float: return chart.value_at(row, column)))
	return CsvText.of(lines)
