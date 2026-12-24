@tool
extends RefCounted
## One line of a chart: its label and colour (a run's colour from RLTheme.run) and its points, a MetricSeries (steps,
## times and values; the chart reads whichever axis it shows). The data is the series the metrics reader fills, so
## new points show after the chart's data_changed(). A series is drawn as a solid line, or dotted for a second reading of
## the same run beside it (the evaluation reward next to the episode reward). On a stacked chart the series of one stack
## add up, and each stack starts from zero (one stack per run: its parts). Preloaded, no class_name.

const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")

## How the series is drawn: its smoothed line, or only its own points, as dots.
enum RLLine { SOLID, DOTTED, POINTS }

var label := ""
var color := Color()
var data: RLMetricSeries
var line := RLLine.SOLID
## The stack the series adds to on a stacked chart.
var stack := 0
## Hidden series keep their place (and colour) but are not drawn.
var shown := true


static func of(label_: String, color_: Color, data_: RLMetricSeries, line_ := RLLine.SOLID, stack_ := 0) -> RefCounted:
	var series: RefCounted = load("res://addons/godot_rl/editor/ui/chart/chart_series.gd").new()
	series.label = label_
	series.color = color_
	series.data = data_
	series.line = line_
	series.stack = stack_
	return series


## Whether `other` draws the same line: the same points (the series object), colour, label, line style and stack. A run's
## lines are the same after new points arrived, so the chart only reads them again.
func same_as(other: RefCounted) -> bool:
	return data == other.data and color == other.color and label == other.label and line == other.line \
			and stack == other.stack


## Whether two lists of lines draw the same lines, in the same order.
static func all_same(current: Array, next: Array) -> bool:
	if current.size() != next.size():
		return false
	for i in current.size():
		if not current[i].same_as(next[i]):
			return false
	return true
