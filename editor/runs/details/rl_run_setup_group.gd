@tool
class_name RLRunSetupGroup
extends RLRunDetailGroup
## How a run was set up: its algorithm, the summary rows its algorithm wrote (each algorithm and optimizer kind picks
## its own, so a new one shows with no edit here), its network and its seed.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const NetworkSummary := preload("res://addons/godot_rl/editor/runs/network_summary.gd")

const UNKNOWN := "-"

var _network_of := {}


func title() -> String:
	return "Setup"


func order() -> int:
	return 10


func follows_live_run() -> bool:
	return false


func fill(_context: RLEditorContext, entry: RunEntry) -> void:
	var description := entry.description()
	grid.clear_rows()
	set_or_remove("Algorithm", description.algorithm_label)
	for caption: String in description.algorithm_summary:
		set_or_remove(caption, description.algorithm_summary[caption])
	set_or_remove("Network", _network_text(entry))
	grid.set_value("Seed", str(description.seed) if description.seed != null else UNKNOWN)


func _network_text(entry: RunEntry) -> String:
	if not _network_of.has(entry.key()):
		var model := entry.run.of(RunFolder.MODEL)
		if not FileAccess.file_exists(model):
			return ""
		_network_of[entry.key()] = NetworkSummary.of_file(model)
	return _network_of[entry.key()]
