@tool
extends RefCounted
## The network a run trains, as its Network tab and its Overview card show it: the whole graph (actor and critic) that
## run.json, or the live status of a training run, stores from the run's start (RLRunNetwork), with the action branches
## of the run's model once it saved one; for a run from before graphs were stored, its model file's network. A document
## is made once per run and network. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")
const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")

## run path -> the document made from its stored graph
static var _stored := {}


static func has_network(entry: RLRunEntry) -> bool:
	return entry != null and (not _stored_network(entry).graph.is_empty() or FileAccess.file_exists(_model_path(entry)))


## The run's network; null when it has none yet.
static func of(entry: RLRunEntry) -> RLNetworkDocument:
	var stored := _stored_network(entry)
	var model := NetworkReader.of_model_file(_model_path(entry)) if FileAccess.file_exists(_model_path(entry)) else null
	if stored.graph.is_empty():
		return model
	var key := entry.run.run_path()
	var cached: RLNetworkDocument = _stored.get(key)
	if cached != null and cached.network_hash == stored.network_hash and (model == null or cached.branches == model.branches):
		return cached
	var document := NetworkReader.of_graph(stored.graph, model.branches if model != null else ([] as Array[RLActionBranch]))
	document.behavior = model.behavior if model != null and not model.behavior.is_empty() else entry.run.behavior
	if not stored.network_hash.is_empty():
		document.network_hash = stored.network_hash
	_stored[key] = document
	return document


static func _stored_network(entry: RLRunEntry) -> RLRunNetwork:
	return entry.section(RLRunNetwork)


static func _model_path(entry: RLRunEntry) -> String:
	return entry.run.of(RLRunFolder.MODEL)
