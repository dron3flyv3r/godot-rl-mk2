@tool
class_name RLChartsTab
extends RLRunTab
## The Charts tab of a run: while the run trains, a row of stat tiles (RLRunStat: steps, speed, time left, ...), then
## the charts of the runs shown (RunCharts: the toolbar and the metric groups, with the charts of the project's chart
## layout). The charts follow the run set's shown runs and their new points; the tiles follow the chosen run's live
## status. The layout file is read again when the tab is shown and while it is on screen, if it changed on disk.

const RunCharts := preload("res://addons/godot_rl/editor/runs/run_charts.gd")
const RunStatRow := preload("res://addons/godot_rl/editor/runs/stats/run_stat_row.gd")
const ChartLayoutStore := preload("res://addons/godot_rl/editor/runs/chart_layout/chart_layout_store.gd")

## Where the project's chart layout is kept (tests set one of their own before build()).
var layout_path := RLChartLayout.PATH
## The controls, made by build().
var stat_row: RunStatRow
var charts: RunCharts
var layout_store: ChartLayoutStore


func title() -> String:
	return "Charts"


func order() -> int:
	return 10


func icon_name() -> StringName:
	return &"Curve"


func build(context: RLEditorContext, runs: RunSet) -> Control:
	var column := VBoxContainer.new()
	stat_row = RunStatRow.new()
	column.add_child(stat_row)
	layout_store = ChartLayoutStore.new(layout_path, context)
	charts = RunCharts.new(runs, context, layout_store)
	charts.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(charts)
	return column


func show_run(entry: RunEntry) -> void:
	stat_row.show_live(entry.live if entry != null else null)


func shown() -> void:
	layout_store.refresh_from_disk()


func poll() -> void:
	layout_store.refresh_from_disk()
