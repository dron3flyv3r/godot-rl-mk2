extends RefCounted
## Bodies that stand where the engine would find others only after its next step. They are in physics spaces of their own
## (stand_in_spaces.gd), so the game never touches them, and a search there costs what any search costs, however many
## there are. A search finds the game's node as the collider, under the numbers of its own shapes. Preloaded, no class_name.

const RLStandInSpaces := preload("res://addons/godot_rl/runtime/sensors/stand_in_spaces.gd")

## PhysicsServer2D or PhysicsServer3D.
var _server: Object
## A body of the game -> the RID of its stand-in, kept to be used again.
var _stand_ins: Dictionary[Node, RID] = {}
## A body of the game -> the space of the game its stand-in was last needed for.
var _game_spaces: Dictionary[Node, RID] = {}
var _placed: Array[RID] = []
var _spaces: RLStandInSpaces


func _init(server: Object) -> void:
	_server = server
	_spaces = RLStandInSpaces.new(server)


## Puts stand-ins for `bodies` where their nodes are now, and takes the ones from before away.
func stand_in_for(bodies: Array[Node]) -> void:
	for stand_in in _placed:
		_server.body_set_space(stand_in, RID())
	_placed.clear()
	for body in bodies:
		var game_space: RID = _server.body_get_space(body.get_rid())
		if game_space.is_valid():
			_place(body, game_space)
	_spaces.free_unused()


## Where to search for the stand-ins of the bodies in `game_space`; null when there are none.
func space_state_of(game_space: RID) -> Object:
	var space := _spaces.of(game_space)
	return null if _placed.is_empty() or not space.is_valid() else _server.space_get_direct_state(space)


func forget(body: Node) -> void:
	if _stand_ins.has(body):
		_placed.erase(_stand_ins[body])
		_server.free_rid(_stand_ins[body])
		_stand_ins.erase(body)
		_spaces.leave(_game_spaces[body])
		_game_spaces.erase(body)


func clear() -> void:
	for body: Node in _stand_ins.keys():
		forget(body)
	_spaces.clear()


## The space goes last: the engine takes a body with its shapes at once then, and shapes added later only at its next step.
func _place(body: Node, game_space: RID) -> void:
	if _game_spaces.get(body) != game_space:
		forget(body)
		_stand_ins[body] = _new_stand_in(body)
		_game_spaces[body] = game_space
		_spaces.enter(game_space)
	var stand_in := _stand_ins[body]
	_server.body_clear_shapes(stand_in)
	for index: int in _server.body_get_shape_count(body.get_rid()):
		_server.body_add_shape(stand_in, _server.body_get_shape(body.get_rid(), index), _server.body_get_shape_transform(body.get_rid(), index),
				body.is_shape_owner_disabled(body.shape_find_owner(index)))
	_server.body_set_collision_layer(stand_in, body.collision_layer)
	_server.body_set_state(stand_in, PhysicsServer3D.BODY_STATE_TRANSFORM, body.global_transform)
	_server.body_set_space(stand_in, _spaces.of(game_space))
	_placed.append(stand_in)


func _new_stand_in(body: Node) -> RID:
	var stand_in: RID = _server.body_create()
	_server.body_set_mode(stand_in, PhysicsServer3D.BODY_MODE_STATIC)
	_server.body_attach_object_instance_id(stand_in, body.get_instance_id())
	return stand_in
