@tool
class_name RLRayCastSensor2D
extends RLSensor2D
## A fan of rays that tells the agent what is around it. The rays fan out around the sensor's forward direction (+X,
## its rotation). It writes `distance` (per ray, the hit distance as a share of [member ray_length], 1 on a miss)
## and, with [member detect_groups], `hit_class` (per ray and group, 1 when the object the ray hit is in that
## group). The body the sensor sits under is ignored.

const RayFan := preload("res://addons/godot_rl/runtime/sensors/ray_fan.gd")

## Number of rays.
@export_range(1, 128) var ray_count := 8:
	set(value):
		ray_count = value
		_directions.clear()
		queue_redraw()
## Angle covered by the fan, in degrees. 360 spreads the rays evenly all around.
@export_range(0.0, 360.0, 0.1) var spread_degrees := 120.0:
	set(value):
		spread_degrees = value
		_directions.clear()
		queue_redraw()
## Length of each ray, in pixels.
@export_range(0.01, 10000.0, 0.01, "or_greater") var ray_length := 300.0:
	set(value):
		ray_length = value
		queue_redraw()
## Physics layers the rays collide with.
@export_flags_2d_physics var collision_mask := 1
## Groups to tell apart ("wall", "coin", "enemy"): each adds one `hit_class` value per ray.
@export var detect_groups: Array[StringName] = []
## Whether rays hit areas.
@export var collide_with_areas := false
## Whether rays hit bodies.
@export var collide_with_bodies := true
## Draw the rays: in the editor, and while the game runs (red up to a hit, green on a miss).
@export var debug_draw := false:
	set(value):
		debug_draw = value
		queue_redraw()

var _fan := RayFan.new()
var _query := PhysicsRayQueryParameters2D.new()
var _directions := PackedVector2Array()


func _notification(what: int) -> void:
	if what == NOTIFICATION_ENTER_TREE:
		_query.exclude = _own_bodies()


func _write(obs: RLObservationWriter) -> void:
	_sync()
	var space := get_world_2d().direct_space_state
	_query.collision_mask = collision_mask
	_query.collide_with_areas = collide_with_areas
	_query.collide_with_bodies = collide_with_bodies
	_fan.begin()
	var origin := global_position
	var transform_now := global_transform
	for i in ray_count:
		_query.from = origin
		_query.to = origin + transform_now.basis_xform(_directions[i]).normalized() * ray_length
		var hit := space.intersect_ray(_query)
		if not hit.is_empty():
			_fan.set_hit(i, origin.distance_to(hit["position"]) / ray_length, hit["collider"])
	_fan.write(obs)
	if debug_draw:
		queue_redraw()



## The keys _write() writes for the ray count and groups set now (RLObservationDeclaration).
func _declare(declaration: RLObservationDeclaration) -> void:
	RayFan.declare(declaration, ray_count, detect_groups)

## The directions and the fan follow the exports; rebuilt only when they changed.
func _sync() -> void:
	if _directions.size() != ray_count:
		_directions.resize(ray_count)
		for i in ray_count:
			_directions[i] = Vector2.RIGHT.rotated(RayFan.angle_of(i, ray_count, spread_degrees))
	if not _fan.matches(ray_count, detect_groups):
		_fan.configure(ray_count, detect_groups)


## The physics body this sensor sits under, which its rays pass through.
func _own_bodies() -> Array[RID]:
	var bodies: Array[RID] = []
	var cursor := get_parent()
	while cursor != null:
		if cursor is CollisionObject2D:
			bodies.append(cursor.get_rid())
			break
		cursor = cursor.get_parent()
	return bodies


func _draw() -> void:
	if not debug_draw:
		return
	_sync()
	for i in ray_count:
		var fraction := _fan.distance_of(i)
		draw_line(Vector2.ZERO, _directions[i] * ray_length * fraction, Color.RED if fraction < 1.0 else Color(0.3, 0.9, 0.4), 1.0)
