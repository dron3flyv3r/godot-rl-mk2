@tool
extends HFlowContainer
## A model's network as a chain of boxes joined by arrows ("observations · 12 → linear 64 · tanh → … → move ·
## categorical 9"), the boxes being NetworkSummary's chips drawn as ChipViews. Preloaded, no class_name.

const ChipView := preload("res://addons/godot_rl/editor/models/chip_view.gd")
const NetworkChip := preload("res://addons/godot_rl/editor/models/network_chip.gd")

const ARROW := "→"

var chips: Array[ChipView] = []


## Shows `next` (NetworkChip records) in place of the chain shown before.
func show_chips(next: Array[RefCounted]) -> void:
	for child in get_children():
		remove_child(child)
		child.queue_free()
	chips.clear()
	for chip: NetworkChip in next:
		if not chips.is_empty():
			add_child(_arrow())
		var view := ChipView.new(chip)
		chips.append(view)
		add_child(view)


## The chips' texts, in order.
func chip_texts() -> PackedStringArray:
	var texts := PackedStringArray()
	for view in chips:
		texts.append(view.label.text)
	return texts


static func _arrow() -> Label:
	var arrow := Label.new()
	arrow.text = ARROW
	return arrow
