@tool
extends VBoxContainer
## The body of an RLMetricChart's card: its line chart, and under it a dim note naming the chosen metrics that no shown
## run has (the chart stays, empty when no shown run has any of them). Preloaded, no class_name.

const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const MISSING := "No shown run has %s"

var chart := RLChart.new()
var note := Label.new()
## The lines drawn now.
var series: Array[ChartSeries] = []


func _init() -> void:
	chart.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(chart)
	note.visible = false
	note.clip_text = true
	note.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	note.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(note)


## Draws `next`; when they are the lines drawn already, only their points grew and the chart reads them again.
func show_lines(next: Array[ChartSeries]) -> void:
	if _same_lines(next):
		chart.data_changed()
	else:
		series = next
		chart.set_series(next)


## Names the metrics no shown run has (none: the note is hidden).
func show_missing(metric_names: Array[StringName]) -> void:
	var text := MISSING % ", ".join(PackedStringArray(metric_names)) if not metric_names.is_empty() else ""
	if note.text != text:
		note.text = text
		note.tooltip_text = text
	note.visible = not text.is_empty()


func _same_lines(next: Array[ChartSeries]) -> bool:
	if series.size() != next.size():
		return false
	for i in series.size():
		if series[i].data != next[i].data or series[i].color != next[i].color or series[i].label != next[i].label \
				or series[i].stack != next[i].stack:
			return false
	return true


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		note.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
