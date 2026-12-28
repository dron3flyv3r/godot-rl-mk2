@tool
extends Control
## How many values fall in each bin: a bar between every two neighbouring edges, with the bin under the pointer read out.
## Preloaded, no class_name.

const RLChartAxes := preload("res://addons/godot_rl/editor/ui/chart/chart_axes.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const ChartTooltip := preload("res://addons/godot_rl/editor/ui/chart/chart_tooltip.gd")
const RLChartHoverRow := preload("res://addons/godot_rl/editor/ui/chart/chart_hover_row.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const HEIGHT_LINES := 12.0
const LEAST_WIDTH_LINES := 8.0
const HEADROOM := 1.05
const BAR_ALPHA := 0.75
## Bars wider than this have a pixel between them.
const GAP_FROM_WIDTH := 4.0

var _edges := PackedFloat32Array()
var _drawn_edges := PackedFloat32Array()
var _counts := PackedFloat32Array()
var _axes := RLChartAxes.new()
var _dirty := true
var _hovered := -1
## The bins in the colour of a warning.
var _warned := PackedInt32Array()


func _init() -> void:
	_axes.least_y_step = 1.0
	mouse_filter = Control.MOUSE_FILTER_PASS


## One more edge than there are counts.
func show_bins(edges: PackedFloat32Array, counts: PackedFloat32Array, warned := PackedInt32Array()) -> void:
	_warned = warned
	_edges = edges
	_counts = counts
	_drawn_edges = _finite(edges)
	_hovered = -1
	_changed()


func bin_count() -> int:
	return clampi(_edges.size() - 1, 0, _counts.size())


func axes() -> RLChartAxes:
	_layout()
	return _axes


## A bin's bar.
func bar_rect(bin: int) -> Rect2:
	_layout()
	var left := _axes.to_x(_drawn_edges[bin])
	var right := _axes.to_x(_drawn_edges[bin + 1])
	var top := _axes.to_y(_counts[bin])
	return Rect2(left, top, maxf(right - left - (1.0 if right - left > GAP_FROM_WIDTH else 0.0), 1.0), _axes.plot.end.y - top)


func color_of(bin: int) -> Color:
	return RLTheme.warning(self) if _warned.has(bin) else RLTheme.run(self, 0)


## The bin at a pixel of the width, -1 outside.
func bin_at(position_x: float) -> int:
	_layout()
	if position_x < _axes.plot.position.x or position_x > _axes.plot.end.x:
		return -1
	for bin in bin_count():
		if position_x <= _axes.to_x(_drawn_edges[bin + 1]):
			return bin
	return -1


func hover_title() -> String:
	return "%s to %s" % [NumberText.short(_edges[_hovered]), NumberText.short(_edges[_hovered + 1])]


func hover_value() -> String:
	return RunText.count(int(_counts[_hovered]))


func _get_minimum_size() -> Vector2:
	return Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), RLTheme.line_height(self, HEIGHT_LINES))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_RESIZED:
		update_minimum_size()
		_changed()
	elif what == NOTIFICATION_MOUSE_EXIT:
		_hover(-1)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		_hover(bin_at(event.position.x))


func _hover(bin: int) -> void:
	if bin != _hovered:
		_hovered = bin
		queue_redraw()


func _changed() -> void:
	_dirty = true
	queue_redraw()


func _layout() -> void:
	if not _dirty:
		return
	_dirty = false
	var most := 0.0
	for bin in bin_count():
		most = maxf(most, _counts[bin])
	var low := _drawn_edges[0] if bin_count() > 0 else 0.0
	var high := _drawn_edges[bin_count()] if bin_count() > 0 else 1.0
	if not ChartMath.are_apart(low, high):
		high = low + ChartMath.margin_of(low)
	_axes.lay_out(self, Vector2(low, high), Vector2(0.0, most * HEADROOM if most > 0.0 else 1.0))


func _draw() -> void:
	_layout()
	_axes.draw(self)
	for bin in bin_count():
		var color := color_of(bin)
		if _counts[bin] > 0.0:
			draw_rect(bar_rect(bin), color if bin == _hovered else Color(color, BAR_ALPHA))
	if _hovered >= 0:
		var bar := bar_rect(_hovered)
		ChartTooltip.draw(self, Vector2(bar.end.x, _axes.plot.position.y), hover_title(), [RLChartHoverRow.of(color_of(_hovered), hover_value())] as Array[RLChartHoverRow])


## The edges to draw: an open first or last bin gets the width of the one beside it.
static func _finite(edges: PackedFloat32Array) -> PackedFloat32Array:
	var drawn := edges.duplicate()
	var last := drawn.size() - 1
	if last < 1:
		return drawn
	if not is_finite(drawn[last]):
		drawn[last] = drawn[last - 1] + _width_of(edges, last - 2) if is_finite(drawn[last - 1]) else 1.0
	if not is_finite(drawn[0]):
		drawn[0] = drawn[1] - _width_of(edges, 1)
	return drawn


static func _width_of(edges: PackedFloat32Array, bin: int) -> float:
	var width := edges[bin + 1] - edges[bin] if bin >= 0 and bin + 1 < edges.size() else NAN
	return width if is_finite(width) and width > 0.0 else 1.0
