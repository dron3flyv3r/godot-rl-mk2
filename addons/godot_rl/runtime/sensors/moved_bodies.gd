@tool
extends RefCounted
## Tells the physics engine where bodies are now, before grid sensors ask it. Godot hands a moved node's place to the
## physics engine after the tick, and agents observe at the end of the tick, so without this a sensor would see the others
## where they were a tick ago. Preloaded, no class_name.
##
## One flush serves every sensor that observes at the same moment. A sensor calls watch() and unwatch() with the tree,
## settle() before it looks, and observed() after it did.
##
## A flush does not reach the bodies the game moves by hand: see hand_moved_bodies.gd.

const RLHandMovedBodies := preload("res://addons/godot_rl/runtime/sensors/hand_moved_bodies.gd")
const EngineShapes3D := preload("res://addons/godot_rl/runtime/sensors/engine_shapes_3d.gd")

const MOVABLE: Array[String] = ["CollisionObject2D", "CollisionObject3D", "TileMapLayer", "GridMap", "CSGShape3D"]

## With the reach in pixels and in meters.
static var by_hand_2d := RLHandMovedBodies.new(PhysicsServer2D, 32.0)
static var by_hand_3d := RLHandMovedBodies.new(PhysicsServer3D, 1.0)

## A set: node -> true.
static var _bodies := {}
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
	by_hand_2d.clear()
	by_hand_3d.clear()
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
	by_hand_2d.settle()
	by_hand_3d.settle()


## A sensor looked: the game may move bodies again before the next settle().
static func observed() -> void:
	_settled = false


static func _on_node_added(node: Node) -> void:
	if node is CollisionObject2D or node is CollisionObject3D or node is TileMapLayer or node is GridMap or node is CSGShape3D:
		_bodies[node] = true
	if node is CharacterBody2D or node is AnimatableBody2D or node is RigidBody2D:
		by_hand_2d.add(node)
	elif node is CharacterBody3D or node is AnimatableBody3D or node is RigidBody3D:
		by_hand_3d.add(node)


static func _on_node_removed(node: Node) -> void:
	if _bodies.erase(node):
		by_hand_2d.remove(node)
		by_hand_3d.remove(node)
