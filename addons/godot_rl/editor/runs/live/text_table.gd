@tool
extends GridContainer
## A small table of text: a dim header row over rows of cells, drawn with the editor's labels. The columns named numeric are
## right-aligned in the monospace font. set_rows() adds the labels it lacks and changes only the texts and tones that
## differ, so a view may call it on every status. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")

## How a row is drawn.
enum RLTone { NORMAL, DIM, ACCENT, WARNING, ERROR }


class RLRow:
	extends RefCounted
	var cells := PackedStringArray()
	var tone := RLTone.NORMAL

	static func of(cells_: PackedStringArray, tone_ := RLTone.NORMAL) -> RLRow:
		var row := RLRow.new()
		row.cells = cells_
		row.tone = tone_
		return row


var _headers: PackedStringArray
var _numeric: Array[int]
var _shown: Array[RLRow] = []


## `numeric`: the indices of the columns that hold numbers.
func _init(headers: PackedStringArray, numeric: Array[int] = []) -> void:
	_headers = headers
	_numeric = numeric
	columns = headers.size()
	for column in headers.size():
		var label := _label(column)
		label.text = headers[column]
		add_child(label)


## Shows `rows` under the header: labels are added or removed to fit, and only a changed text or tone is written.
func set_rows(rows: Array[RLRow]) -> void:
	while get_child_count() < (rows.size() + 1) * columns:
		add_child(_label(get_child_count() % columns))
	while get_child_count() > (rows.size() + 1) * columns:
		var surplus := get_child(get_child_count() - 1)
		remove_child(surplus)
		surplus.queue_free()
	for i in rows.size():
		for column in columns:
			var label := get_child((i + 1) * columns + column) as Label
			var text := rows[i].cells[column] if column < rows[i].cells.size() else ""
			var changed_tone := i >= _shown.size() or _shown[i].tone != rows[i].tone
			if label.text != text:
				label.text = text
			if changed_tone:
				_style(label, rows[i].tone)
	_shown = rows.duplicate()


func row_count() -> int:
	return _shown.size()


## The text of one cell (row 0 is the first row under the header).
func cell(row: int, column: int) -> String:
	return (get_child((row + 1) * columns + column) as Label).text


func _label(column: int) -> Label:
	var label: Label = RLMonoLabel.new(HORIZONTAL_ALIGNMENT_RIGHT) if _numeric.has(column) else Label.new()
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL if column == _first_text_column() else Control.SIZE_FILL
	return label


func _first_text_column() -> int:
	for column in columns:
		if not _numeric.has(column):
			return column
	return 0


func _style(label: Label, tone: RLTone) -> void:
	label.remove_theme_color_override(&"font_color")
	if not is_inside_tree():
		return
	match tone:
		RLTone.DIM:
			label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		RLTone.ACCENT:
			label.add_theme_color_override(&"font_color", RLTheme.accent(self))
		RLTone.WARNING:
			label.add_theme_color_override(&"font_color", RLTheme.warning(self))
		RLTone.ERROR:
			label.add_theme_color_override(&"font_color", RLTheme.error(self))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_ENTER_TREE:
		for column in columns:
			_style(get_child(column) as Label, RLTone.DIM)
		for i in _shown.size():
			for column in columns:
				_style(get_child((i + 1) * columns + column) as Label, _shown[i].tone)
