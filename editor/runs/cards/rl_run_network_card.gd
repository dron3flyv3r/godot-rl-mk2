@tool
class_name RLRunNetworkCard
extends RLRunCard
## The network a run trains, read from its model file: a chain from the observations through the layers to each action
## branch, and the number of weights. The same chips as the Models page's Network card. Shown once the run has saved a
## model.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const ModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")
const NetworkSummary := preload("res://addons/godot_rl/editor/models/network_summary.gd")
const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")
const NetworkChain := preload("res://addons/godot_rl/editor/runs/cards/network_chain.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

var chain: NetworkChain
var weights_label: Label
## Run key -> its model's ModelInfo: the network of a run does not change while it trains.
var _info_of := {}


func title() -> String:
	return "Network"


func order() -> int:
	return 30


func is_relevant(entry: RunEntry) -> bool:
	return FileAccess.file_exists(entry.run.of(RunFolder.MODEL))


func build_body(_context: RLEditorContext) -> Control:
	var column := VBoxContainer.new()
	chain = NetworkChain.new()
	weights_label = Label.new()
	column.add_child(chain)
	column.add_child(weights_label)
	return column


func show(entry: RunEntry) -> void:
	var info := _info(entry)
	chain.show_chips(NetworkSummary.of(info) if info != null else [] as Array[RefCounted])
	weights_label.text = "%s weights" % NumberText.grouped(info.weight_count) if info != null else ""
	if weights_label.is_inside_tree():
		weights_label.add_theme_color_override(&"font_color", RLTheme.dim_text(weights_label))


func _info(entry: RunEntry) -> ModelInfo:
	if not _info_of.has(entry.key()):
		var info: ModelInfo = ModelInfo.read(entry.run.of(RunFolder.MODEL))
		if info == null:
			return null
		_info_of[entry.key()] = info
	return _info_of[entry.key()]
