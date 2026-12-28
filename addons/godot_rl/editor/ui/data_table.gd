@tool
extends HBoxContainer
## A table of values for any number of rows: numbers right-aligned, a click on a title sorts by it (up, down, then the given
## order again), and rows that can be clicked say which one was, by its place in the given order. It is the editor's own Tree
## holding only the rows in view, so thousands of rows cost no more than a screenful. Preloaded, no class_name.

const CellOrder := preload("res://addons/godot_rl/editor/ui/cell_order.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLTableCell := preload("res://addons/godot_rl/editor/ui/table_cell.gd")
const RLDrawnCells := preload("res://addons/godot_rl/editor/ui/drawn_cells.gd")

## A row was clicked, or chosen with the keyboard: its index in the rows as they were given.
signal row_picked(row: int)

## The most rows the table asks room for; it takes more when it gets it.
const MOST_ROWS_ASKED := 14
const ROWS_A_WHEEL_STEP := 3
const ASCENDING := " ▲"
const DESCENDING := " ▼"
const YES := "Yes"
const NO := "No"
## What a column of fractions keeps room for in a table of more than MOST_MEASURED rows, where writing each number just to measure it
## takes too long.
const WIDEST_FRACTION := "-0.0001234"
const MOST_MEASURED := 200
## The room beside a cell's text, in text lines.
const PADDING_LINES := 0.8
## The narrowest a column of text gets, and the widest it asks for, in text lines.
const WIDEST_TEXT_LINES := 14.0
const NARROW_TEXT_LINES := 5.0
## The width a column asks for whose cells draw themselves.
const DRAWN_LINES := 10.0

var _titles := PackedStringArray()
var _rows := []
var _clickable := false
var _numeric: Array[bool] = []
## The width each column asked for so far: a followed table's columns do not jump when a number gets shorter.
var _widths := PackedFloat32Array()
var _sorted_by := -1
var _descending := false
var _order := PackedInt32Array()
## The given index of the picked row, -1 for none.
var _picked := -1
var _grid := Tree.new()
var _drawn := RLDrawnCells.new(_grid)
## Gives the grid its size and nothing back: a Tree that does not scroll asks for the height of its items, which are made
## to fit the height.
var _frame := Control.new()
var _bar := VScrollBar.new()
## The least width of all columns together.
var _least_width := 0
var _items: Array[TreeItem] = []


func _init() -> void:
	_grid.hide_root = true
	_grid.column_titles_visible = true
	_grid.select_mode = Tree.SELECT_ROW
	_grid.scroll_vertical_enabled = false
	_grid.set_anchors_preset(Control.PRESET_FULL_RECT)
	_grid.column_title_clicked.connect(_on_title_clicked)
	_grid.item_mouse_selected.connect(_on_item_clicked)
	_grid.gui_input.connect(_on_grid_input)
	_grid.theme_changed.connect(_fit, CONNECT_DEFERRED)
	_grid.create_item()
	_frame.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_frame.clip_contents = true
	_frame.resized.connect(_fit)
	_frame.add_child(_grid)
	add_child(_frame)
	_bar.step = 1.0
	_bar.value_changed.connect(func(_value: float) -> void: _fill())
	add_child(_bar)


## Shows `rows` (each an Array of a String, bool, int, float or RLTableCell for every title). The same titles as before keep the
## sorting, the place scrolled to and the picked row.
func show_rows(titles: PackedStringArray, rows: Array, clickable: bool) -> void:
	var is_new := titles != _titles
	_titles = titles
	_rows = rows
	_clickable = clickable
	_grid.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND if clickable else Control.CURSOR_ARROW
	_numeric.clear()
	for column in titles.size():
		_numeric.append(CellOrder.is_numeric(rows, column))
	if is_new:
		_sorted_by = -1
		_descending = false
		_picked = -1
		_bar.set_value_no_signal(0.0)
		_grid.columns = maxi(titles.size(), 1)
		_forget_widths()
	if _picked >= rows.size():
		_picked = -1
	_sort()
	_style_columns()
	_fit()


## Sorts by a column; -1 for the order the rows were given in.
func sort_by(column: int, descending := false) -> void:
	_sorted_by = column
	_descending = descending
	_sort()
	_show_titles()
	_fill()


func sorted_by() -> int:
	return _sorted_by


func is_descending() -> bool:
	return _descending


## The given indices of the rows, from top to bottom.
func order() -> PackedInt32Array:
	return _order


func picked() -> int:
	return _picked


## Marks a row, by its given index, without a word; -1 for none.
func mark_row(row: int) -> void:
	_picked = row
	_fill()


## The first row in view, counted from the top of the sorted table.
func first_in_view() -> int:
	return int(_bar.value)


func scroll_to(row: int) -> void:
	_bar.value = row


## The Tree the rows in view are in.
func grid() -> Tree:
	return _grid


## What draws the cells that are no text.
func drawn_cells() -> RLDrawnCells:
	return _drawn


static func text_of(cell: Variant) -> String:
	if cell is Object:
		return "" if cell.is_drawn() else cell.text()
	if cell is int:
		return RunText.count(cell)
	if cell is float:
		return NumberText.short(cell)
	if cell is bool:
		return YES if cell else NO
	return str(cell)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_forget_widths()
		_style_columns()
		_fit()


func _on_title_clicked(column: int, button: int) -> void:
	if button != MOUSE_BUTTON_LEFT:
		return
	if column != _sorted_by:
		sort_by(column)
	elif not _descending:
		sort_by(column, true)
	else:
		sort_by(-1)


func _on_item_clicked(_at: Vector2, button: int) -> void:
	var item := _grid.get_selected()
	if button == MOUSE_BUTTON_LEFT and item != null and _clickable:
		_pick(first_in_view() + item.get_index())


## Picks the row at a place in the sorted table and says so.
func _pick(place: int) -> void:
	_picked = _order[place]
	_fill()
	row_picked.emit(_picked)


func _on_grid_input(event: InputEvent) -> void:
	var before := _bar.value
	if event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP:
			_bar.value -= ROWS_A_WHEEL_STEP
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_bar.value += ROWS_A_WHEEL_STEP
	elif event is InputEventPanGesture:
		_bar.value += event.delta.y
	elif event is InputEventKey and event.pressed and _move_with(event):
		_grid.accept_event()
	if _bar.value != before:
		_grid.accept_event()


## Moves the picked row, or the view of a table that cannot be clicked, with the arrow, page, home and end keys.
func _move_with(event: InputEventKey) -> bool:
	var page := maxi(int(_bar.page), 1)
	var moves := {&"ui_up": -1, &"ui_down": 1, &"ui_page_up": -page, &"ui_page_down": page, &"ui_home": -_order.size(), &"ui_end": _order.size()}
	for action: StringName in moves:
		if event.is_action(action, true):
			if _order.is_empty():
				return false
			if not _clickable:
				_bar.value += moves[action]
				return true
			var place := clampi((_order.find(_picked) if _picked >= 0 else first_in_view() - 1) + moves[action], 0, _order.size() - 1)
			_bar.value = clampf(_bar.value, place - page + 1, place)
			_pick(place)
			return true
	return false


func _sort() -> void:
	_order = CellOrder.of(_rows, _sorted_by, _descending)


## The numbers' font, side and room, and the titles.
func _style_columns() -> void:
	var line := RLTheme.line_height(self)
	_least_width = 0
	for column in _titles.size():
		_widths[column] = maxf(_widths[column], _width_of(column) + line * PADDING_LINES)
		var width := _widths[column]
		_grid.set_column_expand(column, not _numeric[column] or not _numeric.has(false))
		_grid.set_column_clip_content(column, true)
		_grid.set_column_title_alignment(column, HORIZONTAL_ALIGNMENT_RIGHT if _numeric[column] else HORIZONTAL_ALIGNMENT_LEFT)
		var least := ceili(width if _numeric[column] else minf(width, line * NARROW_TEXT_LINES))
		_grid.set_column_custom_minimum_width(column, least)
		_least_width += least
		_grid.set_column_expand_ratio(column, ceili(minf(width / line, WIDEST_TEXT_LINES)))
	_show_titles()


func _forget_widths() -> void:
	_widths.clear()
	_widths.resize(_titles.size())


func _show_titles() -> void:
	for column in _titles.size():
		var mark := "" if column != _sorted_by else (DESCENDING if _descending else ASCENDING)
		_grid.set_column_title(column, _titles[column] + mark)
		_grid.set_column_title_tooltip_text(column, _titles[column])


## The width of the widest cell or the title with its mark.
func _width_of(column: int) -> float:
	var font := RLTheme.mono_font(self) if _numeric[column] else RLTheme.font(self)
	var size_ := RLTheme.font_size(self)
	var title := RLTheme.bold_font(self).get_string_size(_titles[column] + ASCENDING, HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x
	var drawn := RLTheme.line_height(self, DRAWN_LINES) if _is_drawn(column) else 0.0
	return maxf(maxf(title, drawn), font.get_string_size(_widest_text(column), HORIZONTAL_ALIGNMENT_LEFT, -1, size_).x)


func _is_drawn(column: int) -> bool:
	return _rows.any(func(row: Array) -> bool: return row[column] is Object and row[column].is_drawn())


func _widest_text(column: int) -> String:
	var widest := ""
	for row: Array in _rows:
		var cell: Variant = row[column]
		var text := WIDEST_FRACTION if cell is float and _rows.size() > MOST_MEASURED else text_of(cell)
		widest = text if text.length() > widest.length() else widest
	return widest


## As many items as rows fit, and the room asked for.
func _fit() -> void:
	var root := _grid.get_root()
	if _items.is_empty():
		_items.append(_grid.create_item(root))
	var first := _grid.get_item_area_rect(_items[0])
	if first.size.y <= 0.0:
		return
	var around := _header_height() + _grid.get_theme_stylebox(&"panel").get_minimum_size().y + _sideways_bar_height()
	var asked := around + first.size.y * mini(_rows.size(), MOST_ROWS_ASKED)
	if absf(_frame.custom_minimum_size.y - asked) > 0.5:
		_frame.custom_minimum_size.y = asked
	var whole := maxi(floori((_frame.size.y - around) / first.size.y + 0.01), 1)
	var needed := clampi(whole, 1, maxi(_rows.size(), 1))
	while _items.size() < needed:
		_items.append(_grid.create_item(root))
	while _items.size() > needed:
		_items.pop_back().free()
	_bar.max_value = _rows.size()
	_bar.page = mini(whole, _rows.size())
	_bar.visible = _rows.size() > whole
	_fill()


func _header_height() -> float:
	var style := _grid.get_theme_stylebox(&"title_button_normal")
	return style.get_minimum_size().y + _grid.get_theme_font(&"title_button_font").get_height(_grid.get_theme_font_size(&"title_button_font_size"))


## The height of the bar that scrolls columns too many for the width; 0 when they fit.
func _sideways_bar_height() -> float:
	var width := _least_width + _grid.get_theme_stylebox(&"panel").get_minimum_size().x
	if width <= _frame.size.x:
		return 0.0
	for child in _grid.get_children(true):
		if child is HScrollBar:
			return child.get_combined_minimum_size().y + _grid.get_theme_constant(&"scrollbar_v_separation")
	return 0.0


## Writes the rows in view into the items.
func _fill() -> void:
	_grid.deselect_all()
	var mono := RLTheme.mono_font(self)
	for i in _items.size():
		var place := first_in_view() + i
		var item := _items[i]
		item.visible = place < _order.size()
		if not item.visible:
			continue
		var row: Array = _rows[_order[place]]
		for column in _titles.size():
			_fill_cell(item, column, row[column])
			item.set_selectable(column, _clickable)
			item.set_text_alignment(column, HORIZONTAL_ALIGNMENT_RIGHT if _numeric[column] else HORIZONTAL_ALIGNMENT_LEFT)
			item.set_custom_font(column, mono if _numeric[column] else null)
		if _clickable and _order[place] == _picked:
			item.select(0)


func _fill_cell(item: TreeItem, column: int, cell: Variant) -> void:
	var own: RLTableCell = cell if cell is Object else null
	var mode := TreeItem.CELL_MODE_CUSTOM if own != null and own.is_drawn() else TreeItem.CELL_MODE_STRING
	if item.get_cell_mode(column) != mode:
		item.set_cell_mode(column, mode)
	item.set_custom_draw_callback(column, _draw_cell.bind(own) if mode == TreeItem.CELL_MODE_CUSTOM else Callable())
	var text := text_of(cell)
	item.set_text(column, text)
	if own != null:
		item.set_tooltip_text(column, own.tooltip())
		item.set_custom_color(column, own.color(self))
	else:
		item.set_tooltip_text(column, NumberText.exact(cell) if cell is float else text)
		item.clear_custom_color(column)


func _draw_cell(_item: TreeItem, area: Rect2, cell: RLTableCell) -> void:
	_drawn.place(cell, area)
