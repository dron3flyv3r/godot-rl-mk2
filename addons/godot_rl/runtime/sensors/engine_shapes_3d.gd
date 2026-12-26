@tool
extends RefCounted
## A physics space of its own that holds copies of the shapes the engine has to place for grid sensors, and nothing else. In
## the game's space the engine would leave cells out: it does not report a mesh to a box whose centre is behind the faces it
## touches, and a moved character is a step late. Shared by every sensor; a copy nobody asked for in a while is freed.
## Preloaded, no class_name.

## Copies not asked for in this many ticks are freed.
const KEEP_TICKS := 600


## The body in this space that stands for one shape of a body in the game.
class RLCopy:
	extends RefCounted
	var body: RID
	var shape: RID
	var shape_place: Transform3D
	var place: Transform3D
	var asked_at := 0


## A mesh with faces that count from both sides.
class RLTwoSidedMesh:
	extends RefCounted
	var shape: RID
	var faces: PackedVector3Array
	var asked_at := -1


static var _space := RID()
## Shape index -> RLCopy, for each body of the game.
static var _copies: Dictionary[RID, Dictionary] = {}
static var _meshes: Dictionary[RID, RLTwoSidedMesh] = {}
static var _swept_at := 0


static func space() -> PhysicsDirectSpaceState3D:
	return PhysicsServer3D.space_get_direct_state(_space)


## Puts a copy of shape `index` of `owner` where the owner is now, and returns the body a search in space() finds for it.
static func place(owner: RID, index: int, shape: RID, shape_place: Transform3D, owner_place: Transform3D) -> RID:
	var tick := Engine.get_physics_frames()
	_free_unused(tick)
	var copied_shape := _two_sided(shape, tick) if PhysicsServer3D.shape_get_type(shape) == PhysicsServer3D.SHAPE_CONCAVE_POLYGON else shape
	var copies: Dictionary = _copies.get_or_add(owner, {})
	var copy: RLCopy = copies.get(index)
	if copy == null or copy.shape != copied_shape or copy.shape_place != shape_place:
		if copy != null:
			PhysicsServer3D.free_rid(copy.body)
		copy = _new_copy(copied_shape, shape_place, owner_place)
		copies[index] = copy
	elif copy.place != owner_place:
		copy.place = owner_place
		PhysicsServer3D.body_set_state(copy.body, PhysicsServer3D.BODY_STATE_TRANSFORM, owner_place)
	copy.asked_at = tick
	return copy.body


static func clear() -> void:
	for copies in _copies.values():
		for copy: RLCopy in copies.values():
			PhysicsServer3D.free_rid(copy.body)
	for mesh in _meshes.values():
		PhysicsServer3D.free_rid(mesh.shape)
	_copies.clear()
	_meshes.clear()
	if _space.is_valid():
		PhysicsServer3D.free_rid(_space)
		_space = RID()


## The space goes last: the engine takes a body with its shapes at once then, and shapes added later only at its next step.
static func _new_copy(shape: RID, shape_place: Transform3D, owner_place: Transform3D) -> RLCopy:
	if not _space.is_valid():
		_space = PhysicsServer3D.space_create()
	var copy := RLCopy.new()
	copy.shape = shape
	copy.shape_place = shape_place
	copy.place = owner_place
	copy.body = PhysicsServer3D.body_create()
	PhysicsServer3D.body_set_mode(copy.body, PhysicsServer3D.BODY_MODE_STATIC)
	PhysicsServer3D.body_add_shape(copy.body, shape, shape_place)
	PhysicsServer3D.body_set_state(copy.body, PhysicsServer3D.BODY_STATE_TRANSFORM, owner_place)
	PhysicsServer3D.body_set_space(copy.body, _space)
	return copy


## The two-sided copy of a mesh shape, made again when its faces changed.
static func _two_sided(shape: RID, tick: int) -> RID:
	var mesh: RLTwoSidedMesh = _meshes.get(shape)
	if mesh != null and mesh.asked_at == tick:
		return mesh.shape
	var faces: PackedVector3Array = PhysicsServer3D.shape_get_data(shape)["faces"]
	if mesh == null or mesh.faces != faces:
		if mesh != null:
			PhysicsServer3D.free_rid(mesh.shape)
		mesh = RLTwoSidedMesh.new()
		mesh.faces = faces
		mesh.shape = PhysicsServer3D.concave_polygon_shape_create()
		PhysicsServer3D.shape_set_data(mesh.shape, {"faces": faces, "backface_collision": true})
		_meshes[shape] = mesh
	mesh.asked_at = tick
	return mesh.shape


static func _free_unused(tick: int) -> void:
	if tick - _swept_at < KEEP_TICKS:
		return
	_swept_at = tick
	for owner: RID in _copies.keys():
		var copies := _copies[owner]
		for index: int in copies.keys():
			if tick - copies[index].asked_at >= KEEP_TICKS:
				PhysicsServer3D.free_rid(copies[index].body)
				copies.erase(index)
		if copies.is_empty():
			_copies.erase(owner)
	for shape: RID in _meshes.keys():
		if tick - _meshes[shape].asked_at >= KEEP_TICKS:
			PhysicsServer3D.free_rid(_meshes[shape].shape)
			_meshes.erase(shape)
