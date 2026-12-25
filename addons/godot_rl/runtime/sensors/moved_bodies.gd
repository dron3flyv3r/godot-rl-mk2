@tool
extends RefCounted
## Tells the physics engine where bodies are now, before grid sensors ask it. Godot hands a moved node's place to the
## physics engine after the tick, and agents observe at the end of the tick, so without this a sensor would see the others
## where they were a tick ago. Preloaded, no class_name.
##
## One flush serves every sensor that observes at the same moment. A sensor calls watch() and unwatch() with the tree,
## settle() before it looks, and observed() after it did.
##
## A 3D body the game moves by hand (a character, an animatable body) reaches the engine only when the engine steps. Its
## node knows better, so sensors read the place from the node, search REACH further than their area, and look at jumped()
## for the bodies that moved further than that at once, such as after a reset.

const EngineShapes3D := preload("res://addons/godot_rl/runtime/sensors/engine_shapes_3d.gd")

## How far, in meters, a 3D body may move in one tick and still be found by a search this much larger.
const REACH := 1.0
const MOVABLE: Array[String] = ["CollisionObject2D", "CollisionObject3D", "TileMapLayer", "GridMap", "CSGShape3D"]

## Used as sets: node -> true.
static var _bodies := {}
static var _moved_by_hand := {}
static var _jumped: Array[PhysicsBody3D] = []
static var _watchers := 0
static var _settled := false
static var _settled_at := -1


static func watch(tree: SceneTree) -> void:
	_watchers += 1
	if _watchers > 1:
		return
	for type in MOVABLE:
		for node in tree.root.find_children("*", type, true, false):
			_on_node_added(node)
	tree.node_added.connect(_on_node_added)
	tree.node_removed.connect(_on_node_removed)


static func unwatch(tree: SceneTree) -> void:
	_watchers -= 1
	if _watchers > 0:
		return
	tree.node_added.disconnect(_on_node_added)
	tree.node_removed.disconnect(_on_node_removed)
	_bodies.clear()
	_moved_by_hand.clear()
	_jumped.clear()
	EngineShapes3D.clear()


## Hands every moved body's place to the physics engine, once for all sensors that look at this moment.
static func settle() -> void:
	var tick := Engine.get_physics_frames()
	if _settled and _settled_at == tick:
		return
	_settled = true
	_settled_at = tick
	for body in _bodies:
		body.force_update_transform()
	_jumped.clear()
	for body: PhysicsBody3D in _moved_by_hand:
		var known: Transform3D = PhysicsServer3D.body_get_state(body.get_rid(), PhysicsServer3D.BODY_STATE_TRANSFORM)
		if known.origin.distance_squared_to(body.global_position) > REACH * REACH:
			_jumped.append(body)


## A sensor looked: the game may move bodies again before the next settle().
static func observed() -> void:
	_settled = false


## The 3D bodies a search does not find where they are now.
static func jumped() -> Array[PhysicsBody3D]:
	return _jumped


static func _on_node_added(node: Node) -> void:
	if node is CollisionObject2D or node is CollisionObject3D or node is TileMapLayer or node is GridMap or node is CSGShape3D:
		_bodies[node] = true
		if node is CharacterBody3D or node is AnimatableBody3D or node is RigidBody3D:
			_moved_by_hand[node] = true


static func _on_node_removed(node: Node) -> void:
	_bodies.erase(node)
	if _moved_by_hand.erase(node):
		_jumped.erase(node)
