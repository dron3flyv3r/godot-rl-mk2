@tool
class_name RLModelNetworkTab
extends RLModelTab
## The Network tab of a model: the network the model file holds, in the shared network view. focus(path) selects the
## layer at that module path.

const RLNetworkView := preload("res://addons/godot_rl/editor/network/network_view.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")

var view: RLNetworkView


func title() -> String:
	return "Network"


func order() -> int:
	return 20


func build(context: RLEditorContext) -> Control:
	view = RLNetworkView.new(context)
	return view


func show(details: RLModelDetails) -> void:
	var document := NetworkReader.of_model_file(details.entry.path)
	if document != null and document != view.document:
		view.show_document(document)


func focus(target: Variant) -> void:
	if target is String:
		view.select_path(target)
