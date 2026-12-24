@tool
extends HBoxContainer
## A page's toolbar in the GodotRL screen's top bar with one Refresh button at its right end (the editor's Reload icon),
## which reads again what the page shows. Preloaded, no class_name.

const RLIconButton := preload("res://addons/godot_rl/editor/ui/icon_button.gd")

const ICON := &"Reload"
const TEXT := "Refresh"

var refresh_button: RLIconButton


## A toolbar whose button says `tooltip` and calls `refresh` when pressed.
func _init(tooltip: String, refresh: Callable) -> void:
	alignment = BoxContainer.ALIGNMENT_END
	refresh_button = RLIconButton.new(ICON, TEXT, tooltip)
	refresh_button.pressed.connect(refresh)
	add_child(refresh_button)
