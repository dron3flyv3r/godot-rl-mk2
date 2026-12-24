@tool
class_name RLRunNetworkTab
extends RLRunTab
## The Network tab of a run: the network the run trains (RunNetworks), in the shared network view. Listed from the run's
## start, or for a run from before graphs were stored once it saved a model. focus(path) selects the layer at that
## module path.

const RLNetworkView := preload("res://addons/godot_rl/editor/network/network_view.gd")
const RunNetworks := preload("res://addons/godot_rl/editor/runs/run_networks.gd")

var view: RLNetworkView


func title() -> String:
	return "Network"


func order() -> int:
	return 35


func is_relevant(entry: RLRunEntry) -> bool:
	return RunNetworks.has_network(entry)


func build(context: RLEditorContext, _runs: RLRunSet) -> Control:
	view = RLNetworkView.new(context)
	return view


## A model saved again while the run trains has the same network: the view keeps what the user opened and selected.
func show(entry: RLRunEntry) -> void:
	var document := RunNetworks.of(entry)
	if document == null or document == view.document:
		return
	if view.document != null and view.document.network_hash == document.network_hash and view.document.behavior == document.behavior:
		return
	view.show_document(document)


func focus(target: Variant) -> void:
	if target is String:
		view.select_path(target)
