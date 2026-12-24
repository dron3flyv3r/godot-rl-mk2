@tool
class_name RLRunNetworkCard
extends RLRunCard
## The network a run trains (RunNetworks) in a few lines, its weights, inputs and memory, with Show network, which opens
## the run's Network tab. Shown whenever the tab is listed.

const RLNetworkBrief := preload("res://addons/godot_rl/editor/network/network_brief.gd")
const RunNetworks := preload("res://addons/godot_rl/editor/runs/run_networks.gd")

var brief: RLNetworkBrief
var _context: RLEditorContext
var _entry: RLRunEntry


func title() -> String:
	return "Network"


func order() -> int:
	return 30


func is_relevant(entry: RLRunEntry) -> bool:
	return RunNetworks.has_network(entry)


func build_body(context: RLEditorContext) -> Control:
	_context = context
	brief = RLNetworkBrief.new(context)
	brief.show_requested.connect(_show_network)
	return brief


func show(entry: RLRunEntry) -> void:
	_entry = entry
	brief.show_document(RunNetworks.of(entry))


func _show_network() -> void:
	_context.show_run(_entry.run.run_path(), RLRunNetworkTab)
