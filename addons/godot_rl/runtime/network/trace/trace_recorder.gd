@tool
extends RefCounted
## Records one stream of a GDScript network's trace (network_contract.gd TRACE): one node per layer call and op, in
## call order, as the canonical node JSON NetworkGraph reads ("id", "op", the settings fields, "inputs", "info"). The
## first problem makes the answer an "error"; recording goes on with stand-in values so the script runs to its end.
## Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/network/network_contract.gd")
const RLKeys := RLContract.RLKeys
const RLSource := preload("res://addons/godot_rl/runtime/network/trace/trace_source.gd")
const ModuleTree := preload("res://addons/godot_rl/runtime/network/trace/module_tree.gd")

## The codes below are described where C# declares them (TraceCodes, NetworkGraph); this recorder reports them too.
const DATA_BRANCH := &"network.data_branch"
const NO_ACTION := &"network.no_action"
const NOT_TRACED := &"network.not_traced"
const BAD_NODE := &"network.bad_node"
const LAYER_CALLED_TWICE := &"network.layer_called_twice"
const SCRIPT_ERROR := &"network.script_error"
## Error: A GDScript network was traced in a build that tracks no script call stacks (a release export), which naming its ops needs.
## Fix: Turn on debug/settings/gdscript/always_track_call_stacks in the Project Settings of the build that trains, or train from the editor or a debug export.
const NO_CALL_STACK := &"network.no_call_stack"

const MAP_OP := &"map"
const BINARY_OP := &"binary"
const CONCAT_OP := &"concat"
const FLATTEN_OP := &"flatten"
const SHARED_STREAM := "shared"
const ACTOR_STREAM := "actor"

## The texts of the script errors a traced value used as a number or a condition gives (operators, conversions).
const DATA_BRANCH_ERRORS: Array[String] = ["Invalid operands 'Object'", "and 'Object' in operator", "Nonexistent 'float' constructor",
	"Nonexistent 'int' constructor", "Nonexistent 'bool' constructor", "from Object to"]
## The text of the script error a GDScript number function (abs, clamp, max, ...) gives for an argument it cannot take.
## GDScript does not say which type it got, so it stays a script error; the hint below names the fix for a traced value.
const NUMBER_FUNCTION_ERROR := "Error calling utility function"
const NUMBER_FUNCTION_HINT := "A traced value cannot go into a GDScript number function: call its RLTensor method instead (x.abs(), x.clamp(low, high), x.maximum(y), x.exp())."

var stream: String
## Where a problem with no line of its own points: the network's script.
var script_path := ""
## The branch group of this stream's nodes, as NetworkGraph writes it (shared, actor, critic); the C# tracer sets the
## final one from the heads that reach each node.
var branch: String
var _inputs: Array[Dictionary] = []
var _read := {}
var _nodes: Array[Dictionary] = []
var _expected_inputs := {}
var _called := {}
var _op_counts := {}
var _error := {}
var _closed := false


func _init(request: Dictionary) -> void:
	stream = String(request.get(RLKeys.STREAM, ""))
	branch = _branch_of(stream)
	for entry: Dictionary in request.get(RLKeys.INPUTS, []):
		_inputs.append(entry)
	if request.get(RLKeys.HAS_ACTION, false) and not has_input(RLInputs.ACTION):
		_inputs.append({RLKeys.ID: String(RLInputs.ACTION)})


## The streams the plugin names: "shared" is the shared group's, "actor" the actor's, any other a critic's.
static func _branch_of(name: String) -> String:
	return "shared" if name == SHARED_STREAM else "actor" if name == ACTOR_STREAM else "critic"


func has_input(id: StringName) -> bool:
	return _inputs.any(func(entry: Dictionary) -> bool: return StringName(entry[RLKeys.ID]) == id)


## Every observation input (the vector first, then each tensor in name order), not the action.
func observation_ids() -> Array[StringName]:
	var ids: Array[StringName] = []
	for entry in _inputs:
		if StringName(entry[RLKeys.ID]) != RLInputs.ACTION:
			ids.append(StringName(entry[RLKeys.ID]))
	return ids


## The shape of the input `id` in this stream, without reading it.
func input_shape(id: StringName) -> PackedInt32Array:
	for entry in _inputs:
		if StringName(entry[RLKeys.ID]) == id:
			return PackedInt32Array(entry.get(RLKeys.SHAPE, []))
	return PackedInt32Array()


## The shape a graph input has in this stream; empty for a recorded node (GDScript records, C# works out shapes).
func shape_of(value: RLTensor) -> PackedInt32Array:
	for entry in _inputs:
		if owns(value) and String(entry[RLKeys.ID]) == value._node:
			return PackedInt32Array(entry.get(RLKeys.SHAPE, []))
	return PackedInt32Array()


## The value of a graph input; reading it lists it in the answer's "inputs_read".
func input(id: StringName, missing_code: StringName = BAD_NODE) -> RLTensor:
	if not has_input(id):
		var known := _inputs.map(func(entry: Dictionary) -> String: return String(entry[RLKeys.ID]))
		fail(missing_code, "", "The %s stream has no input '%s' (it has %s)." % [stream, id, ", ".join(known)], RLSource.caller())
		return stand_in()
	_read[id] = true
	return _tensor(String(id))


## The value of the observation a key names: the input of that name (the agent's key), else the one input written
## under a sensor's name ("radar_sensor/radar" for the key "radar"); several are network.bad_node.
func input_of_key(key: StringName) -> RLTensor:
	var written := observation_ids().filter(func(id: StringName) -> bool: return id == key or String(id).ends_with("/" + key))
	if written.size() <= 1 or written.has(key):
		return input(written[0] if written.size() == 1 else key)
	fail(BAD_NODE, "", "Several sensors write the tensor '%s' (%s): read them with observations(), or name their keys apart." % [key, ", ".join(PackedStringArray(written))], RLSource.caller())
	return stand_in()


## One node of `layer` reading `x`, at the layer's path.
func layer(module: RLLayer, x: RLTensor) -> RLTensor:
	var source := RLSource.caller()
	if not is_same(module._rl_recorder, self) or _closed:
		fail(NOT_TRACED, module._rl_path, "A layer was used that the trace did not find: make layers in _build() and keep them in variables.", source)
		return stand_in()
	if not owns(x):
		fail(NOT_TRACED, module._rl_path, "The layer '%s' got a value that is not from this trace (null, or made elsewhere)." % module._rl_path, source)
		return stand_in()
	if _called.has(module.get_instance_id()):
		fail(LAYER_CALLED_TWICE, module._rl_path, "The layer '%s' was called twice in the %s stream." % [module._rl_path, stream], source)
		return stand_in()
	_called[module.get_instance_id()] = true
	var value := _record(module._rl_path, module._rl_op(), module._rl_settings(), [x], module._rl_source)
	if not module.expected_input.is_empty():
		_expected_inputs[value._node] = Array(module.expected_input)
	return value


## One map node: `settings.op` applied to every value of `x`, with the arguments `settings` holds (a clamp's bounds).
func map(settings: RLMap, x: RLTensor) -> RLTensor:
	if settings.op == null:
		fail(BAD_NODE, "", "A map op needs an op (such as RLOp.ABS); it got null.")
		return stand_in()
	return _op(settings.op.id, MAP_OP, settings._rl_settings(), [x])


## One binary node of `a` and `b`.
func binary(op: RLOpKind, a: RLTensor, b: RLTensor) -> RLTensor:
	return _op(RLOpKind.id_of(op), BINARY_OP, {"fn": String(RLOpKind.id_of(op))}, [a, b])


## One concat node joining `parts` along their last axis.
func concat(parts: Array[RLTensor]) -> RLTensor:
	return _op(CONCAT_OP, CONCAT_OP, {}, parts)


## One flatten node: the values of `x` as one row.
func flatten(x: RLTensor) -> RLTensor:
	return _op(FLATTEN_OP, FLATTEN_OP, {}, [x])


## Whether `value` is a value of this trace.
func owns(value: RLTensor) -> bool:
	return value != null and is_same(value._recorder, self)


## Keeps the first problem; the answer is then an error.
func fail(code: StringName, path: String, message: String, source := {}) -> void:
	if not _error.is_empty():
		return
	_error = {RLKeys.CODE: String(code), RLKeys.PATH: path, RLKeys.MESSAGE: message, RLKeys.FILE: script_path, RLKeys.LINE: 0}
	_error.merge(source, true)


## A value for the script to go on with after a problem; it is never part of an answer.
func stand_in() -> RLTensor:
	return _tensor("")


## The trace's answer (network_contract.gd TRACE): the nodes, the inputs read, and the features or the heads, or the error.
## A script error comes first: the other problems are usually its effect (a null where a value was expected).
func answer(features: RLTensor, heads: RLHeadMap, renames: Array[RLRename], script_error: Dictionary) -> Dictionary:
	if not script_error.is_empty():
		_error = {}
		var text: String = script_error["message"]
		var code := DATA_BRANCH if _is_data_branch(text) else SCRIPT_ERROR
		var message := "%s (in %s)" % [text, script_error["function"]]
		if text.contains(NUMBER_FUNCTION_ERROR):
			message += " " + NUMBER_FUNCTION_HINT
		fail(code, "", message, {RLKeys.FILE: script_error["file"], RLKeys.LINE: script_error["line"]})
	var head_ids: Variant = null
	if heads != null:
		head_ids = {}
		var values := heads.by_name()
		for head: StringName in values:
			if not owns(values[head]):
				fail(NOT_TRACED, "", "The head '%s' from _heads() is not a value of this trace." % head)
			else:
				head_ids[String(head)] = values[head]._node
	elif not owns(features):
		fail(NOT_TRACED, "", "forward() returned no value of this trace (null, or a value made elsewhere).")
	var moves: Array[Dictionary] = []
	for rename in renames:
		if rename == null or rename.module == null or not is_same(rename.module._rl_recorder, self):
			fail(NOT_TRACED, "", "A rename from '%s' names a module the trace did not find." % (rename.old_path if rename else ""))
		else:
			moves.append({RLKeys.FROM: rename.old_path, RLKeys.TO: rename.module._rl_path})
	if not _error.is_empty():
		return {RLKeys.ERROR: _error}
	var features_id: Variant = null
	if heads == null:
		features_id = features._node
	return {
		RLKeys.INPUTS_READ: _inputs_read(),
		RLKeys.NODES: _nodes,
		RLKeys.FEATURES: features_id,
		RLKeys.HEADS: head_ids,
		RLKeys.RENAMES: moves,
		RLKeys.EXPECTED_INPUTS: _expected_inputs,
	}


## Ends the trace: its modules and values stop recording.
func close() -> void:
	_closed = true


static func _is_data_branch(message: String) -> bool:
	return DATA_BRANCH_ERRORS.any(func(text: String) -> bool: return message.contains(text))


## The node id of a path in this stream (NetworkGraph.IdFor: '.' and '/' become '_').
func id_of(path: String) -> String:
	return (stream + "." + path).replace(".", "_").replace("/", "_")


func _op(name: StringName, op: StringName, fields: Dictionary, parts: Array) -> RLTensor:
	var site := RLSource.op_site(self)
	if site.has(RLSource.NOT_A_FIELD):
		fail(NOT_TRACED, site[RLKeys.PATH], "A module whose forward() recorded the %s op was called but is no variable of the network (or of its modules): make it in _build() and keep it in a variable." % name, _location(site))
		return stand_in()
	for part: RLTensor in parts:
		if not owns(part) or _closed:
			fail(NOT_TRACED, site[RLKeys.PATH], "The %s op got a value that is not from this trace (null, or made elsewhere)." % name, _location(site))
			return stand_in()
	var scope: String = site[RLKeys.PATH]
	var counter := scope + "|" + name
	var k: int = _op_counts.get(counter, 0)
	_op_counts[counter] = k + 1
	return _record(ModuleTree.join(scope, "%s_%d" % [name, k]), op, fields, parts, _location(site))


func _record(path: String, op: StringName, fields: Dictionary, parts: Array, source: Dictionary) -> RLTensor:
	var node := {RLKeys.ID: id_of(path), "op": String(op)}
	node.merge(fields)
	if not parts.is_empty():
		node["inputs"] = parts.map(func(part: RLTensor) -> String: return part._node)
	var info := {"path": path, "stream": stream, "part": "body", "branch": branch}
	info.merge(source)
	node["info"] = info
	_nodes.append(node)
	return _tensor(node[RLKeys.ID])


func _tensor(node: String) -> RLTensor:
	var value := RLTensor.new()
	value._node = node
	value._recorder = self
	return value


func _inputs_read() -> Array[String]:
	var ids: Array[String] = []
	for entry in _inputs:
		if _read.has(StringName(entry[RLKeys.ID])):
			ids.append(String(entry[RLKeys.ID]))
	return ids


static func _location(site: Dictionary) -> Dictionary:
	return {RLKeys.FILE: site[RLKeys.FILE], RLKeys.LINE: site[RLKeys.LINE]} if site.has(RLKeys.FILE) else {}
