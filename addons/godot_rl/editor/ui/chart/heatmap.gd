@tool
extends Control
## A grid of coloured cells, row by row, with row labels at the left, column labels above and a colour bar below. A cell
## without a value (NaN) stays empty; the cell under the pointer is named with its value. Values are written in the cells
## where they fit. The cells are one small picture stretched over the grid, so thousands cost no more than ten. Preloaded, no
## class_name.

const RLColorScale := preload("res://addons/godot_rl/editor/ui/chart/color_scale.gd")
const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const ChartTooltip := preload("res://addons/godot_rl/editor/ui/chart/chart_tooltip.gd")
const RLChartHoverRow := preload("res://addons/godot_rl/editor/ui/chart/chart_hover_row.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## Sizes in text lines.
const ROW_LINES := 1.5
const MOST_GRID_LINES := 28.0
const WIDEST_CELL_LINES := 7.0
const COLUMN_LABEL_LINES := 7.0
const LEGEND_LINES := 1.5
const LEGEND_WIDTH_LINES := 10.0
const GAP_LINES := 0.4
const LEAST_WIDTH_LINES := 8.0
## The most of the width the row labels take.
const ROW_LABEL_SHARE := 0.35
## The picture of the cells is never larger; more cells than this show every so many.
const MOST_PIXELS := 4096
## Values are written in the cells of a grid of at most this many.
const MOST_WRITTEN := 600
const EMPTY := "no value"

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


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST


## Either list of labels may be empty: the cells are then counted from the values.
func show_values(rows: PackedStringArray, columns: PackedStringArray, values: PackedFloat32Array, kind: RLColorScale.RLKind) -> void:
	_rows = rows
	_columns = columns
	_values = values
	_kind = kind
	_column_count = columns.size() if not columns.is_empty() else ceili(float(values.size()) / maxi(rows.size(), 1))
	_row_count = rows.size() if not rows.is_empty() else ceili(float(values.size()) / maxi(_column_count, 1))
	_range = RLColorScale.range_of(values, kind)
	_measure()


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
	return "%s · %s" % [row_label(_hovered.y), column_label(_hovered.x)]


func hover_value() -> String:
	var value := value_at(_hovered.y, _hovered.x)
	return EMPTY if is_nan(value) else NumberText.short(value)


func row_label(row: int) -> String:
	return _rows[row] if row < _rows.size() else str(row)


func column_label(column: int) -> String:
	return _columns[column] if column < _columns.size() else str(column)


## Where the cells are.
func grid_rect() -> Rect2:
	var line := RLTheme.line_height(self)
	var left := minf(_row_label_width, size.x * ROW_LABEL_SHARE)
	if left > 0.0:
		left += line * GAP_LINES
	var width := minf(maxf(size.x - left, 0.0), _column_count * line * WIDEST_CELL_LINES)
	return Rect2(left, _column_label_height(width), width, _grid_height())


func _get_minimum_size() -> Vector2:
	var line := RLTheme.line_height(self)
	return Vector2(line * LEAST_WIDTH_LINES, grid_rect().end.y + line * (GAP_LINES + LEGEND_LINES))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_measure()
	elif what == NOTIFICATION_RESIZED:
		update_minimum_size()
		queue_redraw()
	elif what == NOTIFICATION_MOUSE_EXIT:
		_hover(Vector2i(-1, -1))


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		_hover(cell_at(event.position))


func _hover(cell: Vector2i) -> void:
	if cell != _hovered:
		_hovered = cell
		queue_redraw()


func _measure() -> void:
	_picture_is_old = true
	_hovered = Vector2i(-1, -1)
	_colors = RLColorScale.colors(self, _kind)
	_row_label_width = ChartText.widest(self, _rows)
	_column_label_width = ChartText.widest(self, _columns)
	_cell_text_width = 0.0
	if _values.size() <= MOST_WRITTEN:
		for value in _values:
			_cell_text_width = maxf(_cell_text_width, ChartText.width(self, NumberText.short(value)) if not is_nan(value) else 0.0)
	update_minimum_size()
	queue_redraw()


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
	_draw_legend(grid)
	if _hovered.x >= 0:
		_draw_hovered(grid)


## One pixel a cell, up to MOST_PIXELS a side.
func _paint() -> void:
	_picture_is_old = false
	var pixels := Vector2i(mini(_column_count, MOST_PIXELS), mini(_row_count, MOST_PIXELS))
	var steps := PackedInt32Array()
	for color in _colors:
		steps.append(color.to_abgr32())
	var picture := PackedInt32Array()
	picture.resize(pixels.x * pixels.y)
	for y in pixels.y:
		@warning_ignore("integer_division")
		var row := y * _row_count / pixels.y
		for x in pixels.x:
			@warning_ignore("integer_division")
			var value := value_at(row, x * _column_count / pixels.x)
			picture[y * pixels.x + x] = 0 if is_nan(value) else steps[RLColorScale.step_of(value, _range)]
	_picture = ImageTexture.create_from_image(
			Image.create_from_data(pixels.x, pixels.y, false, Image.FORMAT_RGBA8, picture.to_byte_array()))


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


func _draw_legend(grid: Rect2) -> void:
	var line := RLTheme.line_height(self)
	var top := grid.end.y + line * GAP_LINES * 2.0
	var low := NumberText.short(_range.x)
	var high := NumberText.short(_range.y)
	var gap := line * GAP_LINES
	var left := grid.position.x + ChartText.width(self, low) + gap
	var width := minf(line * LEGEND_WIDTH_LINES, size.x - left - gap - ChartText.width(self, high))
	if width < line:
		return
	ChartText.draw(self, Vector2(grid.position.x, top), low, RLTheme.dim_text(self))
	for i in _colors.size():
		draw_rect(Rect2(left + width * i / _colors.size(), top + line * 0.2, width / _colors.size() + 1.0, line * 0.6), _colors[i])
	ChartText.draw(self, Vector2(left + width + gap, top), high, RLTheme.dim_text(self))


func _draw_hovered(grid: Rect2) -> void:
	var cell := grid.size / Vector2(_column_count, _row_count)
	var box := Rect2(grid.position + cell * Vector2(_hovered), cell)
	draw_rect(box, RLTheme.text(self), false, 1.0)
	var swatch := color_at(_hovered.y, _hovered.x)
	ChartTooltip.draw(self, Vector2(box.end.x, box.position.y), hover_title(), [RLChartHoverRow.of(swatch, hover_value())] as Array[RLChartHoverRow])
