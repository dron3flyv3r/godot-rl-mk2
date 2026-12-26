extends RefCounted
## The bodies of a 2D or 3D game that the game moves by hand: characters, animatable bodies, frozen rigid bodies. Physics
## engines place such a body only when they step, so until the tick is over its node knows better than the engine where it is.
## Sensors read the place from the node and search `reach` further than their area. Bodies that moved further than that at
## once, such as after a reset, have stand-ins, which a second search finds. Preloaded, no class_name.

const RLStandInBodies := preload("res://addons/godot_rl/runtime/sensors/stand_in_bodies.gd")

## How far a body may move in one tick and still be found by a search this much larger.
var reach: float

## PhysicsServer2D or PhysicsServer3D.
var _server: Object
## A set: body -> true.
var _bodies := {}
var _stand_ins: RLStandInBodies


func _init(server: Object, reach_: float) -> void:
	_server = server
	reach = reach_
	_stand_ins = RLStandInBodies.new(server)


func add(body: Node) -> void:
	_bodies[body] = true


func remove(body: Node) -> void:
	if _bodies.erase(body):
		_stand_ins.forget(body)


func clear() -> void:
	_bodies.clear()
	_stand_ins.clear()


## Finds the bodies that are now too far from where the engine has them.
func settle() -> void:
	var jumped: Array[Node] = []
	var far := reach * reach
	for body: Node in _bodies:
		var known: Variant = _server.body_get_state(body.get_rid(), PhysicsServer3D.BODY_STATE_TRANSFORM)
		if known.origin.distance_squared_to(body.global_position) > far:
			jumped.append(body)
	_stand_ins.stand_in_for(jumped)


## Where to search for the bodies that jumped in the game's space `game_space`; null when none did.
func jumped_in(game_space: RID) -> Object:
	return _stand_ins.space_state_of(game_space)
