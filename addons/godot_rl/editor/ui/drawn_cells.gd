@tool
extends Control
## Draws the cells of a DataTable that draw themselves, above the table: a Tree paints the mark of a picked row over what a cell draws on
## it. The Tree says where each cell is while it draws. Preloaded, no class_name.

const RLTableCell := preload("res://addons/godot_rl/editor/ui/table_cell.gd")

## The cells on screen and where they are.
var _cells: Array[RLTableCell] = []
var _areas: Array[Rect2] = []
var _next_cells: Array[RLTableCell] = []
var _next_areas: Array[Rect2] = []


func _init(tree: Tree) -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	clip_contents = true
	set_anchors_preset(Control.PRESET_FULL_RECT)
	tree.draw.connect(_on_tree_drawn)
	tree.add_child(self, false, Node.INTERNAL_MODE_BACK)


## For the Tree, once for each cell while it draws.
func place(cell: RLTableCell, area: Rect2) -> void:
	_next_cells.append(cell)
	_next_areas.append(area)


func areas() -> Array[Rect2]:
	return _areas


func _on_tree_drawn() -> void:
	_cells = _next_cells
	_areas = _next_areas
	_next_cells = []
	_next_areas = []
	queue_redraw()


func _draw() -> void:
	for i in _cells.size():
		_cells[i].draw(self, _areas[i])
