@tool
class_name RLRunNetworkTab
extends RLRunTab
## The Network tab of a run: the network the run trains, read from its model file, in the shared network view. Listed
## once the run has saved a model. focus(path) selects the layer at that module path.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const NetworkView := preload("res://addons/godot_rl/editor/network/network_view.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")

var view: NetworkView


func title() -> String:
	return "Network"


func order() -> int:
	return 35


func is_relevant(entry: RunEntry) -> bool:
	return entry != null and FileAccess.file_exists(entry.run.of(RunFolder.MODEL))


func build(context: RLEditorContext, _runs: RunSet) -> Control:
	view = NetworkView.new(context)
	return view


## A model saved again while the run trains has the same network: the view keeps what the user opened and selected.
func show(entry: RunEntry) -> void:
	var document := NetworkReader.of_model_file(entry.run.of(RunFolder.MODEL))
	if document == null or document == view.document:
		return
	if view.document != null and view.document.network_hash == document.network_hash and view.document.behavior == document.behavior:
		return
	view.show_document(document)


func focus(target: Variant) -> void:
	if target is String:
		view.select_path(target)
