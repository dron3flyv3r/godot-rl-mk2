@tool
extends RefCounted
## How the network view, its cards and the network summaries word a network: shapes ("64×64×3"), counts, what each box
## says, sharing and memory. Preloaded, no class_name.

const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const RLModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")
const NetworkInspection := preload("res://addons/godot_rl/editor/network/network_inspection.gd")
const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")

const TIMES := "×"
const SEPARATOR := " · "
const UNKNOWN := "?"
const VARIABLE := "n"
const MODULE_PATH_SEPARATOR := " › "
## A module's box names at most this many kinds of layer before "…".
const MOST_KINDS := 3
const POLICY_HEAD := "policy"
## What is cut from a sensor's script name to word its kind: "RLRayCastSensor3D" is a "ray cast" sensor.
const SCRIPT_PREFIX := "RL"
const SENSOR_SUFFIXES: Array[String] = ["2d", "3d", "sensor"]

const RLObservationSource := preload("res://addons/godot_rl/runtime/io/observation_source.gd")


## The words of one box: its name in bold, what kind of thing it is, and a dim line under them.
class RLBoxWords:
	extends RefCounted
	var name := ""
	var kind := ""
	var detail := ""

	func whole() -> String:
		var first := name if kind.is_empty() else name + SEPARATOR + kind
		return first if detail.is_empty() else first + "\n" + detail


## "64×64×3"; "?" while unknown.
static func shape(dims: PackedInt32Array) -> String:
	if dims.is_empty():
		return UNKNOWN
	var parts := PackedStringArray()
	for dim in dims:
		parts.append(VARIABLE if dim == NetworkInspection.RLKeys.VARIABLE_DIM else str(dim))
	return TIMES.join(parts)


## "923,264"; "?" while unknown.
static func count(value: int) -> String:
	return NumberText.grouped(value) if value >= 0 else UNKNOWN


static func parameters(value: int) -> String:
	return "%s params" % count(value)


## Empty for a graph that does not say (one saved before graphs recorded it): the network card then has no row for it.
static func sharing(value: RLNetworkDocument.RLSharing) -> String:
	return ["Shared", "Separate", "Per head", ""][value]


## "Actor" for the stream "actor".
static func stream(name: String) -> String:
	return name.capitalize()


static func observations(document: RLNetworkDocument) -> String:
	return ", ".join(PackedStringArray(document.inputs().map(func(input: RLNetworkNode) -> String:
		return "%s %s" % [input.id, shape(input.shape)])))


static func memory(document: RLNetworkDocument) -> String:
	return "state %s per agent" % count(document.state_size()) if document.state_size() > 0 else "none"


## "139,013 weights · vector 12 · no memory": a network in one line.
static func brief(document: RLNetworkDocument) -> String:
	var parts := PackedStringArray(["%s weights" % count(document.weights())])
	if not document.inputs().is_empty():
		parts.append(observations(document))
	parts.append("memory: state %s" % count(document.state_size()) if document.state_size() > 0 else "no memory")
	return SEPARATOR.join(parts)


## "torso › ShooterNetwork": the modules a node sits in as `modules` groups them, innermost first, then the network.
static func inside(node: RLNetworkNode, modules: RLModuleGroup, document: RLNetworkDocument) -> String:
	var parts := PackedStringArray()
	var holding := modules.groups_holding(node)
	for i in range(holding.size() - 1, -1, -1):
		parts.append(holding[i].label())
	parts.append(document.title if not document.title.is_empty() else "the network")
	return MODULE_PATH_SEPARATOR.join(parts)


## Where an input's keys were declared: one agent key by its script and variable ("ShooterAgent.CAMERA"), one sensor by
## its node and kind ("Rays, a ray cast sensor"), else how many of each ("4 keys, 1 ray cast sensor").
static func sources(of: Array[RLObservationSource]) -> String:
	if of.size() == 1:
		var only := of[0]
		return "%s, %s" % [only.node, _a(sensor_kind(only.script_name))] if only.is_sensor() else "%s.%s" % [only.script_name, only.member]
	var parts := PackedStringArray()
	var keys := of.filter(func(declared: RLObservationSource) -> bool: return not declared.is_sensor()).size()
	if keys > 0:
		parts.append(_counted(keys, "key"))
	var sensors_by_kind := {}
	for declared in of:
		if declared.is_sensor():
			var kind := sensor_kind(declared.script_name)
			sensors_by_kind[kind] = int(sensors_by_kind.get(kind, 0)) + 1
	for kind: String in sensors_by_kind:
		parts.append(_counted(sensors_by_kind[kind], _sensor_noun(kind)))
	return ", ".join(parts)


## The kind of sensor a script name says, in words: "ray cast" for RLRayCastSensor3D, "lab sonar" for LabSonar2d.
static func sensor_kind(script_name: String) -> String:
	var name := script_name
	var unprefixed := script_name.trim_prefix(SCRIPT_PREFIX)
	if unprefixed != script_name and not unprefixed.is_empty() and unprefixed[0] == unprefixed[0].to_upper():
		name = unprefixed
	for suffix in SENSOR_SUFFIXES:
		if name.to_lower().ends_with(suffix):
			name = name.left(name.length() - suffix.length())
	return name.to_snake_case().replace("_", " ")


static func _sensor_noun(kind: String) -> String:
	return "sensor" if kind.is_empty() else kind + " sensor"


static func _a(kind: String) -> String:
	var noun := _sensor_noun(kind)
	return ("an " if "aeiou".contains(noun[0]) else "a ") + noun


static func _counted(amount: int, noun: String) -> String:
	return "%d %s%s" % [amount, noun, "" if amount == 1 else "s"]


## "shooter_network.gd:17".
static func source(file: String, line: int) -> String:
	return "%s:%d" % [file.get_file(), line]


static func of_node(node: RLNetworkNode, label: String, document: RLNetworkDocument) -> RLBoxWords:
	var words := RLBoxWords.new()
	if node.is_input():
		words.name = node.id
		words.kind = "input"
		words.detail = "%s values" % shape(node.shape) if node.shape.size() == 1 else shape(node.shape)
		if not node.sources.is_empty():
			words.detail += SEPARATOR + sources(node.sources)
		return words
	words.name = node.title()
	var kinds := PackedStringArray()
	if not node.activation().is_empty():
		kinds.append(node.activation())
	if label != node.title() and not _is_op_name(node, label):
		kinds.append(label)
	words.kind = SEPARATOR.join(kinds)
	words.detail = _detail(node, document)
	return words


static func of_group(group: RLModuleGroup, document: RLNetworkDocument) -> RLBoxWords:
	var words := RLBoxWords.new()
	words.name = group.label()
	words.kind = _head_kind(group, document) if group.path == POLICY_HEAD and group.is_added() else _layer_kinds(group)
	var output := group.output()
	var parts := PackedStringArray([shape(output.shape) if output != null else UNKNOWN, parameters(group.parameters())])
	if group.state_size() > 0:
		parts.append("state %s" % count(group.state_size()))
	words.detail = SEPARATOR.join(parts)
	return words


## The input shapes a node reads and where from: "7212 from concat" / "7200 from eyes, 12 from vector".
static func inputs_of(node: RLNetworkNode, document: RLNetworkDocument) -> String:
	var parts := PackedStringArray()
	for id in node.inputs:
		var from := document.node(id)
		if from != null:
			parts.append("%s from %s" % [shape(from.shape), _reference(from)])
	return ", ".join(parts)


## "923,264 · weight 7212 × 128, bias 128": a node's parameters, each one's shape where the analysis found it, else its
## count where the model file says.
static func parameters_of(node: RLNetworkNode) -> String:
	var text := count(node.parameters)
	var parts := PackedStringArray()
	for parameter: String in node.weight_shapes:
		parts.append("%s %s" % [parameter, (" %s " % TIMES).join(Array(node.weight_shapes[parameter]).map(str))])
	if parts.is_empty() and node.weights.size() > 1:
		for parameter: String in node.weights:
			parts.append("%s %s" % [parameter, count(node.weights[parameter])])
	return text if parts.is_empty() else text + SEPARATOR + ", ".join(parts)


static func _detail(node: RLNetworkNode, document: RLNetworkDocument) -> String:
	if node.inputs.size() > 1 and node.parameters <= 0:
		var shapes := PackedStringArray()
		for id in node.inputs:
			var from := document.node(id)
			shapes.append(shape(from.shape) if from != null else UNKNOWN)
		return "%s → %s" % [" + ".join(shapes), shape(node.shape)]
	var parts := PackedStringArray([shape(node.shape)])
	if node.parameters > 0:
		parts.append(parameters(node.parameters))
	if node.state_size > 0:
		parts.append("state %s" % count(node.state_size))
	return SEPARATOR.join(parts)


## How a node is named where another reads it: its module path, or for an op of forward() what it is ("concat").
static func _reference(node: RLNetworkNode) -> String:
	return node.title() if _is_op_name(node, node.path) else node.path


## "concat_0" is the name the trace gave an op of forward(); it says nothing beside "concat".
static func _is_op_name(node: RLNetworkNode, label: String) -> bool:
	var counter := label.trim_prefix(node.title() + "_")
	return counter != label and counter.is_valid_int()


## "conv2d ×2, relu ×2, flatten": the kinds of layer inside a module, in order.
static func _layer_kinds(group: RLModuleGroup) -> String:
	var counts := {}
	for node in group.nodes():
		var kind := node.op if node.settings.is_empty() or not node.settings.has(RLNetworkNode.FUNCTION_SETTING) else node.title()
		counts[kind] = int(counts.get(kind, 0)) + 1
	var parts := PackedStringArray()
	for kind: String in counts:
		if parts.size() == MOST_KINDS:
			parts.append("…")
			break
		parts.append(kind if counts[kind] == 1 else "%s %s%d" % [kind, TIMES, counts[kind]])
	return ", ".join(parts)


## "gaussian 2" for one action branch, "3 branches" for more.
static func _head_kind(group: RLModuleGroup, document: RLNetworkDocument) -> String:
	if document.branches.size() == 1:
		return "%s %d" % [document.branches[0].head, document.branches[0].size]
	return "%d branches" % document.branches.size() if document.branches.size() > 1 else _layer_kinds(group)
