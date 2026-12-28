@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Rows and columns that sort by a click on a title. A click on a row of a table that sets an option goes to the tool.

const TableResult := preload("res://addons/godot_rl/editor/tools/results/table_result.gd")
const ResultTree := preload("res://addons/godot_rl/editor/tools/results/result_tree.gd")
const DataTable := preload("res://addons/godot_rl/editor/ui/data_table.gd")
const ResultCell := preload("res://addons/godot_rl/editor/tools/results/cells/result_cell.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")

const NO_ROWS := "No rows."

var table := DataTable.new()

var _rows := []
var _note := NoteLabel.new()


func _init() -> void:
	table.size_flags_vertical = Control.SIZE_EXPAND_FILL
	table.row_picked.connect(_on_row_picked)
	add_child(table)
	add_child(_note)


func _show_tree() -> void:
	_rows = tree[TableResult.RLKeys.ROWS].map(func(row: Array) -> Array: return row.map(ResultCell.of))
	table.show_rows(PackedStringArray(tree[TableResult.RLKeys.TITLES]), _rows, tree.has(ResultTree.RLKeys.HELD))
	if tree.has(ResultTree.RLKeys.CHOSEN):
		_mark(tree[ResultTree.RLKeys.CHOSEN])
	_note.say(NO_ROWS if _rows.is_empty() else "")
	fill_height(_rows.size() > DataTable.MOST_ROWS_ASKED)


## In the order the rows are shown.
func csv() -> String:
	var lines := [tree[TableResult.RLKeys.TITLES]]
	for row in table.order():
		lines.append(_rows[row].map(ResultCell.exported))
	return CsvText.of(lines)


func look_like(other: VBoxContainer) -> void:
	table.sort_by(other.table.sorted_by(), other.table.is_descending())
	table.scroll_to.call_deferred(other.table.first_in_view())


## The rows the tool's option is set to now: the marked one stays when it is one of them.
func _mark(chosen: Array) -> void:
	if not chosen.has(table.picked()):
		table.mark_row(chosen[0] if not chosen.is_empty() else -1)


func _on_row_picked(row: int) -> void:
	source.pick(tree[ResultTree.RLKeys.HELD], row)
