@tool
class_name RLGridSensor2D
extends RLSensor2D
## Shows the agent a square grid of cells around it as a small picture: which cells hold a wall, a coin, an enemy. Put
## the things to tell apart in groups and list them in [member detect_groups]; each group is a channel of its own.
##
## It writes one image, `cells`, with a 1 in every cell a collision shape of that group reaches into, and 0 elsewhere. The
## sensor is at the centre, its forward direction (+X) is up in the picture, and the body it sits under is left out.
## [RLConvNetwork] is the network for it.

const RLGridCells := preload("res://addons/godot_rl/runtime/sensors/grid_cells.gd")
const GridColors := preload("res://addons/godot_rl/runtime/sensors/grid_colors.gd")
const MovedBodies := preload("res://addons/godot_rl/runtime/sensors/moved_bodies.gd")
const ObjectSearch := preload("res://addons/godot_rl/runtime/sensors/object_search.gd")
const SensorAxes2D := preload("res://addons/godot_rl/runtime/sensors/sensor_axes_2d.gd")
const ShapeOutline2D := preload("res://addons/godot_rl/runtime/sensors/shape_outline_2d.gd")

## How wide and high each cell is, in pixels. A tile of the same size as the cell fits one cell when they line up.
@export_range(0.1, 1000.0, 0.1, "or_greater") var cell_size := 32.0:
	set(value):
		cell_size = maxf(value, 0.001)
		queue_redraw()
## How many cells the grid has: columns (across) and rows (from front to back).
@export var grid_size := Vector2i(20, 20):
	set(value):
		grid_size = value.max(Vector2i.ONE)
		queue_redraw()
## Node groups to tell apart, such as wall and enemy. Each is one channel: whether a body or area that is itself in that
## group is in the cell. Empty: one channel for everything on the collision mask.
@export var detect_groups: Array[StringName] = []
## The physics layers the grid sees.
@export_flags_2d_physics var collision_mask := 1
## Whether the grid sees areas. Turn it on to see an Area2D such as a pickup.
@export var collide_with_areas := false
## Whether the grid sees physics bodies, such as walls, characters and tiles.
@export var collide_with_bodies := true
## On: the grid turns with the agent, so up in the picture is where the sensor faces. Off: the grid keeps the world's
## directions, so up in the picture is always the world's +X.
@export var rotates_with_agent := true:
	set(value):
		rotates_with_agent = value
		queue_redraw()
## Draw the grid: in the editor, and while the game runs (cells with something in them are filled, one color per group).
@export var debug_draw := false:
	set(value):
		debug_draw = value
		set_notify_transform(value)
		queue_redraw()

var _grid := RLGridCells.new()
var _search := ObjectSearch.new()
var _area := RectangleShape2D.new()
var _query := PhysicsShapeQueryParameters2D.new()
var _prepared := false
## Where it last looked from: the drawing stays there until the next look, so the filled cells lie over what was in them.
var _looked_from := Transform2D()
var _has_looked := false


func _notification(what: int) -> void:
	match what:
		NOTIFICATION_ENTER_TREE:
			_query.shape = _area
			_query.exclude = _own_bodies()
			if not Engine.is_editor_hint():
				MovedBodies.watch(get_tree())
		NOTIFICATION_EXIT_TREE:
			if not Engine.is_editor_hint():
				MovedBodies.unwatch(get_tree())
		NOTIFICATION_TRANSFORM_CHANGED:
			queue_redraw()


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
		queue_redraw()


## The key _write() writes for the grid size and groups set now (RLObservationDeclaration).
func _declare(declaration: RLObservationDeclaration) -> void:
	declaration.add(RLGridCells.key_for(grid_size, detect_groups))


func _look() -> void:
	var cells_to_world := _cells_to_world()
	var world_to_cells := cells_to_world.affine_inverse()
	_looked_from = cells_to_world
	_has_looked = true
	_area.size = Vector2(grid_size) * cell_size + 2.0 * MovedBodies.by_hand_2d.reach * Vector2.ONE
	_query.transform = Transform2D(cells_to_world.x.angle(), global_position)
	_query.collision_mask = collision_mask
	_query.collide_with_areas = collide_with_areas
	_query.collide_with_bodies = collide_with_bodies
	_cover_found(_search.find(get_world_2d().direct_space_state, _query, self), world_to_cells)
	if collide_with_bodies:
		_cover_jumped(world_to_cells)


func _cover_found(objects: Array[Dictionary], world_to_cells: Transform2D) -> void:
	var body := RID()
	var channels := PackedInt32Array()
	var body_to_cells := Transform2D()
	for found in objects:
		var collider: Object = found["collider"]
		if found["rid"] != body:
			body = found["rid"]
			channels = _grid.channels_of(collider, self)
			if not channels.is_empty():
				body_to_cells = world_to_cells * _place_of(body, collider)
		if channels.is_empty():
			continue
		var index: int = found["shape"]
		if collider is Area2D:
			ShapeOutline2D.cover(_grid, grid_size, PhysicsServer2D.area_get_shape(body, index),
					body_to_cells * PhysicsServer2D.area_get_shape_transform(body, index), channels)
		else:
			ShapeOutline2D.cover(_grid, grid_size, PhysicsServer2D.body_get_shape(body, index),
					body_to_cells * PhysicsServer2D.body_get_shape_transform(body, index), channels)


## The bodies the first search does not find where they are now.
func _cover_jumped(world_to_cells: Transform2D) -> void:
	var space := MovedBodies.by_hand_2d.jumped_in(get_world_2d().space)
	if space != null:
		_cover_found(_search.find(space, _query, self).filter(_is_no_own_body), world_to_cells)


func _is_no_own_body(found: Dictionary) -> bool:
	return not _query.exclude.has(found["collider"].get_rid())


## The node of a moved character knows its place before the physics server does (hand_moved_bodies.gd). A TileMapLayer has many
## bodies, each with a place of its own that only the physics server knows.
static func _place_of(body: RID, collider: Object) -> Transform2D:
	if collider is CollisionObject2D:
		return collider.global_transform
	return PhysicsServer2D.body_get_state(body, PhysicsServer2D.BODY_STATE_TRANSFORM)


## Takes a point in cells (x: columns from the left, y: rows from the front) to the world. A flipped sensor flips the grid;
## its scale does not change it.
func _cells_to_world() -> Transform2D:
	var axes := SensorAxes2D.of(self, rotates_with_agent)
	var column := axes.y * cell_size
	var row := -axes.x * cell_size
	return Transform2D(column, row, axes.origin - (column * grid_size.x + row * grid_size.y) / 2.0)


## What the drawing shows is where the last look was; before the first one, and in the editor, where the grid is now.
func _drawing_to_world() -> Transform2D:
	return _looked_from if _has_looked else _cells_to_world()


## The physics body this sensor sits under, which its picture leaves out.
func _own_bodies() -> Array[RID]:
	var cursor := get_parent()
	while cursor != null:
		if cursor is CollisionObject2D:
			return [cursor.get_rid()]
		cursor = cursor.get_parent()
	return []


func _draw() -> void:
	if not debug_draw:
		return
	_grid.configure(grid_size, detect_groups)
	draw_set_transform_matrix(global_transform.affine_inverse() * _drawing_to_world())
	var channel_count := RLGridCells.channel_count_of(detect_groups)
	for row in grid_size.y:
		for column in grid_size.x:
			for channel in channel_count:
				if _grid.is_covered(column, row, channel):
					draw_rect(Rect2(column, row, 1.0, 1.0), GridColors.of_channel(channel, channel_count))
	for column in grid_size.x + 1:
		draw_line(Vector2(column, 0.0), Vector2(column, grid_size.y), GridColors.LINES)
	for row in grid_size.y + 1:
		draw_line(Vector2(0.0, row), Vector2(grid_size.x, row), GridColors.FRONT if row == 0 else GridColors.LINES)
