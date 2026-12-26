@tool
extends RefCounted
## Puts one 3D collision shape, as the physics server holds it, into the cells of a flat grid it covers: the outline, seen
## from above, of the part of the shape between the grid's bottom and top. Preloaded, no class_name.
##
## Exact for a box, a sphere, a convex shape, and a cylinder or capsule that stands upright. cover() says false for the
## others (a mesh, a height map, a round shape lying down): the engine places those (engine_cover_3d.gd).

const RLGridCells := preload("res://addons/godot_rl/runtime/sensors/grid_cells.gd")

## How far an axis may lean and still count as upright.
const LEAN := 1e-3

var _grid: RLGridCells
var _cells_per_meter := 1.0
var _center := Vector2.ZERO
var _half_height := 0.5


func _init(grid: RLGridCells) -> void:
	_grid = grid


func configure(grid_size: Vector2i, cell_size: float, cell_height: float) -> void:
	_cells_per_meter = 1.0 / cell_size
	_center = Vector2(grid_size) / 2.0
	_half_height = cell_height * (0.5 - RLGridCells.TOUCH)


## `to_grid` takes a point of the shape to the grid: meters from its centre, X to the right, Y up, Z to the back.
## False when the engine has to place this shape.
func cover(shape: RID, to_grid: Transform3D, channels: PackedInt32Array) -> bool:
	match PhysicsServer3D.shape_get_type(shape):
		PhysicsServer3D.SHAPE_BOX:
			_cover_box(PhysicsServer3D.shape_get_data(shape), to_grid, channels)
			return true
		PhysicsServer3D.SHAPE_SPHERE:
			var radius: float = PhysicsServer3D.shape_get_data(shape)
			_cover_disc(to_grid, _radius_in_slab(to_grid.origin.y, 0.0, radius), channels)
			return true
		PhysicsServer3D.SHAPE_CONVEX_POLYGON:
			_cover_hull(to_grid * (PhysicsServer3D.shape_get_data(shape) as PackedVector3Array), channels)
			return true
		PhysicsServer3D.SHAPE_CAPSULE when _is_upright(to_grid):
			var capsule: Dictionary = PhysicsServer3D.shape_get_data(shape)
			_cover_disc(to_grid, _radius_in_slab(to_grid.origin.y, capsule["height"] / 2.0 - capsule["radius"], capsule["radius"]), channels)
			return true
		PhysicsServer3D.SHAPE_CYLINDER when _is_upright(to_grid):
			var cylinder: Dictionary = PhysicsServer3D.shape_get_data(shape)
			if absf(to_grid.origin.y) < _half_height + cylinder["height"] / 2.0:
				_cover_disc(to_grid, cylinder["radius"], channels)
			return true
	return false


func _cover_box(half: Vector3, to_grid: Transform3D, channels: PackedInt32Array) -> void:
	var x := to_grid.basis.x * half.x
	var y := to_grid.basis.y * half.y
	var z := to_grid.basis.z * half.z
	var center := to_grid.origin
	if _is_upright(to_grid):
		if absf(center.y) < _half_height + absf(y.y):
			_grid.cover_polygon(PackedVector2Array([_flat(center - x - z), _flat(center + x - z), _flat(center + x + z), _flat(center - x + z)]), channels)
		return
	_cover_hull(PackedVector3Array([
		center - x - y - z, center + x - y - z, center + x - y + z, center - x - y + z,
		center - x + y - z, center + x + y - z, center + x + y + z, center - x + y + z,
	]), channels)


func _cover_disc(to_grid: Transform3D, radius: float, channels: PackedInt32Array) -> void:
	if radius <= 0.0:
		return
	var in_cells := radius * _cells_per_meter
	_grid.cover_ellipse(_flat(to_grid.origin), Vector2(in_cells, 0.0), Vector2(0.0, in_cells), channels)


## The part of a convex shape between bottom and top is the hull of its points there, and of where the lines between its
## points cross the two planes.
func _cover_hull(points: PackedVector3Array, channels: PackedInt32Array) -> void:
	var outline := PackedVector2Array()
	for point in points:
		if absf(point.y) <= _half_height:
			outline.append(_flat(point))
	if outline.size() < points.size():
		_add_crossings(points, -_half_height, outline)
		_add_crossings(points, _half_height, outline)
	if outline.is_empty():
		return
	if outline.size() > 2:
		outline = Geometry2D.convex_hull(outline)
	_grid.cover_polygon(outline, channels)


func _add_crossings(points: PackedVector3Array, height: float, outline: PackedVector2Array) -> void:
	var under := PackedVector3Array()
	var over := PackedVector3Array()
	for point in points:
		if point.y < height:
			under.append(point)
		else:
			over.append(point)
	for low in under:
		for high in over:
			outline.append(_flat(low.lerp(high, (height - low.y) / (high.y - low.y))))


## How wide a ball, or an upright capsule with `half_middle` between its middle and each ball, is inside the grid's height.
func _radius_in_slab(height: float, half_middle: float, radius: float) -> float:
	var gap := maxf(0.0, absf(height) - half_middle - _half_height)
	return sqrt(maxf(0.0, radius * radius - gap * gap))


func _flat(point: Vector3) -> Vector2:
	return _center + Vector2(point.x, point.z) * _cells_per_meter


static func _is_upright(to_grid: Transform3D) -> bool:
	var up := to_grid.basis.y
	return absf(up.x) < LEAN and absf(up.z) < LEAN
