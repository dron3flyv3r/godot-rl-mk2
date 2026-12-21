@tool
class_name RLRunNetworkCard
extends RLRunCard
## The network a run trains, in a few lines (its weights, inputs and memory, read from its model file), with Show
## network, which opens the run's Network tab. Shown once the run has saved a model.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const NetworkBrief := preload("res://addons/godot_rl/editor/network/network_brief.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")

var brief: NetworkBrief
var _context: RLEditorContext
var _entry: RunEntry


func title() -> String:
	return "Network"


func order() -> int:
	return 30


func is_relevant(entry: RunEntry) -> bool:
	return FileAccess.file_exists(entry.run.of(RunFolder.MODEL))


func build_body(context: RLEditorContext) -> Control:
	_context = context
	brief = NetworkBrief.new(context)
	brief.show_requested.connect(_show_network)
	return brief


func show(entry: RunEntry) -> void:
	_entry = entry
	brief.show_document(NetworkReader.of_model_file(entry.run.of(RunFolder.MODEL)))


func _show_network() -> void:
	_context.show_run(_entry.run.run_path(), RLRunNetworkTab)
