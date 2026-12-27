@tool
extends ScrollContainer
## Holds one line of items that may be longer than its place: it scrolls sideways and is as tall as the line. Preloaded, no class_name.


func _init(line: Control) -> void:
	vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	line.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(line)
