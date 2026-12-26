extends RefCounted
## The bodies of a 2D or 3D game that the game moves by hand: characters, animatable bodies, frozen rigid bodies. Physics
## engines place such a body only when they step, so until the tick is over its node knows better than the engine where it is.
## Sensors read the place from the node and search `reach` further than their area. Bodies that moved, turned or grew further
## than that at once, such as after a reset, have stand-ins, which a second search finds. Preloaded, no class_name.

const RLStandInBodies := preload("res://addons/godot_rl/runtime/sensors/stand_in_bodies.gd")
const RLBodyExtent := preload("res://addons/godot_rl/runtime/sensors/body_extent.gd")
## The engine's own rounding of a turned body.
const TURN_ERROR := 1e-4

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
	for body: Node in _bodies:
		var known: Variant = _server.body_get_state(body.get_rid(), PhysicsServer3D.BODY_STATE_TRANSFORM)
		if _is_far(body, known, body.global_transform):
			jumped.append(body)
	_stand_ins.stand_in_for(jumped)


## Where to search for the bodies that jumped in the game's space `game_space`; null when none did.
func jumped_in(game_space: RID) -> Object:
	return _stand_ins.space_state_of(game_space)


## Whether some part of the body may have moved further than the reach.
func _is_far(body: Node, from: Variant, to: Variant) -> bool:
	if from == to:
		return false
	var moved: float = from.origin.distance_to(to.origin)
	if moved > reach:
		return true
	var turn := RLBodyExtent.turn_between(from, to)
	return turn > TURN_ERROR and moved + turn * RLBodyExtent.of(body) > reach
