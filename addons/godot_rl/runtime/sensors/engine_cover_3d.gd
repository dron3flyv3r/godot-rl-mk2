@tool
extends RefCounted
## Lets the physics engine place the shapes shape_outline_3d.gd cannot: it asks for the whole grid, then for each half that
## has one of them in it, down to single cells. Empty regions cost one question, so a small object costs a handful and a
## mesh under the whole grid about two per cell. Preloaded, no class_name.

const RLGridCells := preload("res://addons/godot_rl/runtime/sensors/grid_cells.gd")
const EngineShapes3D := preload("res://addons/godot_rl/runtime/sensors/engine_shapes_3d.gd")
const ObjectSearch := preload("res://addons/godot_rl/runtime/sensors/object_search.gd")

var _grid: RLGridCells
var _search := ObjectSearch.new()
var _query := PhysicsShapeQueryParameters3D.new()
## Body in EngineShapes3D.space() -> its channels, for every shape to place.
var _shapes: Dictionary[RID, PackedInt32Array] = {}
## Block size in cells -> the box that searches it.
var _boxes: Dictionary[Vector2i, BoxShape3D] = {}
var _box_cell := Vector2.ZERO


func _init(grid: RLGridCells) -> void:
	_grid = grid


func begin() -> void:
	_shapes.clear()


## Shape `index` of `owner`, a body or area at `owner_place`.
func add(owner: RID, index: int, shape: RID, shape_place: Transform3D, owner_place: Transform3D, channels: PackedInt32Array) -> void:
	_shapes[EngineShapes3D.place(owner, index, shape, shape_place, owner_place)] = channels


## Fills the cells the added shapes cover. `to_world` takes a point of the grid (meters from its centre) to the world.
func cover(to_world: Transform3D, grid_size: Vector2i, cell_size: float, cell_height: float, asker: Node) -> void:
	if _shapes.is_empty():
		return
	var space := EngineShapes3D.space()
	if _box_cell != Vector2(cell_size, cell_height):
		_box_cell = Vector2(cell_size, cell_height)
		_boxes.clear()
	var blocks: Array[Rect2i] = [Rect2i(Vector2i.ZERO, grid_size)]
	while not blocks.is_empty():
		var block: Rect2i = blocks.pop_back()
		var middle := (Vector2(block.position) + Vector2(block.size) / 2.0 - Vector2(grid_size) / 2.0) * cell_size
		_query.shape = _box_for(block.size)
		_query.transform = to_world * Transform3D(Basis.IDENTITY, Vector3(middle.x, 0.0, middle.y))
		var is_cell := block.size == Vector2i.ONE
		for found in _search.find(space, _query, asker):
			var shape: RID = found["rid"]
			if not _shapes.has(shape):
				continue
			if is_cell:
				_grid.cover_cell(block.position.x, block.position.y, _shapes[shape])
				continue
			_add_halves(block, blocks)
			break


static func _add_halves(block: Rect2i, blocks: Array[Rect2i]) -> void:
	var first := block.size
	if first.x >= first.y:
		first.x /= 2
		blocks.append(Rect2i(block.position, first))
		blocks.append(Rect2i(block.position + Vector2i(first.x, 0), Vector2i(block.size.x - first.x, first.y)))
	else:
		first.y /= 2
		blocks.append(Rect2i(block.position, first))
		blocks.append(Rect2i(block.position + Vector2i(0, first.y), Vector2i(first.x, block.size.y - first.y)))


func _box_for(block: Vector2i) -> BoxShape3D:
	if not _boxes.has(block):
		var box := BoxShape3D.new()
		var touch := 2.0 * RLGridCells.TOUCH
		box.size = Vector3((block.x - touch) * _box_cell.x, (1.0 - touch) * _box_cell.y, (block.y - touch) * _box_cell.x)
		_boxes[block] = box
	return _boxes[block]
