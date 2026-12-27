@tool
extends Control
## The colours of a scale from low to high, with what its two ends stand for beside them. draw_on() draws one on another chart.
## Preloaded, no class_name.

const RLColorScale := preload("res://addons/godot_rl/editor/ui/chart/color_scale.gd")
const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## In text lines.
const WIDTH_LINES := 10.0
const GAP_LINES := 0.4
const LEAST_WIDTH_LINES := 4.0

var _low := ""
var _high := ""
var _kind := RLColorScale.RLKind.SEQUENTIAL


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func show_scale(low: String, high: String, kind: RLColorScale.RLKind) -> void:
	_low = low
	_high = high
	_kind = kind
	queue_redraw()


## Draws `steps` (the colours) with its line of text at `at`, in at most `room` pixels; nothing where that is too narrow.
static func draw_on(control: Control, at: Vector2, room: float, low: String, high: String, steps: PackedColorArray) -> void:
	var line := RLTheme.line_height(control)
	var gap := line * GAP_LINES
	var left := at.x + ChartText.width(control, low) + gap
	var width := minf(line * WIDTH_LINES, at.x + room - left - gap - ChartText.width(control, high))
	if width < line:
		return
	ChartText.draw(control, at, low, RLTheme.dim_text(control))
	for i in steps.size():
		control.draw_rect(Rect2(left + width * i / steps.size(), at.y + line * 0.2, width / steps.size() + 1.0, line * 0.6), steps[i])
	ChartText.draw(control, Vector2(left + width + gap, at.y), high, RLTheme.dim_text(control))


func _get_minimum_size() -> Vector2:
	return Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), RLTheme.line_height(self))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_RESIZED:
		update_minimum_size()
		queue_redraw()


func _draw() -> void:
	draw_on(self, Vector2.ZERO, size.x, _low, _high, RLColorScale.colors(self, _kind))
