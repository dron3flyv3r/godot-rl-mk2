@tool
class_name RLModelNetworkCard
extends RLModelCard
## The model's network in a few lines (its weights, inputs and memory), with Show network, which opens the model's
## Network tab.

const RLNetworkBrief := preload("res://addons/godot_rl/editor/network/network_brief.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")

var brief: RLNetworkBrief
var _context: RLEditorContext
var _path := ""


func title() -> String:
	return "Network"


func hint() -> String:
	return "read-only"


func row() -> int:
	return 2


func build_body(context: RLEditorContext) -> Control:
	_context = context
	brief = RLNetworkBrief.new(context)
	brief.show_requested.connect(func() -> void: _context.show_model(_path, RLModelNetworkTab))
	return brief


func show(details: RLModelDetails) -> void:
	_path = details.entry.path
	brief.show_document(NetworkReader.of_model_file(_path))
