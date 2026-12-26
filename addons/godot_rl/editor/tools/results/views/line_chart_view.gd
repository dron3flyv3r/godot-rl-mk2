@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Lines over their x, with their names under them. The values are drawn as they are; a chart that follows the Charts tab
## takes its smoothing and zoom instead. A newer tree with as many lines keeps the zoom and the hidden lines.

const LineChartResult := preload("res://addons/godot_rl/editor/tools/results/line_chart_result.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const RLChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const ChartLegend := preload("res://addons/godot_rl/editor/ui/chart/chart_legend.gd")
const RLNumberSeries := preload("res://addons/godot_rl/editor/ui/chart/number_series.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const HEIGHT_LINES := 12.0
const LEAST_WIDTH_LINES := 8.0
const NO_POINTS := "No points yet."
const LEFT_OUT := "%d points are not shown: their values are not finite numbers."
const X := "x"

var chart := RLChart.new()
var legend := ChartLegend.new(chart)

var _series := []
var _x_label := ""
var _lines: Array[RLChartSeries] = []
var _note := NoteLabel.new()


func _init() -> void:
	chart.has_times = false
	chart.smoothing = 0.0
	chart.show_raw = false
	chart.size_flags_vertical = Control.SIZE_EXPAND_FILL
	for control: Control in [chart, legend, _note]:
		add_child(control)


func _show_tree() -> void:
	_series = tree[LineChartResult.RLKeys.SERIES]
	_x_label = tree[LineChartResult.RLKeys.X_LABEL]
	if _lines.size() != _series.size():
		_lines.clear()
		for i in _series.size():
			_lines.append(RLChartSeries.of("", RLTheme.run(self, i), RLNumberSeries.new()))
		chart.set_series(_lines)
	var points := 0
	var left_out := 0
	for i in _series.size():
		var data := _lines[i].data as RLNumberSeries
		data.show_points(_series[i][LineChartResult.RLKeys.X], _series[i][LineChartResult.RLKeys.Y])
		_lines[i].label = _series[i][LineChartResult.RLKeys.NAME]
		points += data.size()
		left_out += data.left_out
	chart.x_title = _x_label
	chart.visible = points > 0
	legend.show_lines()
	legend.visible = points > 0
	_note.say(LEFT_OUT % left_out if left_out > 0 else ("" if points > 0 else NO_POINTS))


func follow(sync: RLChartSync) -> void:
	if not sync.charts().has(chart):
		sync.follow(chart)


func look_like(other: VBoxContainer) -> void:
	chart.smoothing = other.chart.smoothing
	chart.show_raw = other.chart.show_raw
	for i in _lines.size():
		_lines[i].shown = other._lines[i].shown
	legend.show_lines()
	if other.chart.is_zoomed():
		var view: Vector2 = other.chart.view_range()
		chart.set_view(view.x, view.y)


## A column for each line when all share their x, else a row for each point with its line's name.
func csv() -> String:
	var x_name := _x_label if not _x_label.is_empty() else X
	var lines := []
	if _share_x():
		lines.append([x_name] + _series.map(func(one: Dictionary) -> String: return one[LineChartResult.RLKeys.NAME]))
		for i in _series[0][LineChartResult.RLKeys.X].size() if not _series.is_empty() else 0:
			lines.append([_series[0][LineChartResult.RLKeys.X][i]] + _series.map(func(one: Dictionary) -> float: return one[LineChartResult.RLKeys.Y][i]))
		return CsvText.of(lines)
	lines.append(["line", x_name, "value"])
	for one: Dictionary in _series:
		for i in mini(one[LineChartResult.RLKeys.X].size(), one[LineChartResult.RLKeys.Y].size()):
			lines.append([one[LineChartResult.RLKeys.NAME], one[LineChartResult.RLKeys.X][i], one[LineChartResult.RLKeys.Y][i]])
	return CsvText.of(lines)


func _share_x() -> bool:
	return _series.all(func(one: Dictionary) -> bool:
		return one[LineChartResult.RLKeys.X] == _series[0][LineChartResult.RLKeys.X] \
				and one[LineChartResult.RLKeys.Y].size() == one[LineChartResult.RLKeys.X].size())


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		chart.custom_minimum_size = Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), RLTheme.line_height(self, HEIGHT_LINES))
		for i in _lines.size():
			_lines[i].color = RLTheme.run(self, i)
		legend.show_lines()
		chart.queue_redraw()
