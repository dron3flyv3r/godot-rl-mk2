@tool
extends ScrollContainer
## Scrolls a page whose height depends on its width. The scrollbar's room is kept while there is none to show: a picture is lower on a
## narrower page, so a bar that took its room only when needed could come and go without end within one frame, until Godot's message
## queue is full and the editor crashes. Preloaded, no class_name.


func _init() -> void:
	vertical_scroll_mode = ScrollContainer.SCROLL_MODE_RESERVE
