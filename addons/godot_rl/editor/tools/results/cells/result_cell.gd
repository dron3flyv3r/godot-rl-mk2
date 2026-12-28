@tool
extends RefCounted
## Turns a cell of a Table result into what the table shows: a plain value as it is, and the others as the cell for them. Preloaded, no
## class_name.

const TableResult := preload("res://addons/godot_rl/editor/tools/results/table_result.gd")
const ResultTree := preload("res://addons/godot_rl/editor/tools/results/result_tree.gd")
const ToneCell := preload("res://addons/godot_rl/editor/tools/results/cells/tone_cell.gd")
const HistogramCell := preload("res://addons/godot_rl/editor/tools/results/cells/histogram_cell.gd")


static func of(cell: Variant) -> Variant:
	if not cell is Dictionary:
		return cell
	if cell.has(ResultTree.RLKeys.KIND):
		return HistogramCell.new(cell)
	return ToneCell.new(cell[TableResult.RLKeys.VALUE], cell[TableResult.RLKeys.TONE], cell[TableResult.RLKeys.FORMAT])


static func exported(cell: Variant) -> Variant:
	return cell.exported() if cell is Object else cell
