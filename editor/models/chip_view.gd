@tool
extends PanelContainer
## A network chip drawn as a box with the editor's button look; an output is drawn pressed, which the editor tints with
## its accent. Preloaded, no class_name.

const NetworkChip := preload("res://addons/godot_rl/editor/models/network_chip.gd")

var label := Label.new()
var chip: NetworkChip


func _init(chip_: NetworkChip) -> void:
	chip = chip_
	label.text = chip.text
	tooltip_text = chip.tooltip
	add_child(label)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var box := get_theme_stylebox(&"pressed" if chip.is_output else &"normal", &"Button")
		if get_theme_stylebox(&"panel") != box:
			add_theme_stylebox_override(&"panel", box)
