@tool
extends RefCounted
## Reads what an agent sends from its script, without running the game: the keys it declares are its static vars as a
## session reads them (RLObservationDeclaration's observation keys, and the reward sources and metrics beside them,
## through game_statics.gd), the actions from a copy of the agent the way the runtime reads them (the agent's
## RLActionSet member and its schema), the mask from whether the script writes one. Once per version of the script and
## of the scripts it reads (RunnableScripts.version_of): the Inspector asks again whenever it is shown. Preloaded, no
## class_name.

const RLAgentSends := preload("res://addons/godot_rl/editor/inspectors/agents/agent_sends.gd")
const RLSentObservation := preload("res://addons/godot_rl/editor/inspectors/agents/sent_observation.gd")
const GameStatics := preload("res://addons/godot_rl/runtime/io/game_statics.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const SensorContract := preload("res://addons/godot_rl/runtime/sensors/sensor_contract.gd")
const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")

const MASK_METHOD := &"_write_action_mask"
const UNREAD := "%s is not read: the script does not compile on its own."

## script path + RunnableScripts.version_of() (the sources it reads) -> AgentSends
static var _cache := {}


## What the agents of `script` send. `agent` (a node of that script in a scene) adds its sensors.
static func read(script: Script, agent: Node = null) -> RLAgentSends:
	return _cached(script).with_sensors(_sensors_of(agent)) as RLAgentSends


static func _cached(script: Script) -> RLAgentSends:
	var key := "%s:%s" % [script.resource_path, RunnableScripts.version_of(script)]
	if not _cache.has(key):
		_cache[key] = _read(script)
	return _cache[key]


static func _read(script: Script) -> RLAgentSends:
	var sends := RLAgentSends.new()
	sends.script_name = script.resource_path.get_file()
	var declaration := RLObservationDeclaration.new()
	for key in declaration.static_keys_of(script):
		sends.observations.append(_observation_of(key))
	for value: Variant in GameStatics.of(script, PackedStringArray()):
		if value is RLRewardSource:
			sends.reward_sources.append(String(value.name))
		elif value is RLMetric:
			sends.metrics.append(String(value.name))
	for unread in declaration.unread_scripts:
		sends.problems.append(UNREAD % unread.get_file())
	for declaring in GameStatics.game_scripts(script):
		sends.masked = sends.masked or _declares_mask(declaring.source_code)
	_read_actions(sends, script)
	return sends


static func _observation_of(key: RLObservationKey) -> RLSentObservation:
	var observation := RLSentObservation.new()
	observation.name = String(key.name)
	observation.size = key.size
	observation.shape = key.shape
	observation.has_range = true
	observation.low = key.low
	observation.high = key.high
	return observation


static func _read_actions(sends: RLAgentSends, script: Script) -> void:
	if not script is GDScript:
		return
	var copy: Object = script.new()
	if copy == null:
		sends.problems.append("The agent script does not load.")
		return
	var member := RLSchema.find_member(copy, RLActionSet)
	if member.diagnostic == null:
		var schema: RLSchema = (copy.get(member.property) as RLActionSet).schema()
		for branch in schema.branches():
			sends.branches.append(RLActionBranch.from_dict(branch))
		sends.actions_known = not schema.has_errors()
		for diagnostic in schema.diagnostics:
			sends.problems.append(diagnostic.message)
	else:
		sends.problems.append(member.diagnostic.message)
	if copy is Node:
		(copy as Node).free()


static func _declares_mask(source: String) -> bool:
	return RegEx.create_from_string(r"(?m)^\s*func\s+%s\s*\(" % MASK_METHOD).search(source) != null


static func _sensors_of(agent: Node) -> PackedStringArray:
	var found := PackedStringArray()
	if agent == null:
		return found
	for sensor in EditedScene.nodes_where(agent, func(node: Node) -> bool: return node != agent and node.has_method(SensorContract.WRITE)):
		var script: Script = sensor.get_script()
		var kind := String(script.get_global_name()) if script != null and not script.get_global_name().is_empty() else sensor.get_class()
		found.append("%s (%s)" % [sensor.name, kind])
	return found
