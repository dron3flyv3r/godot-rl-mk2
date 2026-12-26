@tool
extends Control
## A line chart of several series (one per run): each drawn as a faint band of its raw values (at every pixel column the
## lowest and highest raw value near it, taking in the smoothed line) under its smoothed line (exponential moving average
## over x), against training steps or wall time, with vertical markers (lesson changes) whose labels step down a line
## when they would overlap. The smoothing reaches a share of the view, not a number of points, so a run with thousands
## of episodes is as smooth as one with a few; the lines are thinned to the plot's pixel columns before they are drawn.
## Drag across it to zoom into that stretch (the lines run on to the view's edges), double-click to see everything
## again; in the STACKED mode the series of one stack (RLChartSeries.stack) add up (each line sits on the one before it
## in its stack and the space between them is filled, for a total made of parts), every stack from zero. Hovering draws a tooltip inside the chart: the x, then each shown series' colour,
## label and smoothed value there, then the markers under the pointer. Everything it draws is computed when the data,
## the view or the size changes (data_changed(), set_view(), ...), not per frame (a DOTTED series' dots too); colours
## and fonts come from the editor theme. Preloaded, no class_name.

const RLChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLChartMarker := preload("res://addons/godot_rl/editor/ui/chart/chart_marker.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLChartHoverRow := preload("res://addons/godot_rl/editor/ui/chart/chart_hover_row.gd")
const RLChartAxes := preload("res://addons/godot_rl/editor/ui/chart/chart_axes.gd")
const ChartTooltip := preload("res://addons/godot_rl/editor/ui/chart/chart_tooltip.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The visible x range changed by a drag or a reset; `zoomed` is false when it shows everything again.
signal view_changed(low: float, high: float, zoomed: bool)

## How the series are placed against each other: LINES draws each on its own scale, STACKED adds each to the ones before it.
enum Stacking { LINES, STACKED }

## The least drag, in pixels, that zooms (a shorter one is a click).
const MIN_DRAG := 4.0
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
## The radius of a dot of a POINTS series, in pixels.
const POINT_RADIUS := 4.0
const DOT_GAP := 3.0
## Values that differ less than this over the whole chart are read with more decimals.
const FINE_RANGE := 0.01

var axis := RLMetricSeries.RLAxis.STEPS:
	set(value):
		axis = value if has_times else RLMetricSeries.RLAxis.STEPS
		_zoomed = false
		data_changed()
## False for points that have an x of their own and no wall time: the chart then keeps that x, whatever axis it is asked for.
var has_times := true
## What an x of its own counts: under the axis and in the tooltip. Empty for the training steps, or for a plain number.
var x_title := "":
	set(value):
		x_title = value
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

var _series: Array[RLChartSeries] = []
var _markers: Array[RLChartMarker] = []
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
var _axes := RLChartAxes.new()
var _hover_values := PackedFloat32Array()
var _hovering := false
var _hover_x := 0.0
var _dragging := false
var _drag_from := 0.0
var _drag_to := 0.0


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_STOP
	clip_contents = true


func set_series(shown: Array[RLChartSeries]) -> void:
	_series = shown.duplicate()
	_hover_values.resize(_series.size())
	data_changed()


## Whether the pointer is over the chart, so its tooltip is drawn.
func is_hovering() -> bool:
	return _hovering


func set_markers(markers: Array[RLChartMarker]) -> void:
	_markers = markers.duplicate()
	data_changed()


## Draws `next`: when they are the lines drawn already (RLChartSeries.same_as), only their points grew and the chart reads
## them again, keeping the lines it has (a run hidden by its colour square stays hidden); else they replace the lines.
func show_series(next: Array[RLChartSeries]) -> void:
	if RLChartSeries.all_same(_series, next):
		data_changed()
	else:
		set_series(next)


## The series' points or their shown flags changed: recompute on the next draw.
func data_changed() -> void:
	_dirty = true
	queue_redraw()


## The lines drawn now.
func series() -> Array[RLChartSeries]:
	return _series.duplicate()


func series_count() -> int:
	return _series.size()


func shown_count() -> int:
	return _series.filter(func(s: RLChartSeries) -> bool: return s.shown).size()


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


## The ticks and labels of both axes.
func axes() -> RLChartAxes:
	_layout()
	return _axes


## The plot area inside the axis labels.
func plot_rect() -> Rect2:
	_layout()
	return _axes.plot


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
	view_changed.emit(_axes.x_range.x, _axes.x_range.y, false)


func is_zoomed() -> bool:
	return _zoomed


## The x range shown now (after a layout).
func view_range() -> Vector2:
	_layout()
	return _axes.x_range


## The y range shown now (after a layout).
func value_range() -> Vector2:
	_layout()
	return _axes.y_range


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
	return _axes.x_at(position_x)


func _notification(what: int) -> void:
	if what == NOTIFICATION_RESIZED or what == NOTIFICATION_THEME_CHANGED:
		data_changed()
	elif what == NOTIFICATION_MOUSE_EXIT and _hovering:
		_hovering = false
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
		values_at(_hover_x)
		queue_redraw()


func _draw() -> void:
	_layout()
	var font := RLTheme.font(self)
	var size_ := RLTheme.font_size(self)
	_axes.draw(self)
	_draw_markers(font, size_)
	for i in _series.size():
		if not _series[i].shown:
			continue
		var color := _series[i].color
		if (show_raw or is_stacked()) and _raw_bands[i].size() > 3:
			draw_mesh(_raw_meshes[i], null, Transform2D.IDENTITY, Color(color, color.a * (STACK_ALPHA if is_stacked() else RAW_ALPHA)))
		if _series[i].line == RLChartSeries.RLLine.DOTTED:
			if _dots[i].size() > 1:
				draw_multiline(_dots[i], color, 2.0, true)
		elif _series[i].line == RLChartSeries.RLLine.POINTS:
			for point in _smooth_points[i]:
				draw_circle(point, POINT_RADIUS, color)
		elif _smooth_points[i].size() > 1:
			draw_polyline(_smooth_points[i], color, 2.0, true)
		elif _smooth_points[i].size() == 1:
			draw_circle(_smooth_points[i][0], POINT_RADIUS, color)
	if _dragging and absf(_drag_to - _drag_from) >= MIN_DRAG:
		var zoom := Rect2(minf(_drag_from, _drag_to), _axes.plot.position.y, absf(_drag_to - _drag_from), _axes.plot.size.y)
		var accent := RLTheme.accent(self)
		draw_rect(zoom, Color(accent, ZOOM_FILL_ALPHA))
		draw_rect(zoom, accent, false)
	if _hovering and not _dragging:
		_draw_hover()


func _draw_markers(font: Font, size_: int) -> void:
	var color := RLTheme.lesson(self)
	for i in _markers.size():
		var x := _marker_x(_markers[i])
		if x < _axes.plot.position.x or x > _axes.plot.end.x:
			continue
		draw_dashed_line(Vector2(x, _axes.plot.position.y), Vector2(x, _axes.plot.end.y), color, 1.0, 4.0)
		var label := _marker_labels[i]
		if label.has_area():
			draw_string(font, Vector2(label.position.x, label.position.y + font.get_ascent(size_)), _markers[i].label,
					HORIZONTAL_ALIGNMENT_LEFT, -1, size_, color)


func _draw_hover() -> void:
	var x := _to_x(_hover_x)
	draw_line(Vector2(x, _axes.plot.position.y), Vector2(x, _axes.plot.end.y), RLTheme.dim_text(self))
	for i in _series.size():
		if not is_nan(_hover_values[i]):
			draw_circle(Vector2(x, _to_y(_hover_height(i))), 3.0, _series[i].color)
	ChartTooltip.draw(self, Vector2(x, _axes.plot.position.y), hover_title(), hover_rows())


## The tooltip's first line while hovering: the x under the pointer ("104k steps", "12:05"), or of the point nearest it for
## points with an x of their own ("Update 12").
func hover_title() -> String:
	if not has_times:
		return ("%s %s" % [x_title, NumberText.short(_nearest_x())]).strip_edges()
	return ChartMath.steps_label(_hover_x) + " steps" if axis == RLMetricSeries.RLAxis.STEPS else ChartMath.time_label(_hover_x)


## The x of the shown point nearest the pointer.
func _nearest_x() -> float:
	var found := _hover_x
	var least := INF
	for i in _series.size():
		var index := ChartMath.nearest(_xs[i], _hover_x) if _series[i].shown else -1
		if index >= 0 and absf(_xs[i][index] - _hover_x) < least:
			found = _xs[i][index]
			least = absf(found - _hover_x)
	return found


func _value_text(value: float) -> String:
	return NumberText.short(value) if _axes.y_range.y - _axes.y_range.x < FINE_RANGE else ChartMath.value_label(value)


## The tooltip's rows while hovering: each shown series with a value there (its colour, label and smoothed value), then
## the markers at the pointer (a label the chart had no room to draw is still read here).
func hover_rows() -> Array[RLChartHoverRow]:
	var rows: Array[RLChartHoverRow] = []
	for i in _series.size():
		if _series[i].shown and not is_nan(_hover_values[i]):
			rows.append(RLChartHoverRow.of(_series[i].color, _series[i].label, _value_text(_hover_values[i])))
	for marker in _markers_at_hover():
		rows.append(RLChartHoverRow.of(RLTheme.lesson(self), marker.label))
	return rows


## The markers within MARKER_HOVER_REACH pixels of the pointer.
func _markers_at_hover() -> Array[RLChartMarker]:
	var found: Array[RLChartMarker] = []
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
		_xs[i] = _series[i].data.xs(axis) if _series[i].data != null else PackedFloat64Array()
	var x_range := _view if _zoomed else _full_x_range()
	var tau := ChartMath.time_constant(smoothing, x_range.y - x_range.x)
	for i in _series.size():
		_smoothed[i] = ChartMath.smoothed(_xs[i], _values_of(_series[i]), tau if _series[i].line != RLChartSeries.RLLine.POINTS else 0.0)
	if is_stacked():
		_stack()
	_axes.x_is_time = axis == RLMetricSeries.RLAxis.TIME
	_axes.x_title = x_title
	_axes.lay_out(self, x_range, _visible_y_range(x_range))
	_resize_meshes()
	for i in _series.size():
		if is_stacked():
			_smooth_points[i] = ChartMath.column_means(_points(_xs[i], _stack_tops[i]))
			_raw_bands[i] = _stack_fill(i)
		else:
			var smooth := _points(_xs[i], _smoothed[i])
			_smooth_points[i] = ChartMath.column_means(smooth) if _series[i].line != RLChartSeries.RLLine.POINTS \
					else _in_plot(ChartMath.points_between(_xs[i], _smoothed[i], _axes.x_range.x, _axes.x_range.y))
			_raw_bands[i] = ChartMath.band(_points(_xs[i], _values_of(_series[i])), smooth, _axes.plot.position.x, _axes.plot.end.x) \
					if show_raw else PackedVector2Array()
		_fill_mesh(_raw_meshes[i], _raw_bands[i])
		var dotted := _series[i].line == RLChartSeries.RLLine.DOTTED
		_dots[i] = ChartMath.dashes(_smooth_points[i], DOT, DOT_GAP) if dotted else PackedVector2Array()
	_place_marker_labels(RLTheme.font(self), RLTheme.font_size(self))


## Adds the smoothed series of each stack up in order: each one's total, and the total of the shown ones before it in
## its stack at the same x.
func _stack() -> void:
	var top_of_stack := {}
	for i in _series.size():
		var tops := PackedFloat32Array()
		var bases := PackedFloat32Array()
		tops.resize(_xs[i].size())
		bases.resize(_xs[i].size())
		if _series[i].shown:
			var below: int = top_of_stack.get(_series[i].stack, -1)
			for k in _xs[i].size():
				var at := ChartMath.nearest(_xs[below], _xs[i][k]) if below >= 0 else -1
				bases[k] = _stack_tops[below][at] if at >= 0 else 0.0
				tops[k] = bases[k] + _smoothed[i][k]
			top_of_stack[_series[i].stack] = i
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
	var rows := maxi(int(_axes.plot.size.y / line), 1)
	var order := range(_markers.size())
	order.sort_custom(func(a: int, b: int) -> bool: return _marker_x(_markers[a]) < _marker_x(_markers[b]))
	var placed: Array[Rect2] = []
	var previous := -1
	for i: int in order:
		var x := _marker_x(_markers[i])
		if x < _axes.plot.position.x or x > _axes.plot.end.x:
			continue
		var width := font.get_string_size(_markers[i].label, HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x
		if previous >= 0 and _markers[previous].label == _markers[i].label and x < _marker_labels[previous].end.x + MARKER_LABEL_GAP:
			continue
		var start := x + MARKER_LABEL_GAP
		if start + width > _axes.plot.end.x:
			start = x - MARKER_LABEL_GAP - width
		for row in rows:
			var spot := Rect2(start, _axes.plot.position.y + line * row, width, line)
			if spot.position.x >= _axes.plot.position.x and not _touches(spot.grow(MARKER_LABEL_GAP * 0.5), placed):
				_marker_labels[i] = spot
				placed.append(spot)
				previous = i
				break


static func _touches(rect: Rect2, others: Array[Rect2]) -> bool:
	for other in others:
		if rect.intersects(other):
			return true
	return false


func _marker_x(marker: RLChartMarker) -> float:
	return _to_x(float(marker.step) if axis == RLMetricSeries.RLAxis.STEPS else marker.time)


static func _values_of(one: RLChartSeries) -> PackedFloat32Array:
	return one.data.values if one.data != null else PackedFloat32Array()


func _full_x_range() -> Vector2:
	var low := INF
	var high := -INF
	for i in _series.size():
		if _series[i].shown and not _xs[i].is_empty():
			low = minf(low, _xs[i][0])
			high = maxf(high, _xs[i][_xs[i].size() - 1])
	if low == INF:
		return Vector2(0.0, 1.0)
	return Vector2(low, high) if ChartMath.are_apart(low, high) else Vector2(low, low + ChartMath.margin_of(low))


func _visible_y_range(x_range: Vector2) -> Vector2:
	var low := INF
	var high := -INF
	for i in _series.size():
		if not _series[i].shown or _series[i].data == null:
			continue
		var lines: Array[PackedFloat32Array] = []
		lines.append(_stack_tops[i] if is_stacked() else _smoothed[i])
		if show_raw and not is_stacked():
			lines.append(_series[i].data.values)
		for values in lines:
			for point in ChartMath.in_view(_xs[i], values, x_range.x, x_range.y):
				low = minf(low, point.y)
				high = maxf(high, point.y)
	if is_stacked() and low != INF:
		low = 0.0
	if low == INF:
		return Vector2(0.0, 1.0)
	if not ChartMath.are_apart(low, high):
		return ChartMath.as_range(low - ChartMath.margin_of(low), high + ChartMath.margin_of(high))
	var pad := (high - low) * 0.05
	return ChartMath.as_range(low if is_stacked() else low - pad, high + pad)


## The points of a series in view (and its values at the view's edges where it goes on past them), in control coordinates.
func _points(xs: PackedFloat64Array, values: PackedFloat32Array) -> PackedVector2Array:
	return _in_plot(ChartMath.in_view(xs, values, _axes.x_range.x, _axes.x_range.y))


func _in_plot(points: PackedVector2Array) -> PackedVector2Array:
	for i in points.size():
		points[i] = Vector2(_to_x(points[i].x), _to_y(points[i].y))
	return points


func _to_x(x: float) -> float:
	return _axes.to_x(x)


func _to_y(value: float) -> float:
	return _axes.to_y(value)
