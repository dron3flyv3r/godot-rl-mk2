class_name RLParams
extends RefCounted
## The game's side of a curriculum: the parameters each episode was drawn with, as an instance of the
## game's own parameter script (a class of typed vars, read by RLSchema.of_params()). An agent, any node
## under it, an RLEnvironment and any node under one all read the draw of their episode (an arena's
## agents share one draw per reset). Without a curriculum every field keeps its declared value, so the
## same code runs in play scenes and web exports.
##
##     class Params:
##         var gap := 3.0
##         @export_range(1, 4) var walls := 1
##
##     func _on_episode_begin() -> void:
##         var params: Params = RLParams.of(self, Params)
##         build_walls(params.walls, params.gap)

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const CACHE := &"_rl_params"
const ENVIRONMENT_DRAW := &"_rl_params_draw"
## Error: A curriculum drew a value with the wrong number of values for a parameter; the parameter keeps its declared
## value.
## Fix: Check the lesson's value for that parameter: it must match the parameter's type.
const BAD_DRAW := &"params.bad_draw"


## `param_set` filled with the values `node`'s current episode was drawn with; the same instance until the
## next draw. Read it in _on_episode_begin() (an arena: in _on_reset()) or later.
static func of(node: Node, param_set: Script) -> Object:
	var draw := _draw_of(node)
	var values: Dictionary = draw.get(Contract.ParamDraw.VALUES, {})
	var holder: Object = _holder_of(node)
	var cache: Dictionary = holder.get_meta(CACHE, {})
	var entry: Array = cache.get(param_set, [])
	if not entry.is_empty() and (is_same(entry[0], draw) or values.is_empty() and entry[2]):
		return entry[1]
	var instance: Object = entry[1] if not entry.is_empty() and not values.is_empty() else param_set.new()
	if not values.is_empty():
		_fill(instance, param_set, values)
	cache[param_set] = [draw, instance, values.is_empty()]
	holder.set_meta(CACHE, cache)
	return instance


## The lesson `node`'s current episode was drawn from; Contract.StageRef.NONE without lessons.
static func lesson_of(node: Node) -> int:
	return _draw_of(node).get(Contract.ParamDraw.STAGE, Contract.StageRef.NONE)


## Each field from its flat values in the draw (decoded by the field's value kind); a field the draw lacks,
## or whose flat values do not fit it, keeps its declared value (the misfit is reported once).
static func _fill(instance: Object, param_set: Script, values: Dictionary) -> void:
	for field in RLSchema.of_params(param_set).fields:
		var flat: Variant = values.get(field.name)
		if flat is PackedFloat32Array and flat.size() == field.size:
			instance.set(field.name, field.kind.decode(flat, 0, field))
			continue
		instance.set(field.name, field.default_value)
		if flat != null:
			RLLog.error_once(BAD_DRAW, "%s: the draw holds %s, not its %d flat values; it keeps its declared value." \
					% [field.label, flat, field.size], String(field.name))


## The agent's draw; for an arena (or a node under one, outside any agent) the draw of its current reset.
static func _draw_of(node: Node) -> Dictionary:
	var agent := RL.agent_of(node)
	if agent != null:
		return agent.call(Contract.Agent.CORE).param_draw()
	var environment: RLEnvironment = node if node is RLEnvironment else RL.environment_of(node)
	if environment == null or environment.agents().is_empty() or not Engine.has_meta(Contract.Meta.PARAM_PROVIDER):
		return {}
	var cached: Array = environment.get_meta(ENVIRONMENT_DRAW, [])
	if not cached.is_empty() and cached[0] == environment.reset_index():
		return cached[1]
	var provider: Callable = Engine.get_meta(Contract.Meta.PARAM_PROVIDER)
	var draw: Dictionary = provider.call(environment.agents()[0], environment) if provider.is_valid() else {}
	environment.set_meta(ENVIRONMENT_DRAW, [environment.reset_index(), draw])
	return draw


static func _holder_of(node: Node) -> Object:
	var agent := RL.agent_of(node)
	if agent != null:
		return agent
	var environment: RLEnvironment = node if node is RLEnvironment else RL.environment_of(node)
	return environment if environment != null else node
