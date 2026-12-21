@tool
class_name RLObservationDeclaration
extends RefCounted
## The observations an agent will write, known without running the game: what each sensor below it declares
## (_rl_sensor_declare, under the sensor's name as the writer puts it), then the agent's static RLObservationKey
## variables (and Arrays of them). The editor traces networks from it; a session checks that what the agent writes
## matches it (observation.undeclared, runtime_cs/Observations/ObservationCheck.cs). It also keeps where each key comes
## from (sources: the agent script's variable, or the sensor), which the network view shows on its inputs.
##
## The order is the sensors' in tree order, then the agent's keys in the order its scripts declare them (a base
## script's first). The written vector follows the order of the writes instead, which only running the game knows, so
## a declaration is compared with what is written as a set of names: equal sizes, the same value names, the same
## tensors with the same shapes. Tensors are network inputs of their own, which both specs order by name.
## [codeblock]
## func _declare(declaration: RLObservationDeclaration) -> void:
##     declaration.add(RLObservationKey.values(&"distance", ray_count, 0.0, 1.0))
## [/codeblock]

const SensorContract := preload("res://addons/godot_rl/runtime/sensors/sensor_contract.gd")
const SensorCollector := preload("res://addons/godot_rl/runtime/sensors/sensor_collector.gd")
const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")
const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")
const GameStatics := preload("res://addons/godot_rl/runtime/io/game_statics.gd")
const GameStatic := preload("res://addons/godot_rl/runtime/io/game_static.gd")
const ObservationSource := preload("res://addons/godot_rl/runtime/io/observation_source.gd")
const ScriptName := preload("res://addons/godot_rl/runtime/io/script_name.gd")

## One name per vector value, as the writer records them ("ray_cast_sensor/distance/3").
var names := PackedStringArray()
## Tensor keys' full names and shapes, in declaration order.
var tensor_names := PackedStringArray()
var tensor_shapes: Array[PackedInt32Array] = []
## The sensors below the agent that have no _rl_sensor_declare (their node paths).
var undeclared_sensors := PackedStringArray()
## The scripts whose keys could not be read (in the editor: a copy that does not compile).
var unread_scripts := PackedStringArray()
## Where the keys come from: one source per agent key (in declaration order), one per sensor and network input it
## writes. A key added outside a sensor and outside add_static_keys has none.
var sources: Array[ObservationSource] = []

var _prefix := ""
## The sensor being declared (add_sensor), whose keys are its own; null outside a sensor.
var _sensor: Node
## The agent's static variable being declared (add_static_keys), outside a sensor.
var _static: GameStatic


## The declaration of `agent`: its sensors in tree order, then its scripts' static keys.
static func of_agent(agent: Node) -> RLObservationDeclaration:
	var declaration := RLObservationDeclaration.new()
	for sensor in SensorCollector.sensors_below(agent):
		declaration.add_sensor(sensor)
	declaration.add_static_keys(agent.get_script())
	return declaration


## A key: a value key goes into the vector, a tensor key (RLObservationKey.tensor) is its own input.
func add(key: RLObservationKey) -> void:
	if key.is_tensor():
		add_tensor(key)
		return
	for component in key.size:
		names.append(_prefix + (String(key.name) if key.size == 1 else "%s/%d" % [key.name, component]))
	_add_source(RLInputs.VECTOR)


## A tensor key. One whose full name is not a key name is left out, as the writer refuses it.
func add_tensor(key: RLObservationKey) -> void:
	add_declared_tensor(String(key.name), key.shape)


## Every static RLObservationKey variable of `script` and of the game scripts it extends, a base script's first.
func add_static_keys(script: Script) -> void:
	for entry in GameStatics.entries_of(script, unread_scripts):
		if entry.value is RLObservationKey:
			_static = entry
			add(entry.value)
	_static = null


## Declares `sensor` (either language) under its name, as RLObservationWriter.add_sensor() writes it. A sensor without
## the declare method is listed in undeclared_sensors.
func add_sensor(sensor: Node) -> void:
	if not sensor.has_method(SensorContract.DECLARE):
		undeclared_sensors.append(_path_of(sensor))
		return
	var outer := _prefix
	var outer_sensor := _sensor
	_prefix = "%s%s/" % [_prefix, RLKeyName.segment_of(sensor.name)]
	_sensor = sensor
	var live := RunnableScripts.live(sensor)
	if live != null:
		live.call(SensorContract.DECLARE, self)
	else:
		unread_scripts.append(sensor.get_script().resource_path)
	RunnableScripts.release(live, sensor)
	_prefix = outer
	_sensor = outer_sensor


## Value names a C# sensor declares (SensorContract.Declaration.ADD_VALUES), one per value.
func add_declared(value_names: PackedStringArray) -> void:
	for value_name in value_names:
		names.append(_prefix + value_name)
	_add_source(RLInputs.VECTOR)


## A tensor a C# sensor declares (SensorContract.Declaration.ADD_TENSOR).
func add_declared_tensor(tensor_name: String, shape: PackedInt32Array) -> void:
	if not RLKeyName.is_valid_path(StringName(_prefix + tensor_name)):
		return
	tensor_names.append(_prefix + tensor_name)
	tensor_shapes.append(shape)
	_add_source(_prefix + tensor_name)


## Values in the packed vector.
func vector_size() -> int:
	return names.size()


## Floats in a row: the vector and every tensor.
func size() -> int:
	var total := names.size()
	for shape in tensor_shapes:
		var count := 1
		for dim in shape:
			count *= dim
		total += count
	return total


## The declaration in the agent core's observation_spec() form (SpecKeys.ObservationSpec), which C# reads, with the
## sensors and scripts it could not read (SensorContract.Declaration).
func to_spec() -> Dictionary:
	var tensors := []
	for i in tensor_names.size():
		tensors.append({
			SpecKeys.ObservationSpec.TENSOR_NAME: tensor_names[i],
			SpecKeys.ObservationSpec.TENSOR_SHAPE: tensor_shapes[i],
		})
	return {
		SpecKeys.ObservationSpec.SIZE: size(),
		SpecKeys.ObservationSpec.NAMES: names,
		SpecKeys.ObservationSpec.TENSORS: tensors,
		SensorContract.Declaration.UNDECLARED_SENSORS: undeclared_sensors,
		SensorContract.Declaration.UNREAD_SCRIPTS: unread_scripts,
		SensorContract.Declaration.SOURCES: sources.map(func(source: ObservationSource) -> Dictionary: return source.to_dict()),
	}


## The static RLObservationKey variables of `script` and the game scripts it extends (not the plugin's), and each key
## of a static Array of them, a base script's first, each in the order written. A script whose keys cannot be read is
## listed in unread_scripts.
func static_keys_of(script: Script) -> Array[RLObservationKey]:
	var keys: Array[RLObservationKey] = []
	for value: Variant in GameStatics.of(script, unread_scripts):
		if value is RLObservationKey:
			keys.append(value)
	return keys


## The source of a key just added to `input`: the sensor being declared (once per input), else the agent's variable.
func _add_source(input: String) -> void:
	var source: ObservationSource
	if _sensor != null:
		source = ObservationSource.sensor(input, ScriptName.of(_sensor.get_script()), String(_sensor.name))
		if sources.any(func(known: ObservationSource) -> bool: return known.equals(source)):
			return
	elif _static != null:
		source = ObservationSource.agent_key(input, ScriptName.of(_static.declared_by), _static.name)
	else:
		return
	sources.append(source)


static func _path_of(node: Node) -> String:
	return str(node.get_path()) if node.is_inside_tree() else String(node.name)
