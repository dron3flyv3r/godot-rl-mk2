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
const RLSensorCollector := preload("res://addons/godot_rl/runtime/sensors/sensor_collector.gd")
const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")
const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")
const GameStatics := preload("res://addons/godot_rl/runtime/io/game_statics.gd")
const RLGameStatic := preload("res://addons/godot_rl/runtime/io/game_static.gd")
const RLObservationSource := preload("res://addons/godot_rl/runtime/io/observation_source.gd")
const ScriptName := preload("res://addons/godot_rl/runtime/io/script_name.gd")

## One name for each number the agent will write into the packed vector, such as `rays/distance/3`.
var names := PackedStringArray()
## The full names of the tensors, in declaration order.
var tensor_names := PackedStringArray()
## The shape of each of `tensor_names`.
var tensor_shapes: Array[PackedInt32Array] = []
## Whether each of `tensor_names` is an image, 1 or 0.
var tensor_is_image := PackedByteArray()
## The node paths of sensors that cannot declare what they write (they have no `_rl_sensor_declare`).
var undeclared_sensors := PackedStringArray()
## Scripts whose keys could not be read; in the editor, a script that does not compile.
var unread_scripts := PackedStringArray()
# docs: internal
## Where the keys come from: one source per agent key (in declaration order), one per sensor and network input it
## writes. A key added outside a sensor and outside add_static_keys has none.
var sources: Array[RLObservationSource] = []

var _prefix := ""
## The sensor being declared (add_sensor), whose keys are its own; null outside a sensor.
var _sensor: Node
## The agent's static variable being declared (add_static_keys), outside a sensor.
var _static: RLGameStatic


## What an agent will write, read without running it: its sensors' declarations in tree order, then its static keys.
static func of_agent(agent: Node) -> RLObservationDeclaration:
	var declaration := RLObservationDeclaration.new()
	for sensor in RLSensorCollector.sensors_below(agent):
		declaration.add_sensor(sensor)
	declaration.add_static_keys(agent.get_script())
	return declaration


## Declares a key: its numbers join the vector, or a tensor key becomes an input of its own.
func add(key: RLObservationKey) -> void:
	if key.is_tensor():
		add_tensor(key)
		return
	for component in key.size:
		names.append(_prefix + (String(key.name) if key.size == 1 else "%s/%d" % [key.name, component]))
	_add_source(RLInputs.VECTOR)


## Declares a tensor key. One whose name is not lowercase snake_case segments split by `/` is left out, as the writer refuses it.
func add_tensor(key: RLObservationKey) -> void:
	add_declared_tensor(String(key.name), key.shape, key.is_image)


## Declares every static RLObservationKey variable of a script, and each key of a static Array of them, the base scripts first.
func add_static_keys(script: Script) -> void:
	for entry in GameStatics.entries_of(script, unread_scripts):
		if entry.value is RLObservationKey:
			_static = entry
			add(entry.value)
	_static = null


## Declares what a sensor writes, under its node name. A sensor without a declare method is listed in `undeclared_sensors`.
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


# docs: internal
## Value names a C# sensor declares (SensorContract.RLDeclaration.ADD_VALUES), one per value.
func add_declared(value_names: PackedStringArray) -> void:
	for value_name in value_names:
		names.append(_prefix + value_name)
	_add_source(RLInputs.VECTOR)


# docs: internal
## A tensor a C# sensor declares (SensorContract.RLDeclaration.ADD_TENSOR).
func add_declared_tensor(tensor_name: String, shape: PackedInt32Array, is_image: bool) -> void:
	if not RLKeyName.is_valid_path(StringName(_prefix + tensor_name)):
		return
	tensor_names.append(_prefix + tensor_name)
	tensor_shapes.append(shape)
	tensor_is_image.append(int(is_image))
	_add_source(_prefix + tensor_name)


## How many numbers the packed vector has, without tensors.
func vector_size() -> int:
	return names.size()


## How many numbers a row has, tensors included.
func size() -> int:
	var total := names.size()
	for shape in tensor_shapes:
		var count := 1
		for dim in shape:
			count *= dim
		total += count
	return total


# docs: internal
## The declaration in the agent core's observation_spec() form (SpecKeys.RLObservationSpec), which C# reads, with the
## sensors and scripts it could not read (SensorContract.RLDeclaration).
func to_spec() -> Dictionary:
	var tensors := []
	for i in tensor_names.size():
		tensors.append({
			SpecKeys.RLObservationSpec.TENSOR_NAME: tensor_names[i],
			SpecKeys.RLObservationSpec.TENSOR_SHAPE: tensor_shapes[i],
			SpecKeys.RLObservationSpec.TENSOR_IS_IMAGE: bool(tensor_is_image[i]),
		})
	return {
		SpecKeys.RLObservationSpec.SIZE: size(),
		SpecKeys.RLObservationSpec.NAMES: names,
		SpecKeys.RLObservationSpec.TENSORS: tensors,
		SensorContract.RLDeclaration.UNDECLARED_SENSORS: undeclared_sensors,
		SensorContract.RLDeclaration.UNREAD_SCRIPTS: unread_scripts,
		SensorContract.RLDeclaration.SOURCES: sources.map(func(source: RLObservationSource) -> Dictionary: return source.to_dict()),
	}


# docs: internal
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
	var source: RLObservationSource
	if _sensor != null:
		source = RLObservationSource.sensor(input, ScriptName.of(_sensor.get_script()), String(_sensor.name))
		if sources.any(func(known: RLObservationSource) -> bool: return known.equals(source)):
			return
	elif _static != null:
		source = RLObservationSource.agent_key(input, ScriptName.of(_static.declared_by), _static.name)
	else:
		return
	sources.append(source)


static func _path_of(node: Node) -> String:
	return str(node.get_path()) if node.is_inside_tree() else String(node.name)
