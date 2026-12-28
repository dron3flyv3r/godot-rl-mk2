@tool
extends RefCounted
## The order of a table's rows by one column: numbers by size, then texts as people count them ("layer 2" before "layer
## 10"), and cells without a value (NaN, an empty text) last in both directions. Rows that are equal keep the order they were
## given in. Preloaded, no class_name.

const RLTableCell := preload("res://addons/godot_rl/editor/ui/table_cell.gd")


## The indices of `rows` from top to bottom; as given for the column -1.
static func of(rows: Array, column: int, descending: bool) -> PackedInt32Array:
	if column < 0:
		return PackedInt32Array(range(rows.size()))
	var numbers := []
	var texts := []
	var empty := PackedInt32Array()
	for i in rows.size():
		var cell: Variant = RLTableCell.value_of(rows[i][column])
		if is_empty(cell):
			empty.append(i)
		elif cell is String:
			texts.append([cell, i])
		else:
			numbers.append([-float(cell) if descending else float(cell), i])
	numbers.sort()
	texts.sort_custom(_later_text if descending else _earlier_text)
	var order := PackedInt32Array()
	for group: Array in ([texts, numbers] if descending else [numbers, texts]):
		for entry: Array in group:
			order.append(entry[1])
	return order + empty


## Whether a column holds numbers: some, and nothing else but empty cells.
static func is_numeric(rows: Array, column: int) -> bool:
	var found := false
	for row: Array in rows:
		var cell: Variant = RLTableCell.value_of(row[column])
		if cell is int or cell is float:
			found = true
		elif not is_empty(cell):
			return false
	return found


static func is_empty(cell: Variant) -> bool:
	return is_nan(cell) if cell is float else (cell is String and cell.is_empty())


static func _earlier_text(a: Array, b: Array) -> bool:
	var compared: int = a[0].naturalnocasecmp_to(b[0])
	return compared < 0 or (compared == 0 and a[1] < b[1])


static func _later_text(a: Array, b: Array) -> bool:
	var compared: int = a[0].naturalnocasecmp_to(b[0])
	return compared > 0 or (compared == 0 and a[1] < b[1])
