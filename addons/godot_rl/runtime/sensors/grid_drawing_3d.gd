@tool
extends RefCounted
## The debug drawing of RLGridSensor3D: the grid's lines, and a tile in every cell that has something in it, one color per
## channel. Preloaded, no class_name.

const RLGridCells := preload("res://addons/godot_rl/runtime/sensors/grid_cells.gd")
const GridColors := preload("res://addons/godot_rl/runtime/sensors/grid_colors.gd")

var _instance: MeshInstance3D
var _mesh := ImmediateMesh.new()


## Draws `grid`, in cells on the XZ plane, below `sensor`; place() puts it where the grid is.
func draw(sensor: Node3D, grid: RLGridCells, size: Vector2i, channel_count: int) -> void:
	if _instance == null:
		_make_instance(sensor)
	_mesh.clear_surfaces()
	_mesh.surface_begin(Mesh.PRIMITIVE_LINES)
	for column in size.x + 1:
		_add_line(Vector3(column, 0.0, 0.0), Vector3(column, 0.0, size.y), GridColors.LINES)
	for row in size.y + 1:
		_add_line(Vector3(0.0, 0.0, row), Vector3(size.x, 0.0, row), GridColors.FRONT if row == 0 else GridColors.LINES)
	_mesh.surface_end()
	_add_tiles(grid, size, channel_count)


## `cells_to_world` takes a point in cells to the world.
func place(cells_to_world: Transform3D) -> void:
	if _instance != null:
		_instance.global_transform = cells_to_world


func clear() -> void:
	_mesh.clear_surfaces()


func _add_tiles(grid: RLGridCells, size: Vector2i, channel_count: int) -> void:
	var has_tiles := false
	for row in size.y:
		for column in size.x:
			for channel in channel_count:
				if not grid.is_covered(column, row, channel):
					continue
				if not has_tiles:
					_mesh.surface_begin(Mesh.PRIMITIVE_TRIANGLES)
					has_tiles = true
				_mesh.surface_set_color(GridColors.of_channel(channel, channel_count))
				for corner: Vector2i in [Vector2i(0, 0), Vector2i(1, 0), Vector2i(1, 1), Vector2i(0, 0), Vector2i(1, 1), Vector2i(0, 1)]:
					_mesh.surface_add_vertex(Vector3(column + corner.x, 0.0, row + corner.y))
	if has_tiles:
		_mesh.surface_end()


func _add_line(from: Vector3, to: Vector3, color: Color) -> void:
	_mesh.surface_set_color(color)
	_mesh.surface_add_vertex(from)
	_mesh.surface_set_color(color)
	_mesh.surface_add_vertex(to)


func _make_instance(sensor: Node3D) -> void:
	var material := StandardMaterial3D.new()
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	material.cull_mode = BaseMaterial3D.CULL_DISABLED
	material.vertex_color_use_as_albedo = true
	_instance = MeshInstance3D.new()
	_instance.mesh = _mesh
	_instance.material_override = material
	_instance.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	sensor.add_child(_instance, false, Node.INTERNAL_MODE_BACK)
