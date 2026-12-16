@tool
extends RefCounted
## A model's network as a short chain of boxes, from what the model's graph says: the observations, each layer of the
## encoder, torso, memory and join roles, and one output per action branch. The input preprocessing (the untagged
## nodes: normalising and clamping) is named in the observations box's tooltip. Preloaded, no class_name.

const ModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")
const ModelLayer := preload("res://addons/godot_rl/editor/common/model_layer.gd")
const NetworkChip := preload("res://addons/godot_rl/editor/models/network_chip.gd")


class Tag:
	const KEY := "tag"
	const ROLE := "role"
	const HEAD_ROLE := "head"


class Setting:
	const UNITS := "units"
	const ACTIVATION := "activation"


static func of(info: ModelInfo) -> Array[RefCounted]:
	var chips: Array[RefCounted] = []
	chips.append(NetworkChip.make("observations · %d" % info.observation_size, _preprocessing(info)))
	for layer in info.layers:
		if _role_of(layer) != "" and _role_of(layer) != Tag.HEAD_ROLE:
			chips.append(NetworkChip.make(_layer_text(layer), _layer_tooltip(layer)))
	for branch in info.actions:
		chips.append(NetworkChip.make("%s · %s %d" % [branch.name, branch.head, branch.size], "", true))
	return chips


static func _role_of(layer: ModelLayer) -> String:
	var tag: Variant = layer.settings.get(Tag.KEY)
	return String(tag.get(Tag.ROLE, "")) if tag is Dictionary else ""


static func _layer_text(layer: ModelLayer) -> String:
	var text := layer.op
	if layer.settings.has(Setting.UNITS):
		text += " %d" % int(layer.settings[Setting.UNITS])
	if layer.settings.has(Setting.ACTIVATION):
		text += " · %s" % layer.settings[Setting.ACTIVATION]
	return text


static func _layer_tooltip(layer: ModelLayer) -> String:
	var lines := PackedStringArray([layer.id])
	for key in layer.settings:
		if key != Tag.KEY:
			lines.append("%s: %s" % [key, layer.settings[key]])
	return "\n".join(lines)


static func _preprocessing(info: ModelInfo) -> String:
	var ops := PackedStringArray()
	for layer in info.layers:
		if _role_of(layer).is_empty():
			ops.append(layer.id)
	return "Input preprocessing: " + ", ".join(ops) if not ops.is_empty() else ""
