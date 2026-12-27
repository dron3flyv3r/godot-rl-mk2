@tool
extends "res://addons/godot_rl/editor/tools/results/pickable_view.gd"
## Values as colours in a grid. A column that sets an option is chosen with a click, or the slider under the grid.

const RLHeatmapResult := preload("res://addons/godot_rl/editor/tools/results/heatmap_result.gd")
const Heatmap := preload("res://addons/godot_rl/editor/ui/chart/heatmap.gd")
const PictureReader := preload("res://addons/godot_rl/editor/tools/results/picture_reader.gd")
const RLHeatmapBand := preload("res://addons/godot_rl/editor/ui/chart/heatmap_band.gd")
const ResultTree := preload("res://addons/godot_rl/editor/tools/results/result_tree.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")

const NO_CELLS := "No values."

var chart := Heatmap.new()

var _note := NoteLabel.new()


func _init() -> void:
	chart.column_picked.connect(_on_picked)
	add_child(chart)
	add_child(_note)


func _show_tree() -> void:
	chart.clickable = tree.has(ResultTree.RLKeys.HELD)
	chart.column_name = tree.get(RLHeatmapResult.RLKeys.COLUMN_NAME, "")
	chart.low_title = tree.get(RLHeatmapResult.RLKeys.LOW_TITLE, "")
	chart.high_title = tree.get(RLHeatmapResult.RLKeys.HIGH_TITLE, "")
	chart.bands_title = tree.get(RLHeatmapResult.RLKeys.BANDS_TITLE, "")
	chart.bands.assign(tree.get(RLHeatmapResult.RLKeys.BANDS, []).map(func(band: Dictionary) -> RLHeatmapBand:
		return RLHeatmapBand.new(band[RLHeatmapResult.RLKeys.LABEL], band[RLHeatmapResult.RLKeys.FIRST], band[RLHeatmapResult.RLKeys.COUNT])))
	chart.show_values(PackedStringArray(tree[RLHeatmapResult.RLKeys.ROWS]), PackedStringArray(tree[RLHeatmapResult.RLKeys.COLUMNS]),
			tree[RLHeatmapResult.RLKeys.VALUES], PictureReader.SCALES[tree[RLHeatmapResult.RLKeys.SCALE] as RLHeatmapResult.RLColorScale])
	chart.visible = not chart.is_empty()
	_note.say("" if chart.visible else NO_CELLS)
	picker.take(tree, range(chart.column_count()).map(chart.column_label), chart.is_dragging())
	if chart.clickable and chart.chosen_column() != picker.chosen:
		chart.choose_column(picker.chosen)


func csv() -> String:
	var lines := [[""] + range(chart.column_count()).map(chart.column_label)]
	for row in chart.row_count():
		lines.append([chart.row_label(row)] + range(chart.column_count()).map(func(column: int) -> float: return chart.value_at(row, column)))
	if not chart.bands.is_empty():
		lines.append([chart.bands_title] + range(chart.column_count()).map(func(column: int) -> String:
			return chart.band_at(column).label if chart.band_at(column) != null else ""))
	return CsvText.of(lines)


func look_like(other: VBoxContainer) -> void:
	chart.choose_column(other.chart.chosen_column())
