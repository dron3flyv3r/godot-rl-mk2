@tool
extends Container
## Lays its visible children out in equal columns, as many as fit at min_column_em font sizes each (or a child's own
## minimum width, when that is wider), at most max_columns (0: no limit) and never more than it has children, in reading
## order; each row is as tall as its tallest child and a child fills its cell. Narrow, it is one column. CSS grid's
## repeat(auto-fit, minmax(min, 1fr)) as a Godot container. It asks for one column's width and for the height its rows
## take at the width it has. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## How wide each child is beside the others while all stand in one row; a child without one is as wide as 1. Empty: all alike.
var shares := PackedFloat32Array():
	set(value):
		shares = value
		_relayout()
## The narrowest each child gets in one row, in font sizes, where it is another than min_column_em.
var narrowest_em := PackedFloat32Array():
	set(value):
		narrowest_em = value
		_relayout()
## Between two columns, in font sizes; 0 for the theme's.
var gap_em := 0.0:
	set(value):
		gap_em = value
		_relayout()
## The narrowest a column gets, in font sizes.
var min_column_em := 16.0:
	set(value):
		min_column_em = value
		_relayout()
## The most columns; 0 for as many as fit.
var max_columns := 0:
	set(value):
		max_columns = value
		_relayout()


## How many columns it lays its children out in at `width`.
func columns_at(width: float) -> int:
	var shown := _shown()
	if shown.is_empty():
		return 1
	if not _one_row(shown, width).is_empty():
		return shown.size()
	var gap := _h_gap()
	var count := mini(maxi(1, floori((width + gap) / (_column_width(shown) + gap))), shown.size())
	return mini(count, max_columns) if max_columns > 0 else count


## How many columns it lays its children out in now.
func columns() -> int:
	return columns_at(size.x)


func _get_minimum_size() -> Vector2:
	var shown := _shown()
	if shown.is_empty():
		return Vector2.ZERO
	var count := columns_at(size.x)
	var height := 0.0
	for row in _rows(shown, count):
		height += _row_height(row)
	return Vector2(_column_width(shown), height + _v_gap() * (ceili(float(shown.size()) / count) - 1))


func _notification(what: int) -> void:
	match what:
		NOTIFICATION_SORT_CHILDREN:
			_sort()
		NOTIFICATION_RESIZED, NOTIFICATION_THEME_CHANGED:
			update_minimum_size()


func _sort() -> void:
	var shown := _shown()
	if shown.is_empty():
		return
	var count := columns_at(size.x)
	var gap := _h_gap()
	var widths := _one_row(shown, size.x)
	if widths.is_empty():
		widths.resize(count)
		widths.fill((size.x - gap * (count - 1)) / count)
	var y := 0.0
	for row in _rows(shown, count):
		var height := _row_height(row)
		var x := 0.0
		for i in row.size():
			fit_child_in_rect(row[i], Rect2(x, y, widths[i], height))
			x += widths[i] + gap
		y += height + _v_gap()


## The width of each child when all of them, of different widths, fit beside each other; else empty.
func _one_row(shown: Array[Control], width: float) -> PackedFloat32Array:
	var widths := PackedFloat32Array()
	if shares.is_empty() and narrowest_em.is_empty() or (max_columns > 0 and shown.size() > max_columns):
		return widths
	var total := 0.0
	for i in shown.size():
		total += _share(i)
	for i in shown.size():
		widths.append((width - _h_gap() * (shown.size() - 1)) * _share(i) / total)
		var narrowest := narrowest_em[i] if i < narrowest_em.size() else min_column_em
		if widths[i] < maxf(RLTheme.font_size(self) * narrowest, shown[i].get_combined_minimum_size().x):
			return PackedFloat32Array()
	return widths


func _share(index: int) -> float:
	return shares[index] if index < shares.size() and shares[index] > 0.0 else 1.0


func _shown() -> Array[Control]:
	var shown: Array[Control] = []
	for child in get_children():
		var control := child as Control
		if control != null and control.visible and not control.top_level:
			shown.append(control)
	return shown


func _rows(shown: Array[Control], count: int) -> Array[Array]:
	var rows: Array[Array] = []
	for start in range(0, shown.size(), count):
		rows.append(shown.slice(start, start + count))
	return rows


func _row_height(row: Array) -> float:
	var height := 0.0
	for control: Control in row:
		height = maxf(height, control.get_combined_minimum_size().y)
	return height


func _column_width(shown: Array[Control]) -> float:
	var width := RLTheme.font_size(self) * min_column_em
	for control in shown:
		width = maxf(width, control.get_combined_minimum_size().x)
	return width


func _h_gap() -> float:
	return RLTheme.font_size(self) * gap_em if gap_em > 0.0 else float(get_theme_constant(&"h_separation", &"GridContainer"))


func _v_gap() -> float:
	return get_theme_constant(&"v_separation", &"GridContainer")


func _relayout() -> void:
	update_minimum_size()
	queue_sort()
