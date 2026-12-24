@tool
extends RefCounted
## Makes the network view's NetworkDocument from what stores or traces a network: a model file's header (the canonical
## graph, its weights, the run's metadata and the network hash), a graph alone, or a trace of the behavior being edited.
## Each node's module path, stream and source come from its "info"; what the core's analysis adds (shapes, parameters,
## state) comes from NetworkInspection. A head the plugin added is grouped under the head it gives ("policy"), and the
## plugin's input preprocessing under PREPROCESSING. Preloaded, no class_name.

const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const RLNetworkProblem := preload("res://addons/godot_rl/editor/network/network_problem.gd")
const RLNetworkRename := preload("res://addons/godot_rl/editor/network/network_rename.gd")
const NetworkInspection := preload("res://addons/godot_rl/editor/network/network_inspection.gd")
const RLObservationSource := preload("res://addons/godot_rl/runtime/io/observation_source.gd")

## The module the plugin's input preprocessing is shown in.
const PREPROCESSING := "preprocessing"
## The plugin's own scripts (an algorithm's default network, MlpNetwork.cs) are no network script of the user's.
const PLUGIN_FOLDER := "res://addons/godot_rl/"


## The canonical graph JSON's keys.
class RLGraphKeys:
	const INPUTS := "inputs"
	const NODES := "nodes"
	const OUTPUTS := "outputs"
	const ID := "id"
	const OP := "op"
	const NAME := "name"
	const SHAPE := "shape"
	const HEAD := "head"
	const NODE := "node"
	const WEIGHTS := "weights"
	const COUNT := "count"
	const INFO := "info"
	const SHARING := "sharing"
	## Fields of a node that are not its settings.
	const STRUCTURE: Array[String] = ["id", "op", "inputs", "weights", "info"]


## A node's "info" (NodeInfo): where it sits in the network script.
class RLInfoKeys:
	const PATH := "path"
	const STREAM := "stream"
	const PART := "part"
	const FILE := "file"
	const LINE := "line"
	const HEAD_PART := "head"
	const PREPROCESSING_PART := "preprocessing"


## A trace of the edited behavior's network, as the editor's preview source answers it. An error follows the network
## contract's TRACE error form (code, message, path, file, line).
class RLTraceKeys:
	const GRAPH := "graph"
	## The network hash the run's model will have (signature.network), which the view shows for a trace.
	const HASH := "hash"
	const SCRIPT := "script"
	const DESCRIPTION := "description"
	const RENAMES := "renames"
	## Where each observation key was declared (RLObservationSource.to_dict() entries); no part of the graph or its hash.
	const SOURCES := "sources"
	## The action branches, as a model header lists them (name, kind, head, size).
	const ACTIONS := "actions"
	const FROM := "from"
	const TO := "to"
	const ERROR := "error"
	const CODE := "code"
	const MESSAGE := "message"
	const PATH := "path"
	const FILE := "file"
	const LINE := "line"


## The model's metadata and signature keys the view reads.
class RLModelKeys:
	const BEHAVIOR := "origin_behavior"
	const NETWORK_HASH := "network"


## path -> [the file's stamp when it was read, the document]
static var _file_cache := {}


## The network of the model file at `path`, read once per change of the file; null (with problems) when it cannot be
## read. A change is a new modified time or size. The modified time counts whole seconds, so a file read in the second
## it was written is read again next time (git's rule for racy timestamps): it may be written again in that second.
static func of_model_file(path: String, problems: Array[RLDiagnostic] = []) -> RLNetworkDocument:
	var stamp := _stamp_of(path)
	var cached: Array = _file_cache.get(path, [])
	if not cached.is_empty() and cached[0] == stamp:
		return cached[1]
	var model := RLModel.load_file(path, problems)
	if model == null:
		return null
	var document := of_model(model)
	var settled: bool = int(Time.get_unix_time_from_system()) > int(stamp[0])
	if settled:
		_file_cache[path] = [stamp, document]
	else:
		_file_cache.erase(path)
	return document


## [modified time in seconds, size in bytes].
static func _stamp_of(path: String) -> Array:
	var file := FileAccess.open(path, FileAccess.READ)
	return [FileAccess.get_modified_time(path), file.get_length() if file != null else -1]


static func of_model(model: RLModel) -> RLNetworkDocument:
	var header := model.header
	var document := of_graph(header.graph, header.branches())
	document.weight_count = header.weight_count
	document.behavior = String(header.metadata.get(RLModelKeys.BEHAVIOR, ""))
	var stored_hash := String(header.signature.get(RLModelKeys.NETWORK_HASH, ""))
	if not stored_hash.is_empty():
		document.network_hash = stored_hash
	return document


## The network of a canonical graph; `branches` name what the policy head gives.
static func of_graph(graph: Dictionary, branches: Array[RLActionBranch] = []) -> RLNetworkDocument:
	var document := RLNetworkDocument.new()
	document.branches = branches
	document.sharing = RLNetworkDocument.sharing_named(String(graph.get(RLGraphKeys.SHARING, "")))
	for input: Dictionary in graph.get(RLGraphKeys.INPUTS, []):
		document.add(_input(input))
	for entry: Dictionary in graph.get(RLGraphKeys.NODES, []):
		document.add(_node(entry))
	for output: Dictionary in graph.get(RLGraphKeys.OUTPUTS, []):
		document.outputs[String(output.get(RLGraphKeys.HEAD, ""))] = String(output.get(RLGraphKeys.NODE, ""))
	_group_heads(document)
	_analyze(document, graph)
	_name_script(document)
	return document


## The network a preview source traced for `behavior_name` (TraceKeys): the graph when the trace got that far, the
## error when it failed, the action branches the policy gives.
static func of_trace(answer: Dictionary, behavior_name := "") -> RLNetworkDocument:
	var branches: Array[RLActionBranch] = []
	for action: Dictionary in answer.get(RLTraceKeys.ACTIONS, []):
		branches.append(RLActionBranch.from_dict(action))
	var graph: Variant = answer.get(RLTraceKeys.GRAPH, {})
	if graph is String:
		graph = JSON.parse_string(graph) if not (graph as String).is_empty() else {}
	var document := of_graph(graph if graph is Dictionary else {}, branches)
	document.behavior = behavior_name
	document.description = String(answer.get(RLTraceKeys.DESCRIPTION, ""))
	var sources: Array[RLObservationSource] = []
	for entry: Dictionary in answer.get(RLTraceKeys.SOURCES, []):
		sources.append(RLObservationSource.from_dict(entry))
	add_sources(document, sources)
	var traced_hash := String(answer.get(RLTraceKeys.HASH, ""))
	if not traced_hash.is_empty():
		document.network_hash = traced_hash
	var script := String(answer.get(RLTraceKeys.SCRIPT, ""))
	if not script.is_empty():
		document.script_path = script
		document.title = title_of_script(script)
	for rename: Dictionary in answer.get(RLTraceKeys.RENAMES, []):
		document.renames.append(RLNetworkRename.make(String(rename.get(RLTraceKeys.FROM, "")), String(rename.get(RLTraceKeys.TO, ""))))
	var error: Dictionary = answer.get(RLTraceKeys.ERROR, {})
	if not error.is_empty():
		document.problem = RLNetworkProblem.make(StringName(error.get(RLTraceKeys.CODE, "")), String(error.get(RLTraceKeys.MESSAGE, "")),
				String(error.get(RLTraceKeys.PATH, "")), String(error.get(RLTraceKeys.FILE, "")), int(error.get(RLTraceKeys.LINE, 0)))
	return document


## Gives each input of `document` the sources of the keys it reads (by its observation key name).
static func add_sources(document: RLNetworkDocument, sources: Array[RLObservationSource]) -> void:
	for input in document.inputs():
		input.sources.assign(sources.filter(func(source: RLObservationSource) -> bool: return source.input == input.input_name))


## "ShooterNetwork" for res://shooter_network.gd and for ShooterNetwork.cs.
static func title_of_script(path: String) -> String:
	return path.get_file().get_basename().to_pascal_case()


static func _input(input: Dictionary) -> RLNetworkNode:
	var node := RLNetworkNode.new()
	node.part = RLNetworkNode.Part.INPUT
	node.id = String(input.get(RLGraphKeys.ID, ""))
	node.path = node.id
	node.input_name = String(input.get(RLGraphKeys.NAME, node.id))
	node.shape = _shape(input.get(RLGraphKeys.SHAPE, []))
	return node


static func _node(entry: Dictionary) -> RLNetworkNode:
	var node := RLNetworkNode.new()
	node.id = String(entry.get(RLGraphKeys.ID, ""))
	node.op = String(entry.get(RLGraphKeys.OP, ""))
	node.inputs = PackedStringArray(entry.get(RLGraphKeys.INPUTS, []))
	for key: String in entry:
		if not RLGraphKeys.STRUCTURE.has(key):
			node.settings[key] = entry[key]
	var weights: Dictionary = entry.get(RLGraphKeys.WEIGHTS, {})
	for parameter: String in weights:
		node.weights[parameter] = int(weights[parameter].get(RLGraphKeys.COUNT, 0))
	if entry.has(RLGraphKeys.INFO):
		_place_by_info(node, entry[RLGraphKeys.INFO])
	else:
		node.part = RLNetworkNode.Part.BODY
		node.path = node.id
	return node


static func _place_by_info(node: RLNetworkNode, info: Dictionary) -> void:
	node.path = String(info.get(RLInfoKeys.PATH, node.id))
	node.stream = String(info.get(RLInfoKeys.STREAM, ""))
	node.source_file = String(info.get(RLInfoKeys.FILE, ""))
	node.source_line = int(info.get(RLInfoKeys.LINE, 0))
	match String(info.get(RLInfoKeys.PART, "")):
		RLInfoKeys.HEAD_PART:
			node.part = RLNetworkNode.Part.HEAD
		RLInfoKeys.PREPROCESSING_PART:
			node.part = RLNetworkNode.Part.PREPROCESSING
			node.path = PREPROCESSING + RLNetworkNode.PATH_SEPARATOR + node.id
		_:
			node.part = RLNetworkNode.Part.BODY


## Every head node goes under the head it gives: "policy.policy_move" for a policy of several nodes, "value" for a head
## of one node.
static func _group_heads(document: RLNetworkDocument) -> void:
	for head: String in document.outputs:
		var members: Array[RLNetworkNode] = []
		var pending: Array[String] = [document.outputs[head]]
		while not pending.is_empty():
			var node := document.node(pending.pop_back())
			if node == null or node.part != RLNetworkNode.Part.HEAD or members.has(node):
				continue
			members.append(node)
			pending.append_array(Array(node.inputs))
		for member in members:
			member.path = head if members.size() == 1 else head + RLNetworkNode.PATH_SEPARATOR + member.id


static func _analyze(document: RLNetworkDocument, graph: Dictionary) -> void:
	for node in document.nodes:
		if not node.weights.is_empty():
			node.parameters = node.weights.values().reduce(func(sum: int, count: int) -> int: return sum + count, 0)
	if graph.is_empty():
		return
	var answer := NetworkInspection.analyze(graph)
	var described: Dictionary = answer.get(NetworkInspection.RLKeys.NODES, {})
	for node in document.nodes:
		var facts: Dictionary = described.get(node.id, {})
		if facts.is_empty():
			continue
		node.layer = String(facts.get(NetworkInspection.RLKeys.LAYER, ""))
		node.summary = String(facts.get(NetworkInspection.RLKeys.SUMMARY, ""))
		node.shape = _shape(facts.get(NetworkInspection.RLKeys.SHAPE, []))
		node.state_size = int(facts.get(NetworkInspection.RLKeys.STATE, 0))
		var shapes: Dictionary = facts.get(NetworkInspection.RLKeys.WEIGHTS, {})
		for parameter: String in shapes:
			node.weight_shapes[parameter] = _shape(shapes[parameter])
		if node.parameters < 0:
			node.parameters = int(facts.get(NetworkInspection.RLKeys.PARAMETERS, 0))
	document.network_hash = String(answer.get(NetworkInspection.RLKeys.HASH, ""))
	for problem: Dictionary in answer.get(NetworkInspection.RLKeys.PROBLEMS, []):
		var diagnostic := RLDiagnostic.from_dict(problem)
		if diagnostic.severity == RLDiagnostic.RLSeverity.ERROR and document.problem == null:
			document.problem = _problem_at(document, diagnostic)


## The analysis names a node by its graph path ("nodes.actor_eyes_layers_2"): the problem names the layer's module path
## and the line that made it.
static func _problem_at(document: RLNetworkDocument, diagnostic: RLDiagnostic) -> RLNetworkProblem:
	var node := document.node(diagnostic.path.trim_prefix(RLGraphKeys.NODES + RLNetworkNode.PATH_SEPARATOR).get_slice(RLNetworkNode.PATH_SEPARATOR, 0))
	if node == null:
		return RLNetworkProblem.make(diagnostic.code, diagnostic.message, diagnostic.path)
	return RLNetworkProblem.make(diagnostic.code, diagnostic.message, node.path, node.source_file, node.source_line)


## The script the network's own forward() and modules were written in: the source of a top-level node (a module made
## in _build(), an op of forward()), else of the first node that has one. None for the plugin's own networks.
static func _name_script(document: RLNetworkDocument) -> void:
	var first := ""
	var top_level := ""
	for node in document.nodes:
		if node.part != RLNetworkNode.Part.BODY or not node.has_source() or node.source_file.begins_with(PLUGIN_FOLDER):
			continue
		if first.is_empty():
			first = node.source_file
		if node.module_paths().is_empty():
			top_level = node.source_file
			break
	var found := top_level if not top_level.is_empty() else first
	if found.is_empty():
		return
	document.script_path = found
	document.title = title_of_script(found)


static func _shape(dims: Variant) -> PackedInt32Array:
	var shape := PackedInt32Array()
	for dim: Variant in dims:
		shape.append(int(dim))
	return shape
