@tool
extends RefCounted
## Reads what an agent sends from its script, without running the game: the keys it declares come from the script's text,
## each declaration's call evaluated and the key it makes read (key_declaration.gd, constant_expression.gd), the actions from a copy of the agent the way the runtime reads them
## (the agent's RLActionSet member and its schema), the mask from whether the script writes one. Per script, once: the
## Inspector asks again whenever it is shown. Preloaded, no class_name.

const AgentSends := preload("res://addons/godot_rl/editor/inspectors/agents/agent_sends.gd")
const SentObservation := preload("res://addons/godot_rl/editor/inspectors/agents/sent_observation.gd")
const KeyDeclaration := preload("res://addons/godot_rl/editor/inspectors/agents/key_declaration.gd")
const ConstantExpression := preload("res://addons/godot_rl/editor/inspectors/agents/constant_expression.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const SensorContract := preload("res://addons/godot_rl/runtime/sensors/sensor_contract.gd")

const MASK_METHOD := &"_write_action_mask"
const UNREAD := "%s is not read: its declaration needs the running game."
const GENERATED_FOLDER := "res://addons/godot_rl/"

## script path + source hash -> AgentSends
static var _cache := {}


## What the agents of `script` send. `agent` (a node of that script in a scene) adds its sensors.
static func read(script: Script, agent: Node = null) -> AgentSends:
	return _cached(script).with_sensors(_sensors_of(agent)) as AgentSends


static func _cached(script: Script) -> AgentSends:
	var key := "%s:%d" % [script.resource_path, _source_of(script).hash()]
	if not _cache.has(key):
		_cache[key] = _read(script)
	return _cache[key]


static func _read(script: Script) -> AgentSends:
	var sends := AgentSends.new()
	sends.script_name = script.resource_path.get_file()
	var expression := ConstantExpression.new(script)
	for declaring in _game_scripts(script):
		for declaration in KeyDeclaration.read(declaring.source_code):
			_add_declaration(sends, declaration, expression)
		sends.masked = sends.masked or _declares_mask(declaring.source_code)
	_read_actions(sends, script)
	return sends


static func _add_declaration(sends: AgentSends, declaration: KeyDeclaration, expression: ConstantExpression) -> void:
	var key: Variant = expression.evaluate(declaration.call_text)
	if key is RLObservationKey:
		sends.observations.append(_observation_of(key))
	elif key is RLRewardSource:
		sends.reward_sources.append(String(key.name))
	elif key is RLMetric:
		sends.metrics.append(String(key.name))
	elif key == null and expression.calls_a_script(declaration.call_text):
		sends.problems.append(UNREAD % declaration.variable)


static func _observation_of(key: RLObservationKey) -> SentObservation:
	var observation := SentObservation.new()
	observation.name = String(key.name)
	observation.size = key.size
	observation.shape = key.shape
	observation.has_range = true
	observation.low = key.low
	observation.high = key.high
	return observation


static func _read_actions(sends: AgentSends, script: Script) -> void:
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


## The agent script and the game's scripts it extends (the plugin's own leaves declare no keys of the game).
static func _game_scripts(script: Script) -> Array[Script]:
	var chain: Array[Script] = []
	var cursor := script
	while cursor != null and not cursor.resource_path.begins_with(GENERATED_FOLDER):
		chain.append(cursor)
		cursor = cursor.get_base_script()
	chain.reverse()
	return chain


static func _source_of(script: Script) -> String:
	var source := ""
	for part in _game_scripts(script):
		source += part.source_code
	return source
