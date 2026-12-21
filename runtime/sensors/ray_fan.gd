extends RefCounted
## What a fan of rays sees, shared by RLRayCastSensor2D and RLRayCastSensor3D (which differ only in their physics
## calls): the angle of each ray, the typed keys, and per ray the hit distance and which group the hit object is in.
## Nothing here allocates per decision. Preloaded, no class_name.
##
## Written as two keys: `distance` holds one value per ray (the hit distance as a share of the ray's length, 1 for
## a miss); `hit_class` holds, per ray, one value per detected group (1 when the hit object is in that group).

var _count := 0
var _groups: Array[StringName] = []
var _distance_key: RLObservationKey
var _class_key: RLObservationKey
var _distances := PackedFloat32Array()
var _classes := PackedFloat32Array()


## The angle of ray `index` of `count` rays spread over `spread_degrees`, in radians, 0 straight ahead. A spread of
## 360 degrees or more places the rays evenly all around.
static func angle_of(index: int, count: int, spread_degrees: float) -> float:
	if count <= 1:
		return 0.0
	var share := float(index) / (count if spread_degrees >= 360.0 else count - 1)
	var spread := deg_to_rad(spread_degrees)
	return -spread / 2.0 + spread * share


## The keys a fan of `count` rays and `groups` writes: `distance`, then `hit_class` when there are groups.
static func keys_for(count: int, groups: Array[StringName]) -> Array[RLObservationKey]:
	var keys: Array[RLObservationKey] = [RLObservationKey.values(&"distance", count, 0.0, 1.0)]
	if not groups.is_empty():
		keys.append(RLObservationKey.values(&"hit_class", count * groups.size(), 0.0, 1.0))
	return keys


## Declares what a fan of `count` rays and `groups` writes, without running the game.
static func declare(declaration: RLObservationDeclaration, count: int, groups: Array[StringName]) -> void:
	for key in keys_for(count, groups):
		declaration.add(key)


## True when the fan already has this many rays and these groups.
func matches(count: int, groups: Array[StringName]) -> bool:
	if count != _count or groups.size() != _groups.size():
		return false
	for i in groups.size():
		if groups[i] != _groups[i]:
			return false
	return true


## Sizes the keys and buffers for `count` rays and `groups`. Called when either changes, not per decision.
func configure(count: int, groups: Array[StringName]) -> void:
	_count = count
	_groups = groups.duplicate()
	var keys := keys_for(count, groups)
	_distance_key = keys[0]
	_class_key = keys[1] if keys.size() > 1 else null
	_distances.resize(count)
	_classes.resize(count * groups.size())
	begin()


## Forgets the last decision's hits: every ray reads as a miss.
func begin() -> void:
	_distances.fill(1.0)
	_classes.fill(0.0)


## Ray `index` hit `collider` at `fraction` of its length.
func set_hit(index: int, fraction: float, collider: Object) -> void:
	_distances[index] = clampf(fraction, 0.0, 1.0)
	if _groups.is_empty() or not collider is Node:
		return
	var base := index * _groups.size()
	for g in _groups.size():
		if collider.is_in_group(_groups[g]):
			_classes[base + g] = 1.0


## Ray `index`'s last hit distance as a share of its length; 1 for a miss.
func distance_of(index: int) -> float:
	return _distances[index]


func write(obs: RLObservationWriter) -> void:
	obs.add(_distance_key, _distances)
	if _class_key != null:
		obs.add(_class_key, _classes)
