@tool
extends RefCounted
## Finds out whether a scene has a sensor that reads drawn pixels (SensorContract.NEEDS_RENDERING), so its game cannot run
## headless. It also looks into the game scene an arena copies node will copy: the copies exist only while the game runs.
## The editor asks before it starts a game, and C# before it starts workers (GodotRL.MultiProcess.RenderingSensors).
## Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const SensorContract := preload("res://addons/godot_rl/runtime/sensors/sensor_contract.gd")
const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")


## How C# reaches this script. Mirrors GodotRL.MultiProcess.RenderingSensors.Bridge.
class RLBridge:
	const SCRIPT := "res://addons/godot_rl/runtime/sensors/rendering_sensors.gd"
	const ARE_BELOW := "are_below"


## Whether `root` or a node below it is such a sensor.
static func are_below(root: Node) -> bool:
	if root == null:
		return false
	return _reads_pixels(root) or _are_in_copies_of(root) or root.get_children().any(are_below)


## Whether the saved scene at `path` has one.
static func are_in_file(path: String) -> bool:
	return ResourceLoader.exists(path) and _are_in(load(path) as PackedScene)


static func _are_in(scene: PackedScene) -> bool:
	if scene == null or not scene.can_instantiate():
		return false
	var root := scene.instantiate()
	var found := are_below(root)
	root.free()
	return found


static func _are_in_copies_of(node: Node) -> bool:
	return node.has_method(RLContract.RLArenaCopiesContract.PROTOCOL) and _are_in(node.get(RLContract.RLArenaCopiesContract.SCENE))


static func _reads_pixels(node: Node) -> bool:
	if not node.has_method(SensorContract.NEEDS_RENDERING):
		return false
	var live := RunnableScripts.live(node)
	var reads: bool = live != null and live.call(SensorContract.NEEDS_RENDERING)
	RunnableScripts.release(live, node)
	return reads
