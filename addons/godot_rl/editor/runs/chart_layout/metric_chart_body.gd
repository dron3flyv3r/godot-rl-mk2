@tool
extends RLChartView
## The view of an RLMetricChart: its line chart, and under it a dim note naming the chosen metrics that no shown run has
## (the chart stays, empty when no shown run has any of them). It remembers the labels the runs gave the metrics, which
## the card's title uses until the user gave one. Preloaded, no class_name.

const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const RLChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")
const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const MISSING := "No shown run has %s"
## A line's label when the chart has several metrics: "run_3 · Policy loss".
const LINE_LABEL := "%s · %s"

var entry: RLMetricChart
var chart := RLChart.new()
var note := Label.new()

## Metric name -> its label, as the runs read last define it.
var _labels := {}


func _init(entry_: RLMetricChart, sync: RLChartSync) -> void:
	entry = entry_
	chart.stacking = entry.stacking
	chart.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sync.follow(chart)
	add_child(chart)
	note.visible = false
	note.clip_text = true
	note.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	note.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(note)


func title() -> String:
	return entry.custom_title if not entry.custom_title.is_empty() else entry.default_title(_labels)


func show_runs(shown: Array[RLRunEntry]) -> void:
	var next: Array[RLChartSeries] = []
	var found := {}
	for run_index in shown.size():
		for metric_name in entry.metrics:
			var data := shown[run_index].metrics().series(metric_name)
			if data == null or data.is_empty():
				continue
			found[metric_name] = true
			_labels[metric_name] = data.metric.label
			next.append(_line(shown[run_index], run_index, next.size(), data))
	chart.show_series(next)
	var missing: Array[StringName] = []
	for metric_name in entry.metrics:
		if not found.has(metric_name):
			missing.append(metric_name)
	_show_missing(missing)


func _line(run: RLRunEntry, run_index: int, line_index: int, data: RLMetricSeries) -> RLChartSeries:
	var several := entry.metrics.size() > 1
	var label := LINE_LABEL % [run.name(), data.metric.label] if several else run.name()
	var color := RLTheme.run(self, line_index if several else run.color_index)
	return RLChartSeries.of(label, color, data, RLChartSeries.RLLine.SOLID, run_index)


## Names the metrics no shown run has (none: the note is hidden).
func _show_missing(metric_names: Array[StringName]) -> void:
	var text := MISSING % ", ".join(PackedStringArray(metric_names)) if not metric_names.is_empty() else ""
	if note.text != text:
		note.text = text
		note.tooltip_text = text
	note.visible = not text.is_empty()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		note.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
