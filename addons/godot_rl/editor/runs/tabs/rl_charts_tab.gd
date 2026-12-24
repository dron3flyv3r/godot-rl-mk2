@tool
class_name RLChartsTab
extends RLRunTab
## The Charts tab of a run: while the run trains, a row of stat tiles (RLRunStat: steps, speed, time left, ...), then
## the charts of the runs shown (RunCharts: the toolbar and the metric groups, with the charts of the project's chart
## layout). The charts follow the run set's shown runs and their new points; the tiles follow the chosen run's live
## status. The layout file is read again when the tab is shown and while it is on screen, if it changed on disk.

const RLRunCharts := preload("res://addons/godot_rl/editor/runs/run_charts.gd")
const RLRunStatRow := preload("res://addons/godot_rl/editor/runs/stats/run_stat_row.gd")
const RLChartLayoutStore := preload("res://addons/godot_rl/editor/runs/chart_layout/chart_layout_store.gd")

## The controls, made by build().
var stat_row: RLRunStatRow
var charts: RLRunCharts
var layout_store: RLChartLayoutStore


func title() -> String:
	return "Charts"


func order() -> int:
	return 10


func icon_name() -> StringName:
	return &"Curve"


func build(context: RLEditorContext, runs: RLRunSet) -> Control:
	var column := VBoxContainer.new()
	stat_row = RLRunStatRow.new()
	column.add_child(stat_row)
	layout_store = RLChartLayoutStore.new(context.chart_layout_path, context)
	charts = RLRunCharts.new(runs, context, layout_store)
	charts.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(charts)
	return column


func show(entry: RLRunEntry) -> void:
	stat_row.show_entry(entry)


func shown() -> void:
	layout_store.refresh_from_disk()


func poll() -> void:
	layout_store.refresh_from_disk()
