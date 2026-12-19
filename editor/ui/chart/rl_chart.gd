@tool
extends Control
## A line chart of several series (one per run): each drawn as a faint band of its raw values (the lowest and highest of
## every few pixel columns) under its smoothed line (exponential moving average over x), against training steps or wall time,
## with vertical markers (lesson changes) whose labels step down a line when they would overlap. The smoothing reaches a
## share of the view, not a number of points, so a run with thousands of episodes is as smooth as one with a few; the
## lines are thinned to the plot's pixel columns before they are drawn. Drag across it to zoom into that stretch,
## double-click to see everything again; in the STACKED mode the series add up (each line sits on the one before it and the space
## between them is filled, for a total made of parts); hovering shows each series' value at that x and the markers there. Everything it draws is
## computed when the data, the view or the size changes (data_changed(), set_view(), ...), not per frame (a DOTTED series'
## dots too); colours and
## fonts come from the editor theme. Preloaded, no class_name.

const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const ChartMarker := preload("res://addons/godot_rl/editor/ui/chart/chart_marker.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The pointer is at data x `x`; `values` holds each series' smoothed value there (NAN when hidden or empty).
signal hovered(x: float, values: PackedFloat32Array)
signal hover_ended()
## The visible x range changed by a drag or a reset; `zoomed` is false when it shows everything again.
signal view_changed(low: float, high: float, zoomed: bool)

## How the series are placed against each other: LINES draws each on its own scale, STACKED adds each to the ones before it.
enum Stacking { LINES, STACKED }

## The least drag, in pixels, that zooms (a shorter one is a click).
const MIN_DRAG := 4.0
const Y_TICKS := 4
const X_TICKS := 4
const RAW_ALPHA := 0.12
const ZOOM_FILL_ALPHA := 0.12
const STACK_ALPHA := 0.35
## A strip of fewer vertices than this has no triangle.
const MIN_STRIP_VERTICES := 3
## A marker is under the pointer, for the tooltip, within this many pixels of it.
const MARKER_HOVER_REACH := 6.0
## The gap, in pixels, between a marker's line and its label.
const MARKER_LABEL_GAP := 4.0
## A DOTTED series' dots and the gaps between them, in pixels.
const DOT := 2.0
const DOT_GAP := 3.0

var axis := MetricSeries.Axis.STEPS:
	set(value):
		axis = value
		_zoomed = false
		data_changed()
## 0 draws the values as they are; 0.9 smooths heavily.
var smoothing := 0.6:
	set(value):
		smoothing = clampf(value, 0.0, 0.99)
		data_changed()
var show_raw := true:
	set(value):
		show_raw = value
		data_changed()
var stacking := Stacking.LINES:
	set(value):
		stacking = value
		data_changed()
## Times the drawing was recomputed (tests: the chart does no work while nothing changes).
var rebuilds := 0

var _series: Array[ChartSeries] = []
var _markers: Array[ChartMarker] = []
var _zoomed := false
var _view := Vector2.ZERO
var _dirty := true
var _xs: Array[PackedFloat64Array] = []
var _smoothed: Array[PackedFloat32Array] = []
var _raw_bands: Array[PackedVector2Array] = []
var _raw_meshes: Array[ArrayMesh] = []
var _smooth_points: Array[PackedVector2Array] = []
## A DOTTED series' line as dots (start-end pairs); empty for a SOLID one.
var _dots: Array[PackedVector2Array] = []
## While stacked: each series' running total (its line) and the total of the series before it (its fill's lower edge), at its xs.
var _stack_tops: Array[PackedFloat32Array] = []
var _stack_bases: Array[PackedFloat32Array] = []
## Where each marker's label is drawn (in marker order); an empty rect when it is out of view or has no room.
var _marker_labels: Array[Rect2] = []
var _x_ticks := PackedFloat64Array()
var _x_labels := PackedStringArray()
var _y_ticks := PackedFloat64Array()
var _y_labels := PackedStringArray()
var _x_range := Vector2.ZERO
var _y_range := Vector2.ZERO
var _plot := Rect2()
var _hover_values := PackedFloat32Array()
var _hovering := false
var _hover_x := 0.0
var _dragging := false
var _drag_from := 0.0
var _drag_to := 0.0


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_STOP
	clip_contents = true


func set_series(series: Array[ChartSeries]) -> void:
	_series = series.duplicate()
	_hover_values.resize(_series.size())
	data_changed()


func set_markers(markers: Array[ChartMarker]) -> void:
	_markers = markers.duplicate()
	data_changed()


## The series' points or their shown flags changed: recompute on the next draw.
func data_changed() -> void:
	_dirty = true
	queue_redraw()


func series_count() -> int:
	return _series.size()


func shown_count() -> int:
	return _series.filter(func(s: ChartSeries) -> bool: return s.shown).size()


func marker_count() -> int:
	return _markers.size()


## Where each marker's label is drawn, in marker order (an empty rect when it is not drawn).
func marker_label_rects() -> Array[Rect2]:
	_layout()
	return _marker_labels


## The faint band of the raw values of series `index` as drawn (a triangle strip: the top and the bottom of each pixel
## column), in control coordinates.
func raw_band(index: int) -> PackedVector2Array:
	_layout()
	return _raw_bands[index]


## The smoothed line of series `index` as drawn, in control coordinates.
func smoothed_line(index: int) -> PackedVector2Array:
	_layout()
	return _smooth_points[index]


## The plot area inside the axis labels.
func plot_rect() -> Rect2:
	_layout()
	return _plot


## Shows only x from low to high (the axis' units).
func set_view(low: float, high: float) -> void:
	if not (high > low):
		return
	_zoomed = true
	_view = Vector2(low, high)
	data_changed()
	view_changed.emit(low, high, true)


## Shows every point again.
func reset_view() -> void:
	_zoomed = false
	data_changed()
	_layout()
	view_changed.emit(_x_range.x, _x_range.y, false)


func is_zoomed() -> bool:
	return _zoomed


## The x range shown now (after a layout).
func view_range() -> Vector2:
	_layout()
	return _x_range


## The y range shown now (after a layout).
func value_range() -> Vector2:
	_layout()
	return _y_range


## Each series' smoothed value at the point nearest `x` (NAN when hidden or empty), in series order.
func values_at(x: float) -> PackedFloat32Array:
	_layout()
	for i in _series.size():
		var index := ChartMath.nearest(_xs[i], x)
		_hover_values[i] = _smoothed[i][index] if _series[i].shown and index >= 0 else NAN
	return _hover_values


## The data x under a point of the control.
func x_at(position_x: float) -> float:
	_layout()
	if _plot.size.x <= 0.0:
		return _x_range.x
	return lerpf(_x_range.x, _x_range.y, clampf((position_x - _plot.position.x) / _plot.size.x, 0.0, 1.0))


func _notification(what: int) -> void:
	if what == NOTIFICATION_RESIZED or what == NOTIFICATION_THEME_CHANGED:
		data_changed()
	elif what == NOTIFICATION_MOUSE_EXIT and _hovering:
		_hovering = false
		hover_ended.emit()
		queue_redraw()


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.double_click:
			_dragging = false
			reset_view()
		elif event.pressed:
			_dragging = true
			_drag_from = event.position.x
			_drag_to = event.position.x
		elif _dragging:
			_dragging = false
			if absf(_drag_to - _drag_from) >= MIN_DRAG:
				set_view(x_at(minf(_drag_from, _drag_to)), x_at(maxf(_drag_from, _drag_to)))
			queue_redraw()
		accept_event()
	elif event is InputEventMouseMotion:
		if _dragging:
			_drag_to = event.position.x
		_hovering = true
		_hover_x = x_at(event.position.x)
		hovered.emit(_hover_x, values_at(_hover_x))
		queue_redraw()


func _draw() -> void:
	_layout()
	var font := RLTheme.font(self)
	var size_ := RLTheme.font_size(self)
	var dim := RLTheme.dim_text(self)
	var grid := RLTheme.grid(self)
	for i in _y_ticks.size():
		var y := _to_y(_y_ticks[i])
		draw_line(Vector2(_plot.position.x, y), Vector2(_plot.end.x, y), grid)
		draw_string(font, Vector2(0.0, y + font.get_ascent(size_) * 0.5), _y_labels[i], HORIZONTAL_ALIGNMENT_LEFT, -1, size_, dim)
	for i in _x_ticks.size():
		var width := font.get_string_size(_x_labels[i], HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x
		draw_string(font, Vector2(clampf(_to_x(_x_ticks[i]) - width * 0.5, _plot.position.x, size.x - width), size.y - font.get_descent(size_)),
				_x_labels[i], HORIZONTAL_ALIGNMENT_LEFT, -1, size_, dim)
	_draw_markers(font, size_)
	for i in _series.size():
		if not _series[i].shown:
			continue
		var color := _series[i].color
		if (show_raw or is_stacked()) and _raw_bands[i].size() > 3:
			draw_mesh(_raw_meshes[i], null, Transform2D.IDENTITY, Color(color, color.a * (STACK_ALPHA if is_stacked() else RAW_ALPHA)))
		if _series[i].line == ChartSeries.Line.DOTTED:
			if _dots[i].size() > 1:
				draw_multiline(_dots[i], color, 2.0, true)
		elif _smooth_points[i].size() > 1:
			draw_polyline(_smooth_points[i], color, 2.0, true)
	if _dragging and absf(_drag_to - _drag_from) >= MIN_DRAG:
		var zoom := Rect2(minf(_drag_from, _drag_to), _plot.position.y, absf(_drag_to - _drag_from), _plot.size.y)
		var accent := RLTheme.accent(self)
		draw_rect(zoom, Color(accent, ZOOM_FILL_ALPHA))
		draw_rect(zoom, accent, false)
	if _hovering and not _dragging:
		_draw_hover(font, size_)


func _draw_markers(font: Font, size_: int) -> void:
	var color := RLTheme.lesson(self)
	for i in _markers.size():
		var x := _marker_x(_markers[i])
		if x < _plot.position.x or x > _plot.end.x:
			continue
		draw_dashed_line(Vector2(x, _plot.position.y), Vector2(x, _plot.end.y), color, 1.0, 4.0)
		var label := _marker_labels[i]
		if label.has_area():
			draw_string(font, Vector2(label.position.x, label.position.y + font.get_ascent(size_)), _markers[i].label,
					HORIZONTAL_ALIGNMENT_LEFT, -1, size_, color)


func _draw_hover(font: Font, size_: int) -> void:
	var x := _to_x(_hover_x)
	draw_line(Vector2(x, _plot.position.y), Vector2(x, _plot.end.y), RLTheme.dim_text(self))
	for i in _series.size():
		if not is_nan(_hover_values[i]):
			draw_circle(Vector2(x, _to_y(_hover_height(i))), 3.0, _series[i].color)
	var lines := hover_lines()
	var line := font.get_height(size_)
	var width := 0.0
	for text in lines:
		width = maxf(width, font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x)
	var panel := get_theme_stylebox(&"panel", &"TooltipPanel")
	var box := Rect2(Vector2.ZERO, Vector2(width + line, line * lines.size()) + panel.get_minimum_size())
	box.position = Vector2(x + line * 0.5 if x + line * 0.5 + box.size.x <= size.x else x - line * 0.5 - box.size.x, _plot.position.y)
	draw_style_box(panel, box)
	var text_color := get_theme_color(&"font_color", &"TooltipLabel")
	var origin := box.position + panel.get_offset()
	for row in lines.size():
		var baseline := origin + Vector2(line, line * row + font.get_ascent(size_))
		if row > 0:
			draw_line(origin + Vector2(0.0, line * (row + 0.5)), origin + Vector2(line * 0.7, line * (row + 0.5)), _shown_color(row - 1), 3.0)
		draw_string(font, baseline, lines[row], HORIZONTAL_ALIGNMENT_LEFT, -1, size_, text_color)


## The tooltip's lines while hovering: the x ("at 104k steps"), each shown series' label and smoothed value, then the
## markers at the pointer (a label the chart had no room to draw is still read here).
func hover_lines() -> PackedStringArray:
	var lines := PackedStringArray()
	var at := ChartMath.steps_label(_hover_x) + " steps" if axis == MetricSeries.Axis.STEPS else ChartMath.time_label(_hover_x)
	lines.append("at " + at)
	for i in _series.size():
		if _series[i].shown and not is_nan(_hover_values[i]):
			lines.append("%s  %s" % [_series[i].label, ChartMath.value_label(_hover_values[i])])
	for marker in _markers_at_hover():
		lines.append(marker.label)
	return lines


## The markers within MARKER_HOVER_REACH pixels of the pointer.
func _markers_at_hover() -> Array[ChartMarker]:
	var found: Array[ChartMarker] = []
	for marker in _markers:
		if absf(_marker_x(marker) - _to_x(_hover_x)) <= MARKER_HOVER_REACH:
			found.append(marker)
	return found


## Where series `index`'s point at the pointer sits on the y axis: its value, or its running total while stacked.
func _hover_height(index: int) -> float:
	if not is_stacked():
		return _hover_values[index]
	return _stack_tops[index][ChartMath.nearest(_xs[index], _hover_x)]


func is_stacked() -> bool:
	return stacking == Stacking.STACKED


## The colour of the n-th line under the series lines of the tooltip: a series' colour, then the markers'.
func _shown_color(n: int) -> Color:
	for i in _series.size():
		if _series[i].shown and not is_nan(_hover_values[i]):
			if n == 0:
				return _series[i].color
			n -= 1
	return RLTheme.lesson(self)


## Recomputes what _draw() uses, only when something changed.
func _layout() -> void:
	if not _dirty:
		return
	_dirty = false
	rebuilds += 1
	_xs.resize(_series.size())
	_smoothed.resize(_series.size())
	_raw_bands.resize(_series.size())
	_smooth_points.resize(_series.size())
	_dots.resize(_series.size())
	_stack_tops.resize(_series.size())
	_stack_bases.resize(_series.size())
	for i in _series.size():
		_xs[i] = _x_values(_series[i].data)
	_x_range = _view if _zoomed else _full_x_range()
	var tau := ChartMath.time_constant(smoothing, _x_range.y - _x_range.x)
	for i in _series.size():
		_smoothed[i] = ChartMath.smoothed(_xs[i], _values_of(_series[i]), tau)
	if is_stacked():
		_stack()
	_y_range = _visible_y_range()
	_label_axes()
	var font := RLTheme.font(self)
	var size_ := RLTheme.font_size(self)
	var label_width := 0.0
	for label in _y_labels:
		label_width = maxf(label_width, font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x)
	var line := font.get_height(size_)
	_plot = Rect2(label_width + line * 0.5, line * 0.5, maxf(size.x - label_width - line * 0.5, 0.0), maxf(size.y - line * 2.0, 0.0))
	_resize_meshes()
	for i in _series.size():
		if is_stacked():
			_smooth_points[i] = ChartMath.column_means(_points(_xs[i], _stack_tops[i]))
			_raw_bands[i] = _stack_fill(i)
		else:
			_smooth_points[i] = ChartMath.column_means(_points(_xs[i], _smoothed[i]))
			_raw_bands[i] = ChartMath.band(_points(_xs[i], _values_of(_series[i]))) if show_raw else PackedVector2Array()
		_fill_mesh(_raw_meshes[i], _raw_bands[i])
		var dotted := _series[i].line == ChartSeries.Line.DOTTED
		_dots[i] = ChartMath.dashes(_smooth_points[i], DOT, DOT_GAP) if dotted else PackedVector2Array()
	_place_marker_labels(font, size_)


## Adds the smoothed series up in order: each one's total, and the total of the shown ones before it at the same x.
func _stack() -> void:
	var below := -1
	for i in _series.size():
		var tops := PackedFloat32Array()
		var bases := PackedFloat32Array()
		tops.resize(_xs[i].size())
		bases.resize(_xs[i].size())
		if _series[i].shown:
			for k in _xs[i].size():
				var at := ChartMath.nearest(_xs[below], _xs[i][k]) if below >= 0 else -1
				bases[k] = _stack_tops[below][at] if at >= 0 else 0.0
				tops[k] = bases[k] + _smoothed[i][k]
			below = i
		_stack_tops[i] = tops
		_stack_bases[i] = bases


## The fill of stacked series `index`, between its line and the line under it, as a triangle strip.
func _stack_fill(index: int) -> PackedVector2Array:
	var upper := ChartMath.column_means(_points(_xs[index], _stack_tops[index]))
	var lower := ChartMath.column_means(_points(_xs[index], _stack_bases[index]))
	var strip := PackedVector2Array()
	for k in mini(upper.size(), lower.size()):
		strip.append(upper[k])
		strip.append(lower[k])
	return strip


## The ticks of both axes and their labels, all of one number format (decimals from the tick step).
func _label_axes() -> void:
	var y_step := ChartMath.tick_step(_y_range.x, _y_range.y, Y_TICKS)
	_y_ticks = ChartMath.ticks_every(_y_range.x, _y_range.y, y_step)
	_y_labels = ChartMath.tick_labels(_y_ticks, y_step)
	if axis == MetricSeries.Axis.TIME:
		_x_ticks = ChartMath.ticks_every(_x_range.x, _x_range.y, ChartMath.time_step(_x_range.x, _x_range.y, X_TICKS))
		_x_labels = PackedStringArray()
		for tick in _x_ticks:
			_x_labels.append(ChartMath.time_label(tick))
	else:
		var x_step := ChartMath.tick_step(_x_range.x, _x_range.y, X_TICKS)
		_x_ticks = ChartMath.ticks_every(_x_range.x, _x_range.y, x_step)
		_x_labels = ChartMath.tick_labels(_x_ticks, x_step)


func _resize_meshes() -> void:
	var old := _raw_meshes.size()
	_raw_meshes.resize(_series.size())
	for i in range(old, _series.size()):
		_raw_meshes[i] = ArrayMesh.new()


static func _fill_mesh(mesh: ArrayMesh, strip: PackedVector2Array) -> void:
	mesh.clear_surfaces()
	if strip.size() < MIN_STRIP_VERTICES:
		return
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = strip
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLE_STRIP, arrays)


## Each marker's label sits right of its line on the top text row it fits on (left of the line when it would pass the
## plot's right edge). A label that fits nowhere without touching another, or repeats the label before it on the same
## spot (one lesson change of two runs), is left out: its dashed line still shows, and hovering it names it.
func _place_marker_labels(font: Font, size_: int) -> void:
	_marker_labels.resize(_markers.size())
	_marker_labels.fill(Rect2())
	var line := font.get_height(size_)
	var rows := maxi(int(_plot.size.y / line), 1)
	var order := range(_markers.size())
	order.sort_custom(func(a: int, b: int) -> bool: return _marker_x(_markers[a]) < _marker_x(_markers[b]))
	var placed: Array[Rect2] = []
	var previous := -1
	for i: int in order:
		var x := _marker_x(_markers[i])
		if x < _plot.position.x or x > _plot.end.x:
			continue
		var width := font.get_string_size(_markers[i].label, HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x
		if previous >= 0 and _markers[previous].label == _markers[i].label and x < _marker_labels[previous].end.x + MARKER_LABEL_GAP:
			continue
		var start := x + MARKER_LABEL_GAP
		if start + width > _plot.end.x:
			start = x - MARKER_LABEL_GAP - width
		for row in rows:
			var spot := Rect2(start, _plot.position.y + line * row, width, line)
			if spot.position.x >= _plot.position.x and not _touches(spot.grow(MARKER_LABEL_GAP * 0.5), placed):
				_marker_labels[i] = spot
				placed.append(spot)
				previous = i
				break


static func _touches(rect: Rect2, others: Array[Rect2]) -> bool:
	for other in others:
		if rect.intersects(other):
			return true
	return false


func _marker_x(marker: ChartMarker) -> float:
	return _to_x(float(marker.step) if axis == MetricSeries.Axis.STEPS else marker.time)


static func _values_of(series: ChartSeries) -> PackedFloat32Array:
	return series.data.values if series.data != null else PackedFloat32Array()


func _x_values(data: MetricSeries) -> PackedFloat64Array:
	var xs := PackedFloat64Array()
	if data == null:
		return xs
	if axis == MetricSeries.Axis.TIME:
		return data.times
	xs.resize(data.steps.size())
	for i in data.steps.size():
		xs[i] = data.steps[i]
	return xs


func _full_x_range() -> Vector2:
	var low := INF
	var high := -INF
	for i in _series.size():
		if _series[i].shown and not _xs[i].is_empty():
			low = minf(low, _xs[i][0])
			high = maxf(high, _xs[i][_xs[i].size() - 1])
	if low == INF:
		return Vector2(0.0, 1.0)
	return Vector2(low, high) if high > low else Vector2(low, low + 1.0)


func _visible_y_range() -> Vector2:
	var low := INF
	var high := -INF
	for i in _series.size():
		if not _series[i].shown or _series[i].data == null:
			continue
		var values := _series[i].data.values if show_raw else _smoothed[i]
		for j in _xs[i].size():
			if _xs[i][j] >= _x_range.x and _xs[i][j] <= _x_range.y:
				if is_stacked():
					low = 0.0
					high = maxf(high, _stack_tops[i][j])
				else:
					low = minf(low, minf(values[j], _smoothed[i][j]))
					high = maxf(high, maxf(values[j], _smoothed[i][j]))
	if low == INF:
		return Vector2(0.0, 1.0)
	if high - low < 1e-6:
		return Vector2(low - 1.0, high + 1.0)
	var pad := (high - low) * 0.05
	return Vector2(low if is_stacked() else low - pad, high + pad)


func _points(xs: PackedFloat64Array, values: PackedFloat32Array) -> PackedVector2Array:
	var points := PackedVector2Array()
	for i in mini(xs.size(), values.size()):
		if xs[i] >= _x_range.x and xs[i] <= _x_range.y:
			points.append(Vector2(_to_x(xs[i]), _to_y(values[i])))
	return points


func _to_x(x: float) -> float:
	return _plot.position.x + _plot.size.x * (x - _x_range.x) / (_x_range.y - _x_range.x)


func _to_y(value: float) -> float:
	return _plot.end.y - _plot.size.y * (value - _y_range.x) / (_y_range.y - _y_range.x)
