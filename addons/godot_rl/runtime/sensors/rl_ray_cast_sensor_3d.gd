@tool
class_name RLRayCastSensor3D
extends RLSensor3D
## A fan of rays that tells the agent what is around it. The rays fan out in the sensor's local XZ plane around its
## forward direction (-Z). It writes `distance` (per ray, the hit distance as a share of [member ray_length], 1 on a
## miss) and, with [member detect_groups], `hit_class` (per ray and group, 1 when the object the ray hit is in
## that group). The body the sensor sits under is ignored.

const RayFan := preload("res://addons/godot_rl/runtime/sensors/ray_fan.gd")

## How many rays the fan has. Each adds one distance to the observation.
@export_range(1, 128) var ray_count := 8:
	set(value):
		ray_count = value
		_directions.clear()
		_queue_preview()
## The angle the fan covers, in degrees, around the sensor's forward direction. 360 spreads the rays evenly all around.
@export_range(0.0, 360.0, 0.1) var spread_degrees := 120.0:
	set(value):
		spread_degrees = value
		_directions.clear()
		_queue_preview()
## How far each ray sees. A distance is written as a share of this.
@export_range(0.01, 1000.0, 0.01, "or_greater") var ray_length := 10.0:
	set(value):
		ray_length = value
		_queue_preview()
## The physics layers the rays hit.
@export_flags_3d_physics var collision_mask := 1
## Node groups to tell apart, such as wall and enemy. Each adds one `hit_class` value per ray: whether the body or area
## the ray hit is itself in that group.
@export var detect_groups: Array[StringName] = []
## Whether rays hit areas. Turn it on to see an Area3D such as a pickup.
@export var collide_with_areas := false
## Whether rays hit physics bodies, such as walls and characters.
@export var collide_with_bodies := true
## Draw the rays: in the editor, and while the game runs (red up to a hit, green on a miss).
@export var debug_draw := false:
	set(value):
		debug_draw = value
		_queue_preview()

var _fan := RayFan.new()
var _query := PhysicsRayQueryParameters3D.new()
var _directions := PackedVector3Array()
var _mesh_instance: MeshInstance3D
var _mesh: ImmediateMesh


func _notification(what: int) -> void:
	if what == NOTIFICATION_ENTER_TREE:
		_query.exclude = _own_bodies()
		_queue_preview()


func _write(obs: RLObservationWriter) -> void:
	_sync()
	var space := get_world_3d().direct_space_state
	_query.collision_mask = collision_mask
	_query.collide_with_areas = collide_with_areas
	_query.collide_with_bodies = collide_with_bodies
	_fan.begin()
	var origin := global_position
	var orientation := global_basis
	for i in ray_count:
		_query.from = origin
		_query.to = origin + (orientation * _directions[i]).normalized() * ray_length
		var hit := space.intersect_ray(_query)
		if not hit.is_empty():
			_fan.set_hit(i, origin.distance_to(hit["position"]) / ray_length, hit["collider"])
	_fan.write(obs)
	if debug_draw:
		_draw_rays()



## The keys _write() writes for the ray count and groups set now (RLObservationDeclaration).
func _declare(declaration: RLObservationDeclaration) -> void:
	RayFan.declare(declaration, ray_count, detect_groups)

## The directions and the fan follow the exports; rebuilt only when they changed.
func _sync() -> void:
	if _directions.size() != ray_count:
		_directions.resize(ray_count)
		for i in ray_count:
			_directions[i] = Vector3.FORWARD.rotated(Vector3.UP, RayFan.angle_of(i, ray_count, spread_degrees))
	if not _fan.matches(ray_count, detect_groups):
		_fan.configure(ray_count, detect_groups)


## The physics body this sensor sits under, which its rays pass through.
func _own_bodies() -> Array[RID]:
	var bodies: Array[RID] = []
	var cursor := get_parent()
	while cursor != null:
		if cursor is CollisionObject3D:
			bodies.append(cursor.get_rid())
			break
		cursor = cursor.get_parent()
	return bodies


func _queue_preview() -> void:
	if not is_inside_tree():
		return
	if Engine.is_editor_hint():
		_draw_rays.call_deferred()
	elif not debug_draw and _mesh != null:
		_mesh.clear_surfaces()


func _draw_rays() -> void:
	if not debug_draw:
		if _mesh != null:
			_mesh.clear_surfaces()
		return
	if _mesh_instance == null:
		_mesh = ImmediateMesh.new()
		_mesh_instance = MeshInstance3D.new()
		_mesh_instance.mesh = _mesh
		_mesh_instance.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var material := StandardMaterial3D.new()
		material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		material.vertex_color_use_as_albedo = true
		_mesh_instance.material_override = material
		add_child(_mesh_instance, false, Node.INTERNAL_MODE_BACK)
	_sync()
	_mesh.clear_surfaces()
	_mesh.surface_begin(Mesh.PRIMITIVE_LINES)
	for i in ray_count:
		var fraction := _fan.distance_of(i)
		_mesh.surface_set_color(Color.RED if fraction < 1.0 else Color(0.3, 0.9, 0.4))
		_mesh.surface_add_vertex(Vector3.ZERO)
		_mesh.surface_add_vertex(_directions[i] * ray_length * fraction)
	_mesh.surface_end()
