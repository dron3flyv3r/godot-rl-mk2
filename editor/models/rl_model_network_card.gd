@tool
class_name RLModelNetworkCard
extends RLModelCard
## The model's network, read-only: a chain of boxes from the observations through the layers to each action branch,
## and the number of weights.

const ChipView := preload("res://addons/godot_rl/editor/models/chip_view.gd")
const NetworkSummary := preload("res://addons/godot_rl/editor/models/network_summary.gd")
const NumberText := preload("res://addons/godot_rl/editor/models/number_text.gd")

const ARROW := "→"

var chips: Array[ChipView] = []
var weights_label: Label
var _chain: HFlowContainer


func title() -> String:
	return "Network"


func hint() -> String:
	return "read-only"


func row() -> int:
	return 2


func build_body(_context: RLEditorContext) -> Control:
	var body := HBoxContainer.new()
	_chain = HFlowContainer.new()
	weights_label = Label.new()
	_chain.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	body.add_child(_chain)
	body.add_child(weights_label)
	return body


func show_model(details: ModelDetails) -> void:
	for child in _chain.get_children():
		_chain.remove_child(child)
		child.queue_free()
	chips.clear()
	for chip in NetworkSummary.of(details.info):
		if not chips.is_empty():
			_chain.add_child(_arrow())
		var view := ChipView.new(chip)
		chips.append(view)
		_chain.add_child(view)
	weights_label.text = "%s weights" % NumberText.grouped(details.info.weight_count)


func _arrow() -> Label:
	var arrow := Label.new()
	arrow.text = ARROW
	return arrow
