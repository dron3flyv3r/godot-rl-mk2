@tool
extends RefCounted
## A picture of a whole card, also of the part scrolled out of sight: a second view of the same tree, made to look like the
## card, is drawn off the screen at the card's size and in its theme. Preloaded, no class_name.

const RLResultViews := preload("res://addons/godot_rl/editor/tools/results/result_views.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## A view settles its sizes in the frames after it is made (a wrapped text, a table's rows).
const FRAMES_TO_SETTLE := 3


## Null where nothing is drawn (a headless run).
func take(card: RLResultViews.RLResultView) -> Image:
	var viewport := SubViewport.new()
	viewport.size = Vector2i(card.size.ceil())
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	viewport.gui_disable_input = true
	var background := ColorRect.new()
	background.color = RLTheme.color(card, &"base_color")
	background.size = viewport.size
	viewport.add_child(background)
	# A source of its own: the copy must not join the charts that share a zoom.
	var copy := RLResultViews.build_from(card.tree, RLResultViews.RLResultSource.new(card.source.handle(), card.source.of_action))
	copy.menu.visible = false
	var room := _themed_room(card, viewport, viewport.size)
	room.add_child(copy)
	copy.size = viewport.size
	card.add_child(viewport)
	copy.look_like(card)
	var frame := card.get_tree().process_frame
	for i in FRAMES_TO_SETTLE:
		await frame
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
	if not is_instance_valid(viewport):
		return null
	var picture := viewport.get_texture().get_image()
	viewport.free()
	return picture


## A control in `viewport` for every theme set above the card, so the copy inherits what the card does.
static func _themed_room(card: Control, viewport: Node, size: Vector2) -> Node:
	var themes: Array[Theme] = []
	var above: Node = card
	while above != null:
		if (above is Control or above is Window) and above.theme != null:
			themes.push_front(above.theme)
		above = above.get_parent()
	var room := viewport
	for theme in themes:
		var control := Control.new()
		control.theme = theme
		control.size = size
		room.add_child(control)
		room = control
	return room
