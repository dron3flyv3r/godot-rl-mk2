@tool
class_name RLMetricChart
extends RLChartEntry
## A chart of metrics the user chose with + Chart: one line per shown run for each metric (each run's own colour when
## there is one metric, a colour per line when there are several), or STACKED: each run's metrics added up, one stack per
## run (the parts of a total, like the reward by source). The metrics are stored by name and resolved when the runs are
## read: a metric's label comes from the runs that wrote it, and a metric no shown run has leaves the chart empty of it
## with a note naming it, never an error. Its title is the metrics' labels unless the user gave one. The chart is drawn
## by its view (MetricChartBody).

const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const MetricChartBody := preload("res://addons/godot_rl/editor/runs/chart_layout/metric_chart_body.gd")
const MetricChartForm := preload("res://addons/godot_rl/editor/runs/chart_layout/metric_chart_form.gd")

const MENU_LABEL := "Chart of metrics…"
const NO_METRICS := "Choose one or more metrics."
const TITLE_SEPARATOR := ", "

## The metrics charted (RLMetric names).
@export var metrics: Array[StringName] = []
@export var stacking := RLChart.Stacking.LINES
## The card's title; empty: the metrics' labels.
@export var custom_title := ""


## The title the metrics' labels make; `labels` (metric name -> label, as the runs define them) names the metrics a run
## wrote, the others are named in words.
func default_title(labels := {}) -> String:
	return TITLE_SEPARATOR.join(PackedStringArray(metrics.map(
			func(metric_name: StringName) -> String: return labels.get(metric_name, RLMetric.label_of(metric_name)))))


func menu_label() -> String:
	return MENU_LABEL


func build_editor(_context: RLEditorContext, runs: RLRunSet) -> Control:
	return MetricChartForm.new(self, runs.shown_entries())


func problem() -> String:
	return NO_METRICS if metrics.is_empty() else ""


func build(_context: RLEditorContext, _runs: RLRunSet, sync: RLChartSync) -> RLChartView:
	return MetricChartBody.new(self, sync)
