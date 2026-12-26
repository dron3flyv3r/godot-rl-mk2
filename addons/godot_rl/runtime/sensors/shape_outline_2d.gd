@tool
extends RefCounted
## Puts one 2D collision shape, as the physics server holds it, into the cells it covers. Exact for every shape.
## Preloaded, no class_name.

const RLGridCells := preload("res://addons/godot_rl/runtime/sensors/grid_cells.gd")


## `to_cells` takes a point of the shape to cells; `grid_size` is (columns, rows).
static func cover(grid: RLGridCells, grid_size: Vector2i, shape: RID, to_cells: Transform2D, channels: PackedInt32Array) -> void:
	var data: Variant = PhysicsServer2D.shape_get_data(shape)
	match PhysicsServer2D.shape_get_type(shape):
		PhysicsServer2D.SHAPE_CONVEX_POLYGON:
			grid.cover_polygon(to_cells * (data as PackedVector2Array), channels)
		PhysicsServer2D.SHAPE_RECTANGLE:
			_cover_rectangle(grid, data, to_cells, channels)
		PhysicsServer2D.SHAPE_CIRCLE:
			grid.cover_ellipse(to_cells.origin, to_cells.x * data, to_cells.y * data, channels)
		PhysicsServer2D.SHAPE_CAPSULE:
			_cover_capsule(grid, data.x, data.y, to_cells, channels)
		PhysicsServer2D.SHAPE_CONCAVE_POLYGON:
			_cover_lines(grid, to_cells * (data as PackedVector2Array), channels)
		PhysicsServer2D.SHAPE_SEGMENT:
			# The engine packs the two ends into a Rect2.
			grid.cover_polygon(to_cells * PackedVector2Array([data.position, data.size]), channels)
		PhysicsServer2D.SHAPE_WORLD_BOUNDARY:
			_cover_half_plane(grid, grid_size, to_cells * (data[0] * data[1]), to_cells.basis_xform(data[0].orthogonal()),
					to_cells.basis_xform(-data[0]), channels)


static func _cover_rectangle(grid: RLGridCells, half: Vector2, to_cells: Transform2D, channels: PackedInt32Array) -> void:
	var x := to_cells.x * half.x
	var y := to_cells.y * half.y
	var center := to_cells.origin
	var reach := x.abs() + y.abs()
	if not grid.cover_by_bounds(center - reach, center + reach, channels):
		grid.cover_polygon(PackedVector2Array([center - x - y, center + x - y, center + x + y, center - x + y]), channels)


## A capsule stands along its own Y axis: a rectangle with a circle at each end.
static func _cover_capsule(grid: RLGridCells, height: float, radius: float, to_cells: Transform2D, channels: PackedInt32Array) -> void:
	var half_middle := height / 2.0 - radius
	if half_middle > 0.0:
		_cover_rectangle(grid, Vector2(radius, half_middle), to_cells, channels)
	for end: float in [-half_middle, half_middle]:
		grid.cover_ellipse(to_cells.origin + to_cells.y * end, to_cells.x * radius, to_cells.y * radius, channels)


static func _cover_lines(grid: RLGridCells, ends: PackedVector2Array, channels: PackedInt32Array) -> void:
	for i in range(0, ends.size() - 1, 2):
		grid.cover_polygon(ends.slice(i, i + 2), channels)


## A world boundary has no end: the part of it that can reach the grid is a rectangle.
static func _cover_half_plane(grid: RLGridCells, grid_size: Vector2i, on_border: Vector2, along: Vector2, inward: Vector2,
		channels: PackedInt32Array) -> void:
	var center := Vector2(grid_size) / 2.0
	var side := along.normalized()
	var nearest := on_border + side * (center - on_border).dot(side)
	var reach := center.length() + center.distance_to(nearest) + 1.0
	var width := side * reach
	var depth := inward.normalized() * reach
	grid.cover_polygon(PackedVector2Array([nearest - width, nearest + width, nearest + width + depth, nearest - width + depth]), channels)
