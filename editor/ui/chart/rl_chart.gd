@tool
extends Control
## A line chart of several series (one per run): each drawn raw (faint) and smoothed (exponential moving average),
## against training steps or wall time, with vertical markers (lesson changes) whose labels step down a line when they
## would overlap. The smoothing is set per share of the view, not per point, so a run with thousands of episodes is
## as smooth as one with a few; the lines are thinned to the plot's pixel columns before they are drawn. Drag across it to zoom into that
## stretch, double-click to see everything again; hovering shows each series' value at that x. Everything it draws is
## computed when the data, the view or the size changes (data_changed(), set_view(), ...), not per frame; colours and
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

## The least drag, in pixels, that zooms (a shorter one is a click).
const MIN_DRAG := 4.0
const Y_TICKS := 4
const X_TICKS := 4
const RAW_ALPHA := 0.25
const ZOOM_FILL_ALPHA := 0.12
## The view is this many smoothing stretches wide: at smoothing s, each 1/SMOOTHING_SPAN of the points in view keeps s
## of the average.
const SMOOTHING_SPAN := 100.0
## The gap, in pixels, between a marker's line and its label.
const MARKER_LABEL_GAP := 4.0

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
## Times the drawing was recomputed (tests: the chart does no work while nothing changes).
var rebuilds := 0

var _series: Array[ChartSeries] = []
var _markers: Array[ChartMarker] = []
var _zoomed := false
var _view := Vector2.ZERO
var _dirty := true
var _xs: Array[PackedFloat64Array] = []
var _smoothed: Array[PackedFloat32Array] = []
var _raw_points: Array[PackedVector2Array] = []
var _smooth_points: Array[PackedVector2Array] = []
## Where each marker's label is drawn (in marker order); an empty rect when it is out of view or has no room.
var _marker_labels: Array[Rect2] = []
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


## The faint raw line of series `index` as drawn, in control coordinates.
func raw_line(index: int) -> PackedVector2Array:
	_layout()
	return _raw_points[index]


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
	for tick in ChartMath.ticks(_y_range.x, _y_range.y, Y_TICKS):
		var y := _to_y(tick)
		draw_line(Vector2(_plot.position.x, y), Vector2(_plot.end.x, y), grid)
		draw_string(font, Vector2(0.0, y + font.get_ascent(size_) * 0.5), ChartMath.value_label(tick), HORIZONTAL_ALIGNMENT_LEFT, -1, size_, dim)
	for tick in ChartMath.ticks(_x_range.x, _x_range.y, X_TICKS):
		var label := ChartMath.steps_label(tick) if axis == MetricSeries.Axis.STEPS else ChartMath.time_label(tick)
		var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x
		draw_string(font, Vector2(clampf(_to_x(tick) - width * 0.5, _plot.position.x, size.x - width), size.y - font.get_descent(size_)),
				label, HORIZONTAL_ALIGNMENT_LEFT, -1, size_, dim)
	_draw_markers(font, size_)
	for i in _series.size():
		if not _series[i].shown:
			continue
		var color := _series[i].color
		if show_raw and _raw_points[i].size() > 1:
			draw_polyline(_raw_points[i], Color(color, color.a * RAW_ALPHA), 1.0, true)
		if _smooth_points[i].size() > 1:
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
			draw_circle(Vector2(x, _to_y(_hover_values[i])), 3.0, _series[i].color)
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


## The tooltip's lines while hovering: the x ("at 104k steps"), then each shown series' label and smoothed value.
func hover_lines() -> PackedStringArray:
	var lines := PackedStringArray()
	var at := ChartMath.steps_label(_hover_x) + " steps" if axis == MetricSeries.Axis.STEPS else ChartMath.time_label(_hover_x)
	lines.append("at " + at)
	for i in _series.size():
		if _series[i].shown and not is_nan(_hover_values[i]):
			lines.append("%s  %s" % [_series[i].label, ChartMath.value_label(_hover_values[i])])
	return lines


## The colour of the n-th series with a value under the pointer.
func _shown_color(n: int) -> Color:
	for i in _series.size():
		if _series[i].shown and not is_nan(_hover_values[i]):
			if n == 0:
				return _series[i].color
			n -= 1
	return Color()


## Recomputes what _draw() uses, only when something changed.
func _layout() -> void:
	if not _dirty:
		return
	_dirty = false
	rebuilds += 1
	_xs.resize(_series.size())
	_smoothed.resize(_series.size())
	_raw_points.resize(_series.size())
	_smooth_points.resize(_series.size())
	for i in _series.size():
		_xs[i] = _x_values(_series[i].data)
	_x_range = _view if _zoomed else _full_x_range()
	for i in _series.size():
		var weight := ChartMath.point_weight(smoothing, _count_in_view(_xs[i]), SMOOTHING_SPAN)
		_smoothed[i] = ChartMath.ema(_values_of(_series[i]), weight, PackedFloat32Array())
	_y_range = _visible_y_range()
	var font := RLTheme.font(self)
	var size_ := RLTheme.font_size(self)
	var label_width := 0.0
	for tick in ChartMath.ticks(_y_range.x, _y_range.y, Y_TICKS):
		label_width = maxf(label_width, font.get_string_size(ChartMath.value_label(tick), HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x)
	var line := font.get_height(size_)
	_plot = Rect2(label_width + line * 0.5, line * 0.5, maxf(size.x - label_width - line * 0.5, 0.0), maxf(size.y - line * 2.0, 0.0))
	for i in _series.size():
		_raw_points[i] = ChartMath.envelope(_points(_xs[i], _values_of(_series[i])))
		_smooth_points[i] = ChartMath.column_means(_points(_xs[i], _smoothed[i]))
	_place_marker_labels(font, size_)


## Each marker's label sits right of its line on the top text row with room; a label that fits on no row of the plot
## is left out (its dashed line still shows).
func _place_marker_labels(font: Font, size_: int) -> void:
	_marker_labels.resize(_markers.size())
	_marker_labels.fill(Rect2())
	var line := font.get_height(size_)
	var rows := maxi(int(_plot.size.y / line), 1)
	var row_ends := PackedFloat32Array()
	var order := range(_markers.size())
	order.sort_custom(func(a: int, b: int) -> bool: return _marker_x(_markers[a]) < _marker_x(_markers[b]))
	for i: int in order:
		var x := _marker_x(_markers[i])
		if x < _plot.position.x or x > _plot.end.x:
			continue
		var width := font.get_string_size(_markers[i].label, HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x
		var start := x + MARKER_LABEL_GAP
		var row := 0
		while row < row_ends.size() and row_ends[row] > start:
			row += 1
		if row >= rows:
			continue
		if row == row_ends.size():
			row_ends.append(0.0)
		row_ends[row] = start + width + MARKER_LABEL_GAP
		_marker_labels[i] = Rect2(start, _plot.position.y + line * row, width, line)


func _marker_x(marker: ChartMarker) -> float:
	return _to_x(float(marker.step) if axis == MetricSeries.Axis.STEPS else marker.time)


func _count_in_view(xs: PackedFloat64Array) -> int:
	var count := 0
	for x in xs:
		if x >= _x_range.x and x <= _x_range.y:
			count += 1
	return count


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
				low = minf(low, minf(values[j], _smoothed[i][j]))
				high = maxf(high, maxf(values[j], _smoothed[i][j]))
	if low == INF:
		return Vector2(0.0, 1.0)
	if high - low < 1e-6:
		return Vector2(low - 1.0, high + 1.0)
	var pad := (high - low) * 0.05
	return Vector2(low - pad, high + pad)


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
