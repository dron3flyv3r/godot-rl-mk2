@tool
extends RefCounted
## What every chart of the Charts tab shares: the axis, the smoothing, whether the raw values are drawn as a band, and
## the zoom. A chart joins with follow(): it takes the settings as they are (zoomed in when the others are) and every
## change after, and zooming it or resetting its zoom does the same to every other. A chart that was freed drops out by
## itself. A chart whose points have no wall time keeps its x, and its zoom to itself while the others show time. The built-in charts and the charts of the project's layout (an RLChartEntry's) all follow one. Preloaded, no
## class_name.

const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")

var axis := RLMetricSeries.RLAxis.STEPS:
	set(value):
		axis = value
		_zoomed = false
		for chart in charts():
			chart.axis = value
var smoothing := 0.6:
	set(value):
		smoothing = value
		for chart in charts():
			chart.smoothing = value
var show_raw := true:
	set(value):
		show_raw = value
		for chart in charts():
			chart.show_raw = value

var _charts: Array[RLChart] = []
var _zoomed := false
var _view := Vector2.ZERO
var _passing_zoom := false


## `chart` shares the settings and the zoom from now on.
func follow(chart: RLChart) -> void:
	chart.axis = axis
	chart.smoothing = smoothing
	chart.show_raw = show_raw
	if _zoomed and chart.axis == axis:
		chart.set_view(_view.x, _view.y)
	chart.view_changed.connect(_on_view_changed.bind(chart))
	_charts.append(chart)


## The charts that follow, freed ones left out.
func charts() -> Array[RLChart]:
	var alive: Array[RLChart] = []
	for i in _charts.size():
		if is_instance_valid(_charts[i]):
			alive.append(_charts[i])
	_charts = alive
	return alive


func _on_view_changed(low: float, high: float, zoomed: bool, source: RLChart) -> void:
	if _passing_zoom or source.axis != axis:
		return
	_passing_zoom = true
	_zoomed = zoomed
	_view = Vector2(low, high)
	for chart in charts():
		if chart != source and chart.axis == axis:
			if zoomed:
				chart.set_view(low, high)
			else:
				chart.reset_view()
	_passing_zoom = false
