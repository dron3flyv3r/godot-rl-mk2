@tool
class_name RLGridSensor3D
extends RLSensor3D
## Shows the agent a flat square grid of cells around it as a small picture, seen from above: which cells hold a wall, a
## coin, an enemy. Put the things to tell apart in groups and list them in [member detect_groups]; each group is a
## channel of its own.
##
## It writes one image, `cells`, with a 1 in every cell a collision shape of that group reaches into, and 0 elsewhere. The
## grid lies on the sensor's XZ plane with the sensor at the centre, its forward direction (-Z) is up in the picture, and
## the body it sits under is left out. [RLConvNetwork] is the network for it.

const EngineCover3D := preload("res://addons/godot_rl/runtime/sensors/engine_cover_3d.gd")
const RLGridCells := preload("res://addons/godot_rl/runtime/sensors/grid_cells.gd")
const GridDrawing3D := preload("res://addons/godot_rl/runtime/sensors/grid_drawing_3d.gd")
const MovedBodies := preload("res://addons/godot_rl/runtime/sensors/moved_bodies.gd")
const ObjectSearch := preload("res://addons/godot_rl/runtime/sensors/object_search.gd")
const ShapeOutline3D := preload("res://addons/godot_rl/runtime/sensors/shape_outline_3d.gd")

## How wide and deep each cell is, in meters.
@export_range(0.01, 100.0, 0.01, "or_greater") var cell_size := 1.0:
	set(value):
		cell_size = maxf(value, 0.001)
		_queue_preview()
## How high the cells are, half above and half below the sensor. Only what is between counts, so keep the floor out of it.
@export_range(0.01, 100.0, 0.01, "or_greater") var cell_height := 1.0:
	set(value):
		cell_height = maxf(value, 0.001)
## How many cells the grid has: columns (across) and rows (from front to back).
@export var grid_size := Vector2i(20, 20):
	set(value):
		grid_size = value.max(Vector2i.ONE)
		_queue_preview()
## Node groups to tell apart, such as wall and enemy. Each is one channel: whether a body or area that is itself in that
## group is in the cell. Empty: one channel for everything on the collision mask.
@export var detect_groups: Array[StringName] = []
## The physics layers the grid sees.
@export_flags_3d_physics var collision_mask := 1
## Whether the grid sees areas. Turn it on to see an Area3D such as a pickup.
@export var collide_with_areas := false
## Whether the grid sees physics bodies, such as walls, characters and a GridMap. A SoftBody3D is never seen.
@export var collide_with_bodies := true
## On: the grid turns and tilts with the agent, so up in the picture is where the sensor faces. Off: the grid keeps the
## world's directions, so up in the picture is always the world's -Z.
@export var rotates_with_agent := true:
	set(value):
		rotates_with_agent = value
		_queue_preview()
## Draw the grid: in the editor, and while the game runs (cells with something in them are filled, one color per group).
@export var debug_draw := false:
	set(value):
		debug_draw = value
		set_notify_transform(value)
		_queue_preview()

var _grid := RLGridCells.new()
var _search := ObjectSearch.new()
var _outline := ShapeOutline3D.new(_grid)
var _engine_cover := EngineCover3D.new(_grid)
var _drawing := GridDrawing3D.new()
var _area := BoxShape3D.new()
var _query := PhysicsShapeQueryParameters3D.new()
var _prepared := false
## Where it last looked from: the drawing stays there until the next look, so the filled cells lie over what was in them.
var _looked_from := Transform3D()
var _has_looked := false


func _notification(what: int) -> void:
	match what:
		NOTIFICATION_ENTER_TREE:
			_query.shape = _area
			_query.exclude = _own_bodies()
			_queue_preview()
			if not Engine.is_editor_hint():
				MovedBodies.watch(get_tree())
		NOTIFICATION_EXIT_TREE:
			if not Engine.is_editor_hint():
				MovedBodies.unwatch(get_tree())
		NOTIFICATION_TRANSFORM_CHANGED:
			_drawing.place(_drawing_to_world())


func _prepare() -> void:
	MovedBodies.settle()
	_prepared = true


func _write(obs: RLObservationWriter) -> void:
	if not _prepared:
		MovedBodies.settle()
	_prepared = false
	_grid.configure(grid_size, detect_groups)
	_grid.begin()
	_look()
	MovedBodies.observed()
	_grid.write(obs)
	if debug_draw:
		_draw_grid()


## The key _write() writes for the grid size and groups set now (RLObservationDeclaration).
func _declare(declaration: RLObservationDeclaration) -> void:
	declaration.add(RLGridCells.key_for(grid_size, detect_groups))


func _look() -> void:
	var grid_to_world := _grid_to_world()
	var world_to_grid := grid_to_world.affine_inverse()
	_looked_from = _cells_to_world()
	_has_looked = true
	_outline.configure(grid_size, cell_size, cell_height)
	_engine_cover.begin()
	_area.size = Vector3(grid_size.x * cell_size, cell_height, grid_size.y * cell_size) + 2.0 * MovedBodies.REACH * Vector3.ONE
	_query.transform = grid_to_world
	_query.collision_mask = collision_mask
	_query.collide_with_areas = collide_with_areas
	_query.collide_with_bodies = collide_with_bodies
	_cover_found(_search.find(get_world_3d().direct_space_state, _query, self), world_to_grid)
	if collide_with_bodies:
		_cover_jumped(world_to_grid)
	_engine_cover.cover(grid_to_world, grid_size, cell_size, cell_height, self)


func _cover_found(objects: Array[Dictionary], world_to_grid: Transform3D) -> void:
	var body := RID()
	var place := Transform3D()
	var channels := PackedInt32Array()
	for found in objects:
		var collider: Object = found["collider"]
		if collider is SoftBody3D:
			continue
		if found["rid"] != body:
			body = found["rid"]
			channels = _grid.channels_of(collider)
			if not channels.is_empty():
				place = _place_of(body, collider)
		if not channels.is_empty():
			_cover_shape(collider, body, found["shape"], place, world_to_grid, channels)


## A body the search cannot find where it is now is placed from its node, without a search.
func _cover_jumped(world_to_grid: Transform3D) -> void:
	for body in MovedBodies.jumped():
		var rid := body.get_rid()
		if body.collision_layer & collision_mask == 0 or _query.exclude.has(rid) \
				or PhysicsServer3D.body_get_space(rid) != get_world_3d().space:
			continue
		var channels := _grid.channels_of(body)
		if channels.is_empty():
			continue
		for index in PhysicsServer3D.body_get_shape_count(rid):
			if not body.is_shape_owner_disabled(body.shape_find_owner(index)):
				_cover_shape(body, rid, index, body.global_transform, world_to_grid, channels)


func _cover_shape(collider: Object, body: RID, index: int, place: Transform3D, world_to_grid: Transform3D, channels: PackedInt32Array) -> void:
	var is_area := collider is Area3D
	var shape := PhysicsServer3D.area_get_shape(body, index) if is_area else PhysicsServer3D.body_get_shape(body, index)
	var shape_place := PhysicsServer3D.area_get_shape_transform(body, index) if is_area \
			else PhysicsServer3D.body_get_shape_transform(body, index)
	if not _outline.cover(shape, world_to_grid * place * shape_place, channels):
		_engine_cover.add(body, index, shape, shape_place, place, channels)


## The node of a moved character knows its place before the physics server does (MovedBodies). A GridMap has many bodies, each
## with a place only the server knows.
static func _place_of(body: RID, collider: Object) -> Transform3D:
	if collider is CollisionObject3D:
		return collider.global_transform
	return PhysicsServer3D.body_get_state(body, PhysicsServer3D.BODY_STATE_TRANSFORM)


## Takes a point of the grid (meters from its centre, X to the right, Z to the back) to the world. The sensor's scale does not
## change it.
func _grid_to_world() -> Transform3D:
	return Transform3D(global_basis.orthonormalized() if rotates_with_agent else Basis.IDENTITY, global_position)


## Takes a point in cells (x: columns from the left, z: rows from the front) to the world.
func _cells_to_world() -> Transform3D:
	var corner := Vector3(grid_size.x, 0.0, grid_size.y) * -cell_size / 2.0
	return _grid_to_world() * Transform3D(Basis.from_scale(Vector3(cell_size, 1.0, cell_size)), corner)


## What the drawing shows is where the last look was; before the first one, and in the editor, where the grid is now.
func _drawing_to_world() -> Transform3D:
	return _looked_from if _has_looked else _cells_to_world()


## The physics body this sensor sits under, which its picture leaves out.
func _own_bodies() -> Array[RID]:
	var cursor := get_parent()
	while cursor != null:
		if cursor is CollisionObject3D:
			return [cursor.get_rid()]
		cursor = cursor.get_parent()
	return []


func _queue_preview() -> void:
	if not is_inside_tree():
		return
	if not debug_draw:
		_drawing.clear()
	else:
		_draw_grid.call_deferred()


func _draw_grid() -> void:
	if not debug_draw or not is_inside_tree():
		return
	_grid.configure(grid_size, detect_groups)
	_drawing.draw(self, _grid, grid_size, RLGridCells.channel_count_of(detect_groups))
	_drawing.place(_drawing_to_world())
