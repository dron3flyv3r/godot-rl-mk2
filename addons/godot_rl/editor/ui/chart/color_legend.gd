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


## Draws `steps` (the colours) with its line of text at `at`, in at most `room` pixels. Where that is too narrow for the ends beside the
## colours, they stand on them.
static func draw_on(control: Control, at: Vector2, room: float, low: String, high: String, steps: PackedColorArray) -> void:
	var line := RLTheme.line_height(control)
	var gap := line * GAP_LINES
	var left := at.x + ChartText.width(control, low) + gap
	var width := minf(line * WIDTH_LINES, at.x + room - left - gap - ChartText.width(control, high))
	if width < line:
		_draw_narrow(control, at, room, low, high, steps)
		return
	ChartText.draw(control, at, low, RLTheme.dim_text(control))
	_draw_steps(control, Rect2(left, at.y + line * 0.2, width, line * 0.6), steps)
	ChartText.draw(control, Vector2(left + width + gap, at.y), high, RLTheme.dim_text(control))


static func _draw_narrow(control: Control, at: Vector2, room: float, low: String, high: String, steps: PackedColorArray) -> void:
	_draw_steps(control, Rect2(at, Vector2(room, RLTheme.line_height(control))), steps)
	var inks := PackedColorArray([RLTheme.text(control), RLTheme.field(control)])
	var half := room * 0.5 - RLTheme.line_height(control, GAP_LINES)
	var left := ChartText.fitted(control, low, half)
	var right := ChartText.fitted(control, high, half)
	ChartText.draw(control, at, left, RLColorScale.readable_on(steps[0], inks))
	ChartText.draw(control, at + Vector2(room - ChartText.width(control, right), 0.0), right, RLColorScale.readable_on(steps[-1], inks))


static func _draw_steps(control: Control, box: Rect2, steps: PackedColorArray) -> void:
	for i in steps.size():
		control.draw_rect(Rect2(box.position.x + box.size.x * i / steps.size(), box.position.y, box.size.x / steps.size() + 1.0, box.size.y), steps[i])


func _get_minimum_size() -> Vector2:
	return Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), RLTheme.line_height(self))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_RESIZED:
		update_minimum_size()
		queue_redraw()


func _draw() -> void:
	draw_on(self, Vector2.ZERO, size.x, _low, _high, RLColorScale.colors(self, _kind))
