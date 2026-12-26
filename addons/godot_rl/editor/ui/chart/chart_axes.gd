@tool
extends RefCounted
## The two axes of a chart: the plot area left inside the labels, round ticks with labels that never touch, an optional
## title under the x axis, and the way between data and pixels. lay_out() computes, draw() only draws. Preloaded, no
## class_name.

const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const Y_TICKS := 4
const X_TICKS := 4
## The room above the plot and under it for the labels, in text lines.
const TOP_LINES := 0.5
const BOTTOM_LINES := 1.5

var x_range := Vector2(0.0, 1.0)
var y_range := Vector2(0.0, 1.0)
## The x values are seconds, labelled as a time.
var x_is_time := false
## What the x axis counts, under its labels; empty for no title.
var x_title := ""
## The least distance between two y ticks: 1 for counts, 0 for any.
var least_y_step := 0.0
var plot := Rect2()
var x_ticks := PackedFloat64Array()
var x_labels := PackedStringArray()
var y_ticks := PackedFloat64Array()
var y_labels := PackedStringArray()


func lay_out(control: Control, x_range_: Vector2, y_range_: Vector2) -> void:
	x_range = x_range_
	y_range = y_range_
	var y_step := maxf(ChartMath.tick_step(y_range.x, y_range.y, Y_TICKS), least_y_step)
	y_ticks = ChartMath.ticks_every(y_range.x, y_range.y, y_step)
	y_labels = ChartMath.tick_labels(y_ticks, y_step)
	var line := RLTheme.line_height(control)
	var left := ChartText.widest(control, y_labels) + line * 0.5
	var under := line * (BOTTOM_LINES + (1.0 if not x_title.is_empty() else 0.0))
	plot = Rect2(left, line * TOP_LINES, maxf(control.size.x - left, 0.0), maxf(control.size.y - line * TOP_LINES - under, 0.0))
	_fit_x_labels(control, line * 0.5)


func to_x(x: float) -> float:
	return plot.position.x + plot.size.x * (x - x_range.x) / (x_range.y - x_range.x)


func to_y(value: float) -> float:
	return plot.end.y - plot.size.y * (value - y_range.x) / (y_range.y - y_range.x)


## The data x under a pixel of the control.
func x_at(position_x: float) -> float:
	if plot.size.x <= 0.0:
		return x_range.x
	return lerpf(x_range.x, x_range.y, clampf((position_x - plot.position.x) / plot.size.x, 0.0, 1.0))


func draw(control: Control) -> void:
	var dim := RLTheme.dim_text(control)
	var grid := RLTheme.grid(control)
	var line := RLTheme.line_height(control)
	for i in y_ticks.size():
		var y := to_y(y_ticks[i])
		control.draw_line(Vector2(plot.position.x, y), Vector2(plot.end.x, y), grid)
		ChartText.draw(control, Vector2(0.0, y - line * 0.5), y_labels[i], dim)
	for i in x_ticks.size():
		var width := ChartText.width(control, x_labels[i])
		ChartText.draw(control, Vector2(clampf(to_x(x_ticks[i]) - width * 0.5, plot.position.x, maxf(control.size.x - width, plot.position.x)),
				plot.end.y + line * 0.5), x_labels[i], dim)
	if not x_title.is_empty():
		var title := ChartText.fitted(control, x_title, plot.size.x)
		ChartText.draw(control, Vector2(plot.get_center().x - ChartText.width(control, title) * 0.5, control.size.y - line), title, dim)


## About `count` ticks of the x axis and their labels, all of one format.
func _label_x_axis(count: int) -> void:
	if x_is_time:
		x_ticks = ChartMath.ticks_every(x_range.x, x_range.y, ChartMath.time_step(x_range.x, x_range.y, count))
		x_labels = PackedStringArray()
		for tick in x_ticks:
			x_labels.append(ChartMath.time_label(tick))
	else:
		var x_step := ChartMath.tick_step(x_range.x, x_range.y, count)
		x_ticks = ChartMath.ticks_every(x_range.x, x_range.y, x_step)
		x_labels = ChartMath.tick_labels(x_ticks, x_step)


## The x axis's ticks, X_TICKS of them or fewer on a narrow plot: as many as leave `gap` between two labels.
func _fit_x_labels(control: Control, gap: float) -> void:
	for count in range(X_TICKS, 0, -1):
		_label_x_axis(count)
		if _x_labels_apart(control, gap):
			return


## Whether every two neighbouring x labels, each centred on its tick, are at least `gap` apart.
func _x_labels_apart(control: Control, gap: float) -> bool:
	for i in range(1, x_ticks.size()):
		var half_widths := (ChartText.width(control, x_labels[i - 1]) + ChartText.width(control, x_labels[i])) * 0.5
		if to_x(x_ticks[i]) - to_x(x_ticks[i - 1]) < half_widths + gap:
			return false
	return true
