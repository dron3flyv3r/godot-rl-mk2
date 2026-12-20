@tool
class_name RLMetricChart
extends RLChartEntry
## A chart of metrics the user chose with + Chart: one line per shown run for each metric (each run's own colour when
## there is one metric, a colour per line when there are several), or STACKED: each run's metrics added up, one stack per
## run (the parts of a total, like the reward by source). The metrics are stored by name and resolved when the runs are
## read: a metric's label comes from the runs that wrote it, and a metric no shown run has leaves the chart empty of it
## with a note naming it, never an error. Its title is the metrics' labels unless the user gave one.

const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const MetricChartBody := preload("res://addons/godot_rl/editor/runs/chart_layout/metric_chart_body.gd")
const MetricChartForm := preload("res://addons/godot_rl/editor/runs/chart_layout/metric_chart_form.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const MENU_LABEL := "Chart of metrics…"
const NO_METRICS := "Choose one or more metrics."
## A line's label when the chart has several metrics: "run_3 · Policy loss".
const LINE_LABEL := "%s · %s"
const TITLE_SEPARATOR := ", "

## The metrics charted (RLMetric names).
@export var metrics: Array[StringName] = []
@export var stacking := RLChart.Stacking.LINES
## The card's title; empty: the metrics' labels.
@export var custom_title := ""

## The body build() made last, or null.
var body: MetricChartBody
## Metric name -> its label, as the runs read last define it.
var _labels := {}


func title() -> String:
	return custom_title if not custom_title.is_empty() else default_title()


## The metrics' labels, the title when the user gave none.
func default_title() -> String:
	return TITLE_SEPARATOR.join(PackedStringArray(metrics.map(label_of)))


## The label of the metric `metric_name` as the runs define it (its name in words until a run with it was read).
func label_of(metric_name: StringName) -> String:
	return _labels.get(metric_name, RLMetric.label_of(metric_name))


func menu_label() -> String:
	return MENU_LABEL


func build_editor(_context: RLEditorContext, runs: RunSet) -> Control:
	return MetricChartForm.new(self, runs.shown_entries())


func problem() -> String:
	return NO_METRICS if metrics.is_empty() else ""


func build(_context: RLEditorContext, _runs: RunSet, sync: ChartSync) -> Control:
	body = MetricChartBody.new()
	body.chart.stacking = stacking
	sync.follow(body.chart)
	return body


func show_runs(shown: Array[RunEntry]) -> void:
	if body == null:
		return
	var next: Array[ChartSeries] = []
	var found := {}
	for run_index in shown.size():
		var entry := shown[run_index]
		for metric_index in metrics.size():
			var data := entry.metrics().series(metrics[metric_index])
			if data == null or data.is_empty():
				continue
			found[metrics[metric_index]] = true
			_labels[metrics[metric_index]] = data.metric.label
			next.append(_line(entry, run_index, next.size(), data))
	body.show_lines(next)
	var missing: Array[StringName] = []
	for metric_name in metrics:
		if not found.has(metric_name):
			missing.append(metric_name)
	body.show_missing(missing)


func _line(entry: RunEntry, run_index: int, line_index: int, data: MetricSeries) -> ChartSeries:
	var several := metrics.size() > 1
	var label := LINE_LABEL % [entry.name(), data.metric.label] if several else entry.name()
	var color := RLTheme.run(body, line_index if several else entry.color_index)
	return ChartSeries.of(label, color, data, ChartSeries.Line.SOLID, run_index)

