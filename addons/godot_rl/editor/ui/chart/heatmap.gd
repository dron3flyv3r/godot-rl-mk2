@tool
extends Control
## A grid of coloured cells, row by row, with row labels at the left, column labels above and a colour bar below. A cell
## without a value (NaN) stays empty; the cell under the pointer is named with its value. Values are written in the cells
## where they fit. The cells are one small picture stretched over the grid, so thousands cost no more than ten. Runs of columns
## may have a label under them (bands), and a column may be chosen: with a click, or the slider under the grid. Preloaded, no
## class_name.

const RLColorScale := preload("res://addons/godot_rl/editor/ui/chart/color_scale.gd")
const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const ChartTooltip := preload("res://addons/godot_rl/editor/ui/chart/chart_tooltip.gd")
const RLColorLegend := preload("res://addons/godot_rl/editor/ui/chart/color_legend.gd")
const RLColumnSlider := preload("res://addons/godot_rl/editor/ui/chart/column_slider.gd")
const RLHeatmapBand := preload("res://addons/godot_rl/editor/ui/chart/heatmap_band.gd")
const RLChartHoverRow := preload("res://addons/godot_rl/editor/ui/chart/chart_hover_row.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## Sizes in text lines.
const ROW_LINES := 1.5
const MOST_GRID_LINES := 28.0
const WIDEST_CELL_LINES := 7.0
const COLUMN_LABEL_LINES := 7.0
const LEGEND_LINES := 1.5
const BAND_LINES := 1.2
const SLIDER_LINES := 1.3
const GAP_LINES := 0.4
const LEAST_WIDTH_LINES := 8.0
## The most of the width the row labels take.
const ROW_LABEL_SHARE := 0.35
## The picture of the cells is never larger; more cells than this show every so many.
const MOST_PIXELS := 4096
## Values are written in the cells of a grid of at most this many.
const MOST_WRITTEN := 600
const EMPTY := "no value"
const COUNTED := "%s %d"
const PLACE := "%s %d of %d"
## The line around the chosen column is never closer together than this.
const LEAST_MARK := 3.0

## The user chose a column. `more_may_follow`: with the slider or by dragging over the cells.
signal column_picked(column: int, more_may_follow: bool)

## What one column is ("step"): columns without labels are then counted from 1. Set this and what follows before show_values().
var column_name := ""
## What the ends of the scale mean; empty for their numbers.
var low_title := ""
var high_title := ""
var bands_title := ""
var bands: Array[RLHeatmapBand] = []
## Whether a column can be chosen.
var clickable := false
var column_slider := RLColumnSlider.new()

var _rows := PackedStringArray()
var _columns := PackedStringArray()
var _values := PackedFloat32Array()
var _kind := RLColorScale.RLKind.SEQUENTIAL
var _row_count := 0
var _column_count := 0
var _range := Vector2.ZERO
var _colors := PackedColorArray()
var _picture: ImageTexture
var _picture_is_old := true
var _row_label_width := 0.0
var _column_label_width := 0.0
var _cell_text_width := 0.0
var _hovered := Vector2i(-1, -1)
var _chosen := -1
var _is_dragging := false


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	column_slider.column_picked.connect(_pick)
	add_child(column_slider)


## Either list of labels may be empty: the cells are then counted from the values.
func show_values(rows: PackedStringArray, columns: PackedStringArray, values: PackedFloat32Array, kind: RLColorScale.RLKind) -> void:
	_rows = rows
	_columns = columns
	_values = values
	_kind = kind
	_column_count = columns.size() if not columns.is_empty() else ceili(float(values.size()) / maxi(rows.size(), 1))
	_row_count = rows.size() if not rows.is_empty() else ceili(float(values.size()) / maxi(_column_count, 1))
	_range = RLColorScale.range_of(values, kind)
	_chosen = mini(_chosen, _column_count - 1) if clickable else -1
	_measure()


## Marks a column; -1 for none.
func choose_column(column: int) -> void:
	_chosen = clampi(column, -1, _column_count - 1)
	column_slider.show_column(maxi(_chosen, 0), _column_count)
	queue_redraw()


func chosen_column() -> int:
	return _chosen


## Whether the user is in the middle of choosing a column.
func is_dragging() -> bool:
	return _is_dragging or column_slider.is_dragging()


func is_empty() -> bool:
	return _row_count == 0 or _column_count == 0


func row_count() -> int:
	return _row_count


func column_count() -> int:
	return _column_count


## NaN for a cell without a value.
func value_at(row: int, column: int) -> float:
	var index := row * _column_count + column
	return _values[index] if index < _values.size() else NAN


## What the first and the last colour stand for.
func scale_ends() -> PackedStringArray:
	return [low_title if not low_title.is_empty() else NumberText.short(_range.x), high_title if not high_title.is_empty() else NumberText.short(_range.y)]


## Where the line with the colours starts.
func legend_position() -> Vector2:
	var grid := grid_rect()
	return Vector2(grid.position.x, grid.end.y + _under_grid() + RLTheme.line_height(self, GAP_LINES * 2.0))


## The colour a cell is drawn in; clear for an empty one.
func color_at(row: int, column: int) -> Color:
	var value := value_at(row, column)
	return Color(0, 0, 0, 0) if is_nan(value) else _colors[RLColorScale.step_of(value, _range)]


## The cell under a point as (column, row), or (-1, -1).
func cell_at(point: Vector2) -> Vector2i:
	var grid := grid_rect()
	if is_empty() or not grid.has_point(point):
		return Vector2i(-1, -1)
	var along := (point - grid.position) / grid.size
	return Vector2i(mini(int(along.x * _column_count), _column_count - 1), mini(int(along.y * _row_count), _row_count - 1))


func hover_title() -> String:
	var band := band_at(_hovered.x)
	var place := "%s · %s" % [row_label(_hovered.y), column_label(_hovered.x)]
	return "%s · %s" % [place, band.label] if band != null else place


func hover_value() -> String:
	var value := value_at(_hovered.y, _hovered.x)
	return EMPTY if is_nan(value) else NumberText.short(value)


func row_label(row: int) -> String:
	return _rows[row] if row < _rows.size() else str(row)


func column_label(column: int) -> String:
	if column < _columns.size():
		return _columns[column]
	return COUNTED % [column_name, column + 1] if not column_name.is_empty() else str(column)


## The band under `column`, or null.
func band_at(column: int) -> RLHeatmapBand:
	for band in bands:
		if column >= band.first and column < band.first + band.count:
			return band
	return null


## Where a band is drawn.
func band_rect(band: RLHeatmapBand) -> Rect2:
	var grid := grid_rect()
	var column := grid.size.x / _column_count
	var line := RLTheme.line_height(self)
	return Rect2(grid.position.x + column * band.first, grid.end.y + line * GAP_LINES, column * band.count, line * BAND_LINES)


## Where a column is, over all rows.
func column_rect(column: int) -> Rect2:
	var grid := grid_rect()
	var width := grid.size.x / _column_count
	return Rect2(grid.position.x + width * column, grid.position.y, width, grid.size.y)


## Where the cells are.
func grid_rect() -> Rect2:
	var line := RLTheme.line_height(self)
	var left := minf(_row_label_width, size.x * ROW_LABEL_SHARE)
	if left > 0.0:
		left += line * GAP_LINES
	var width := minf(maxf(size.x - left - _overhang(), 0.0), _column_count * line * WIDEST_CELL_LINES)
	return Rect2(left, _column_label_height(width), width, _grid_height())


func _get_minimum_size() -> Vector2:
	var line := RLTheme.line_height(self)
	return Vector2(line * LEAST_WIDTH_LINES, grid_rect().end.y + _under_grid() + line * (GAP_LINES + LEGEND_LINES))


func _get_tooltip(at: Vector2) -> String:
	for band in bands:
		if band_rect(band).has_point(at):
			return band.label
	return _place_text() if clickable and at.x < grid_rect().position.x and at.y > column_slider.position.y else ""


## How far the slider reaches past the cells on each side.
func _overhang() -> float:
	return column_slider.handle_width() * 0.5 if clickable and _column_count > 1 else 0.0


## The room of the bands and the slider.
func _under_grid() -> float:
	return RLTheme.line_height(self, (GAP_LINES + BAND_LINES if not bands.is_empty() else 0.0) + (GAP_LINES + SLIDER_LINES if clickable else 0.0))


## "step 31 of 74", or the name of the chosen column.
func _place_text() -> String:
	if _chosen < 0:
		return ""
	return column_label(_chosen) if column_name.is_empty() or _chosen < _columns.size() else PLACE % [column_name, _chosen + 1, _column_count]


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_measure()
	elif what == NOTIFICATION_RESIZED:
		_place_slider()
		update_minimum_size()
		queue_redraw()
	elif what == NOTIFICATION_MOUSE_EXIT:
		_hover(Vector2i(-1, -1))


func _gui_input(event: InputEvent) -> void:
	var motion := event as InputEventMouseMotion
	if motion != null:
		_hover(cell_at(motion.position))
		if _is_dragging:
			_pick_at(motion.position, true)
	var click := event as InputEventMouseButton
	if click == null or click.button_index != MOUSE_BUTTON_LEFT or not clickable:
		return
	if click.pressed and cell_at(click.position).x >= 0:
		_is_dragging = true
		column_slider.grab_focus(true)
		_pick_at(click.position, false)
		accept_event()
	elif not click.pressed and _is_dragging:
		_is_dragging = false
		_pick(_chosen, false)


## Chooses the column over or under a point, also of a pointer that left the grid.
func _pick_at(point: Vector2, more_may_follow: bool) -> void:
	var grid := grid_rect()
	var column := clampi(floori((point.x - grid.position.x) / grid.size.x * _column_count), 0, _column_count - 1)
	if column != _chosen or not more_may_follow:
		_pick(column, more_may_follow)


func _pick(column: int, more_may_follow: bool) -> void:
	choose_column(column)
	column_picked.emit(column, more_may_follow)


func _hover(cell: Vector2i) -> void:
	if cell != _hovered:
		_hovered = cell
		queue_redraw()


func _measure() -> void:
	_picture_is_old = true
	_hovered = Vector2i(-1, -1)
	_colors = RLColorScale.colors(self, _kind)
	_row_label_width = maxf(ChartText.widest(self, _rows), ChartText.width(self, bands_title) if not bands.is_empty() else 0.0)
	if clickable:
		var is_counted := _columns.is_empty() and not column_name.is_empty()
		var place := ChartText.width(self, PLACE % [column_name, _column_count, _column_count]) if is_counted else ChartText.widest(self, _columns)
		_row_label_width = maxf(_row_label_width, place + _overhang())
	_column_label_width = ChartText.widest(self, _columns)
	_cell_text_width = 0.0
	if _values.size() <= MOST_WRITTEN:
		for value in _values:
			_cell_text_width = maxf(_cell_text_width, ChartText.width(self, NumberText.short(value)) if not is_nan(value) else 0.0)
	_place_slider()
	update_minimum_size()
	queue_redraw()


func _place_slider() -> void:
	column_slider.visible = clickable and _column_count > 1
	if not column_slider.visible:
		return
	column_slider.show_column(maxi(_chosen, 0), _column_count)
	var line := RLTheme.line_height(self)
	var top := grid_rect().end.y + line * GAP_LINES + (line * (BAND_LINES + GAP_LINES) if not bands.is_empty() else 0.0)
	column_slider.line_up(grid_rect().position.x, grid_rect().size.x / _column_count, top, line * SLIDER_LINES)


func _grid_height() -> float:
	return RLTheme.line_height(self, minf(_row_count * ROW_LINES, MOST_GRID_LINES))


## The labels lie flat when each fits over its column, else they stand.
func _column_label_height(width: float) -> float:
	if _columns.is_empty():
		return 0.0
	var line := RLTheme.line_height(self)
	if _labels_lie_flat(width):
		return line * (1.0 + GAP_LINES)
	return minf(_column_label_width, line * COLUMN_LABEL_LINES) + line * GAP_LINES


func _labels_lie_flat(width: float) -> bool:
	return _column_label_width + RLTheme.line_height(self, GAP_LINES) <= width / _column_count


func _draw() -> void:
	if is_empty():
		return
	if _picture_is_old:
		_paint()
	var grid := grid_rect()
	draw_rect(grid, RLTheme.field(self))
	draw_texture_rect(_picture, grid, false)
	draw_rect(grid, RLTheme.grid(self), false)
	_draw_row_labels(grid)
	_draw_column_labels(grid)
	_draw_values(grid)
	_draw_bands(grid)
	_draw_chosen(grid)
	var ends := scale_ends()
	RLColorLegend.draw_on(self, legend_position(), size.x - grid.position.x, ends[0], ends[1], _colors)
	if _hovered.x >= 0:
		_draw_hovered(grid)


## One pixel a cell, up to MOST_PIXELS a side.
func _paint() -> void:
	_picture_is_old = false
	var pixels := Vector2i(mini(_column_count, MOST_PIXELS), mini(_row_count, MOST_PIXELS))
	_picture = ImageTexture.create_from_image(RLColorScale.image_of(_values_of(pixels), pixels, _range, _colors))


## The values of a picture of `pixels`: all of them, or those of every so many cells.
func _values_of(pixels: Vector2i) -> PackedFloat32Array:
	if pixels == Vector2i(_column_count, _row_count) and _values.size() == pixels.x * pixels.y:
		return _values
	var picked := PackedFloat32Array()
	picked.resize(pixels.x * pixels.y)
	for y in pixels.y:
		@warning_ignore("integer_division")
		var row := y * _row_count / pixels.y
		for x in pixels.x:
			@warning_ignore("integer_division")
			picked[y * pixels.x + x] = value_at(row, x * _column_count / pixels.x)
	return picked


## A label at every row, or at every so many rows as leave a line for each.
func _draw_row_labels(grid: Rect2) -> void:
	var line := RLTheme.line_height(self)
	var height := grid.size.y / _row_count
	var room := grid.position.x - line * GAP_LINES
	for row in range(0, _rows.size(), ceili(line / height)):
		var text := ChartText.fitted(self, _rows[row], room)
		ChartText.draw(self, Vector2(room - ChartText.width(self, text), grid.position.y + height * (row + 0.5) - line * 0.5), text, RLTheme.dim_text(self))


func _draw_column_labels(grid: Rect2) -> void:
	var line := RLTheme.line_height(self)
	var width := grid.size.x / _column_count
	var room := grid.position.y - line * GAP_LINES
	if _labels_lie_flat(grid.size.x):
		for column in _columns.size():
			var middle := grid.position.x + width * (column + 0.5)
			ChartText.draw(self, Vector2(middle - ChartText.width(self, _columns[column]) * 0.5, 0.0), _columns[column], RLTheme.dim_text(self))
		return
	for column in range(0, _columns.size(), ceili(line / maxf(width, 0.001))):
		draw_set_transform(Vector2(grid.position.x + width * (column + 0.5) - line * 0.5, room), -PI * 0.5)
		ChartText.draw(self, Vector2.ZERO, ChartText.fitted(self, _columns[column], room), RLTheme.dim_text(self))
	draw_set_transform(Vector2.ZERO)


func _draw_values(grid: Rect2) -> void:
	var line := RLTheme.line_height(self)
	var cell := grid.size / Vector2(_column_count, _row_count)
	if _cell_text_width == 0.0 or _cell_text_width + line * GAP_LINES > cell.x or line > cell.y:
		return
	var inks := PackedColorArray([RLTheme.text(self), RLTheme.field(self)])
	for row in _row_count:
		for column in _column_count:
			var value := value_at(row, column)
			if is_nan(value):
				continue
			var text := NumberText.short(value)
			var middle := grid.position + cell * (Vector2(column, row) + Vector2(0.5, 0.5))
			ChartText.draw(self, middle - Vector2(ChartText.width(self, text), line) * 0.5, text,
					RLColorScale.readable_on(color_at(row, column), inks))


## Each band with its label where that fits, and the bands' title before them.
func _draw_bands(grid: Rect2) -> void:
	var line := RLTheme.line_height(self)
	var gap := line * GAP_LINES
	for band in bands:
		var rect := band_rect(band)
		var edge := 1.0 if rect.size.x > LEAST_MARK else 0.0
		draw_rect(Rect2(rect.position.x + edge, rect.position.y, rect.size.x - edge, rect.size.y), RLTheme.grid(self))
		if ChartText.width(self, band.label) + gap <= rect.size.x:
			ChartText.draw(self, rect.get_center() - Vector2(ChartText.width(self, band.label), line) * 0.5, band.label, RLTheme.text(self))
	if not bands.is_empty() and not bands_title.is_empty():
		_draw_before(grid, bands_title, band_rect(bands[0]).get_center().y)


## The line around the chosen column, and which it is before the slider.
func _draw_chosen(grid: Rect2) -> void:
	if _chosen < 0:
		return
	var rect := column_rect(_chosen)
	if rect.size.x < LEAST_MARK:
		rect = Rect2(rect.get_center().x - LEAST_MARK * 0.5, rect.position.y, LEAST_MARK, rect.size.y)
	draw_rect(rect, RLTheme.text(self), false)
	if clickable:
		_draw_before(grid, _place_text(), grid.end.y + _under_grid() - RLTheme.line_height(self, SLIDER_LINES * 0.5), _overhang())


## A dim text left of the grid, as the row labels are; `indent`: how much further left.
func _draw_before(grid: Rect2, text: String, middle: float, indent := 0.0) -> void:
	var line := RLTheme.line_height(self)
	var room := grid.position.x - line * GAP_LINES - indent
	var shown := ChartText.fitted(self, text, room)
	ChartText.draw(self, Vector2(room - ChartText.width(self, shown), middle - line * 0.5), shown, RLTheme.dim_text(self))


func _draw_hovered(grid: Rect2) -> void:
	var cell := grid.size / Vector2(_column_count, _row_count)
	var box := Rect2(grid.position + cell * Vector2(_hovered), cell)
	draw_rect(box, RLTheme.text(self), false, 1.0)
	var swatch := color_at(_hovered.y, _hovered.x)
	ChartTooltip.draw(self, Vector2(box.end.x, box.position.y), hover_title(), [RLChartHoverRow.of(swatch, hover_value())] as Array[RLChartHoverRow])
