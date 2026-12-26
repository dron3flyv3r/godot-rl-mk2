@tool
extends RefCounted
## The sensors below one agent, found by the sensor protocol (SensorContract.WRITE) and written in tree order into
## the agent's observation row. The agent runtime owns one. The tree below the agent is scanned when the first row is
## written and again after a sensor came or went below it, never otherwise. Preloaded, no class_name.
##
## One listener on the tree serves every agent: a node entering or leaving the tree that has the sensor protocol marks
## the collector of its nearest agent stale, so spawning a thousand nodes costs a check per node, not one per agent.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const SensorContract := preload("res://addons/godot_rl/runtime/sensors/sensor_contract.gd")

## Agent instance id -> its collector, for every agent in the tree.
static var _collectors := {}

var _agent: Node
var _sensors: Array[Node] = []
var _stale := true


func _init(agent: Node) -> void:
	_agent = agent


## Starts watching for sensors entering and leaving below the agent. Called when the agent enters the tree.
func connect_tree(tree: SceneTree) -> void:
	_stale = true
	_collectors[_agent.get_instance_id()] = self
	if not tree.node_added.is_connected(_on_node_changed):
		tree.node_added.connect(_on_node_changed)
		tree.node_removed.connect(_on_node_changed)


## Called when the agent leaves the tree.
func disconnect_tree(tree: SceneTree) -> void:
	_collectors.erase(_agent.get_instance_id())
	_sensors.clear()
	_stale = true
	if _collectors.is_empty() and tree.node_added.is_connected(_on_node_changed):
		tree.node_added.disconnect(_on_node_changed)
		tree.node_removed.disconnect(_on_node_changed)


## Lets every sensor below the agent ask for what it needs (SensorContract.PREPARE) before any agent's sensors are written.
func prepare() -> void:
	_rescan()
	for sensor in _sensors:
		if sensor.has_method(SensorContract.PREPARE):
			sensor.call(SensorContract.PREPARE)


## Writes every sensor below the agent that wants to be written on its own.
func write_into(writer: RLObservationWriter) -> void:
	_rescan()
	for sensor in _sensors:
		if sensor.call(SensorContract.AUTO_COLLECT):
			writer.add_sensor(sensor)


func _rescan() -> void:
	if _stale:
		_sensors = sensors_below(_agent)
		_stale = false


## The sensors found at the last scan (a scan happens at the next write after a change).
func sensors() -> Array[Node]:
	return _sensors


## The sensors below `agent` in tree order, not those of an agent below it. The rule the writes follow and the
## declaration (RLObservationDeclaration.of_agent) reads.
static func sensors_below(agent: Node) -> Array[Node]:
	var found: Array[Node] = []
	_find_below(agent, found)
	return found


static func _find_below(node: Node, found: Array[Node]) -> void:
	for child in node.get_children():
		if child.has_method(RLContract.RLAgentContract.CORE):
			continue
		if child.has_method(SensorContract.WRITE):
			found.append(child)
		_find_below(child, found)


static func _on_node_changed(node: Node) -> void:
	if not node.has_method(SensorContract.WRITE):
		return
	var cursor := node.get_parent()
	while cursor != null:
		var collector: Variant = _collectors.get(cursor.get_instance_id())
		if collector != null:
			collector._stale = true
			return
		cursor = cursor.get_parent()
