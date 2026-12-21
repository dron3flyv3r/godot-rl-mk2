@tool
extends RefCounted
## Makes the network view's NetworkDocument from what stores or traces a network: a model file's header (the canonical
## graph, its weights, the run's metadata and the network hash), a graph alone, or a trace of the behavior being edited.
## Each node's module path, stream and source come from its "info"; what the core's analysis adds (shapes, parameters,
## state) comes from NetworkInspection. A head the plugin added is grouped under the head it gives ("policy"), and the
## plugin's input preprocessing under PREPROCESSING. Preloaded, no class_name.

const NetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const NetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const NetworkProblem := preload("res://addons/godot_rl/editor/network/network_problem.gd")
const NetworkRename := preload("res://addons/godot_rl/editor/network/network_rename.gd")
const NetworkInspection := preload("res://addons/godot_rl/editor/network/network_inspection.gd")
const ObservationSource := preload("res://addons/godot_rl/runtime/io/observation_source.gd")

## The module the plugin's input preprocessing is shown in.
const PREPROCESSING := "preprocessing"
## The plugin's own scripts (an algorithm's default network, MlpNetwork.cs) are no network script of the user's.
const PLUGIN_FOLDER := "res://addons/godot_rl/"


## The canonical graph JSON's keys.
class GraphKeys:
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
class InfoKeys:
	const PATH := "path"
	const STREAM := "stream"
	const PART := "part"
	const FILE := "file"
	const LINE := "line"
	const HEAD_PART := "head"
	const PREPROCESSING_PART := "preprocessing"


## A trace of the edited behavior's network, as the editor's preview source answers it. An error follows the network
## contract's TRACE error form (code, message, path, file, line).
class TraceKeys:
	const GRAPH := "graph"
	## The network hash the run's model will have (signature.network), which the view shows for a trace.
	const HASH := "hash"
	const SCRIPT := "script"
	const DESCRIPTION := "description"
	const RENAMES := "renames"
	## Where each observation key was declared (ObservationSource.to_dict() entries); no part of the graph or its hash.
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
class ModelKeys:
	const BEHAVIOR := "origin_behavior"
	const NETWORK_HASH := "network"


## path -> [the file's stamp when it was read, the document]
static var _file_cache := {}


## The network of the model file at `path`, read once per change of the file; null (with problems) when it cannot be
## read. A change is a new modified time or size. The modified time counts whole seconds, so a file read in the second
## it was written is read again next time (git's rule for racy timestamps): it may be written again in that second.
static func of_model_file(path: String, problems: Array[RLDiagnostic] = []) -> NetworkDocument:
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


static func of_model(model: RLModel) -> NetworkDocument:
	var header := model.header
	var document := of_graph(header.graph, header.branches())
	document.weight_count = header.weight_count
	document.behavior = String(header.metadata.get(ModelKeys.BEHAVIOR, ""))
	var stored_hash := String(header.signature.get(ModelKeys.NETWORK_HASH, ""))
	if not stored_hash.is_empty():
		document.network_hash = stored_hash
	return document


## The network of a canonical graph; `branches` name what the policy head gives.
static func of_graph(graph: Dictionary, branches: Array[RLActionBranch] = []) -> NetworkDocument:
	var document := NetworkDocument.new()
	document.branches = branches
	document.sharing = NetworkDocument.sharing_named(String(graph.get(GraphKeys.SHARING, "")))
	for input: Dictionary in graph.get(GraphKeys.INPUTS, []):
		document.add(_input(input))
	for entry: Dictionary in graph.get(GraphKeys.NODES, []):
		document.add(_node(entry))
	for output: Dictionary in graph.get(GraphKeys.OUTPUTS, []):
		document.outputs[String(output.get(GraphKeys.HEAD, ""))] = String(output.get(GraphKeys.NODE, ""))
	_group_heads(document)
	_analyze(document, graph)
	_name_script(document)
	return document


## The network a preview source traced for `behavior_name` (TraceKeys): the graph when the trace got that far, the
## error when it failed, the action branches the policy gives.
static func of_trace(answer: Dictionary, behavior_name := "") -> NetworkDocument:
	var branches: Array[RLActionBranch] = []
	for action: Dictionary in answer.get(TraceKeys.ACTIONS, []):
		branches.append(RLActionBranch.from_dict(action))
	var graph: Variant = answer.get(TraceKeys.GRAPH, {})
	if graph is String:
		graph = JSON.parse_string(graph) if not (graph as String).is_empty() else {}
	var document := of_graph(graph if graph is Dictionary else {}, branches)
	document.behavior = behavior_name
	document.description = String(answer.get(TraceKeys.DESCRIPTION, ""))
	var sources: Array[ObservationSource] = []
	for entry: Dictionary in answer.get(TraceKeys.SOURCES, []):
		sources.append(ObservationSource.from_dict(entry))
	add_sources(document, sources)
	var traced_hash := String(answer.get(TraceKeys.HASH, ""))
	if not traced_hash.is_empty():
		document.network_hash = traced_hash
	var script := String(answer.get(TraceKeys.SCRIPT, ""))
	if not script.is_empty():
		document.script_path = script
		document.title = title_of_script(script)
	for rename: Dictionary in answer.get(TraceKeys.RENAMES, []):
		document.renames.append(NetworkRename.make(String(rename.get(TraceKeys.FROM, "")), String(rename.get(TraceKeys.TO, ""))))
	var error: Dictionary = answer.get(TraceKeys.ERROR, {})
	if not error.is_empty():
		document.problem = NetworkProblem.make(StringName(error.get(TraceKeys.CODE, "")), String(error.get(TraceKeys.MESSAGE, "")),
				String(error.get(TraceKeys.PATH, "")), String(error.get(TraceKeys.FILE, "")), int(error.get(TraceKeys.LINE, 0)))
	return document


## Gives each input of `document` the sources of the keys it reads (by its observation key name).
static func add_sources(document: NetworkDocument, sources: Array[ObservationSource]) -> void:
	for input in document.inputs():
		input.sources.assign(sources.filter(func(source: ObservationSource) -> bool: return source.input == input.input_name))


## "ShooterNetwork" for res://shooter_network.gd and for ShooterNetwork.cs.
static func title_of_script(path: String) -> String:
	return path.get_file().get_basename().to_pascal_case()


static func _input(input: Dictionary) -> NetworkNode:
	var node := NetworkNode.new()
	node.part = NetworkNode.Part.INPUT
	node.id = String(input.get(GraphKeys.ID, ""))
	node.path = node.id
	node.input_name = String(input.get(GraphKeys.NAME, node.id))
	node.shape = _shape(input.get(GraphKeys.SHAPE, []))
	return node


static func _node(entry: Dictionary) -> NetworkNode:
	var node := NetworkNode.new()
	node.id = String(entry.get(GraphKeys.ID, ""))
	node.op = String(entry.get(GraphKeys.OP, ""))
	node.inputs = PackedStringArray(entry.get(GraphKeys.INPUTS, []))
	for key: String in entry:
		if not GraphKeys.STRUCTURE.has(key):
			node.settings[key] = entry[key]
	var weights: Dictionary = entry.get(GraphKeys.WEIGHTS, {})
	for parameter: String in weights:
		node.weights[parameter] = int(weights[parameter].get(GraphKeys.COUNT, 0))
	if entry.has(GraphKeys.INFO):
		_place_by_info(node, entry[GraphKeys.INFO])
	else:
		node.part = NetworkNode.Part.BODY
		node.path = node.id
	return node


static func _place_by_info(node: NetworkNode, info: Dictionary) -> void:
	node.path = String(info.get(InfoKeys.PATH, node.id))
	node.stream = String(info.get(InfoKeys.STREAM, ""))
	node.source_file = String(info.get(InfoKeys.FILE, ""))
	node.source_line = int(info.get(InfoKeys.LINE, 0))
	match String(info.get(InfoKeys.PART, "")):
		InfoKeys.HEAD_PART:
			node.part = NetworkNode.Part.HEAD
		InfoKeys.PREPROCESSING_PART:
			node.part = NetworkNode.Part.PREPROCESSING
			node.path = PREPROCESSING + NetworkNode.PATH_SEPARATOR + node.id
		_:
			node.part = NetworkNode.Part.BODY


## Every head node goes under the head it gives: "policy.policy_move" for a policy of several nodes, "value" for a head
## of one node.
static func _group_heads(document: NetworkDocument) -> void:
	for head: String in document.outputs:
		var members: Array[NetworkNode] = []
		var pending: Array[String] = [document.outputs[head]]
		while not pending.is_empty():
			var node := document.node(pending.pop_back())
			if node == null or node.part != NetworkNode.Part.HEAD or members.has(node):
				continue
			members.append(node)
			pending.append_array(Array(node.inputs))
		for member in members:
			member.path = head if members.size() == 1 else head + NetworkNode.PATH_SEPARATOR + member.id


static func _analyze(document: NetworkDocument, graph: Dictionary) -> void:
	for node in document.nodes:
		if not node.weights.is_empty():
			node.parameters = node.weights.values().reduce(func(sum: int, count: int) -> int: return sum + count, 0)
	if graph.is_empty():
		return
	var answer := NetworkInspection.analyze(graph)
	var described: Dictionary = answer.get(NetworkInspection.Keys.NODES, {})
	for node in document.nodes:
		var facts: Dictionary = described.get(node.id, {})
		if facts.is_empty():
			continue
		node.layer = String(facts.get(NetworkInspection.Keys.LAYER, ""))
		node.summary = String(facts.get(NetworkInspection.Keys.SUMMARY, ""))
		node.shape = _shape(facts.get(NetworkInspection.Keys.SHAPE, []))
		node.state_size = int(facts.get(NetworkInspection.Keys.STATE, 0))
		var shapes: Dictionary = facts.get(NetworkInspection.Keys.WEIGHTS, {})
		for parameter: String in shapes:
			node.weight_shapes[parameter] = _shape(shapes[parameter])
		if node.parameters < 0:
			node.parameters = int(facts.get(NetworkInspection.Keys.PARAMETERS, 0))
	document.network_hash = String(answer.get(NetworkInspection.Keys.HASH, ""))
	for problem: Dictionary in answer.get(NetworkInspection.Keys.PROBLEMS, []):
		var diagnostic := RLDiagnostic.from_dict(problem)
		if diagnostic.severity == RLDiagnostic.Severity.ERROR and document.problem == null:
			document.problem = _problem_at(document, diagnostic)


## The analysis names a node by its graph path ("nodes.actor_eyes_layers_2"): the problem names the layer's module path
## and the line that made it.
static func _problem_at(document: NetworkDocument, diagnostic: RLDiagnostic) -> NetworkProblem:
	var node := document.node(diagnostic.path.trim_prefix(GraphKeys.NODES + NetworkNode.PATH_SEPARATOR).get_slice(NetworkNode.PATH_SEPARATOR, 0))
	if node == null:
		return NetworkProblem.make(diagnostic.code, diagnostic.message, diagnostic.path)
	return NetworkProblem.make(diagnostic.code, diagnostic.message, node.path, node.source_file, node.source_line)


## The script the network's own forward() and modules were written in: the source of a top-level node (a module made
## in _build(), an op of forward()), else of the first node that has one. None for the plugin's own networks.
static func _name_script(document: NetworkDocument) -> void:
	var first := ""
	var top_level := ""
	for node in document.nodes:
		if node.part != NetworkNode.Part.BODY or not node.has_source() or node.source_file.begins_with(PLUGIN_FOLDER):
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
