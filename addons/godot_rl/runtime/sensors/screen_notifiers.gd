extends RefCounted
## Keeps the pictures of camera sensors away from VisibleOnScreenNotifier2D and 3D nodes: "on screen" goes on meaning what the
## player sees. Preloaded, no class_name.
##
## The engine decides at every draw which of them are on screen, whoever draws. So a game that has notifiers draws its own
## views along with the pictures: a notifier on screen is seen there and stays on it, also when a sensor sees it too. One that is
## off screen is out of reach during the draw, so a sensor cannot bring it on; the next frame does, when the player sees it.

const DrawnNodes := preload("res://addons/godot_rl/runtime/sensors/drawn_nodes.gd")


static func are_in(tree: SceneTree) -> bool:
	return tree.get_node_count_in_group(DrawnNodes.NOTIFIERS) > 0


## Draws the pictures and the game's views without changing what is on screen for the sensors' sake.
static func draw_past(tree: SceneTree) -> void:
	var off_screen := tree.get_nodes_in_group(DrawnNodes.NOTIFIERS).filter(_is_off_screen)
	off_screen.map(_take_away)
	RenderingServer.force_draw(false)
	# A notifier that just left the screen may have made the game free others.
	off_screen.filter(is_instance_valid).map(_put_back)


static func _is_off_screen(notifier: Node) -> bool:
	return not notifier.is_on_screen()


## An off-screen notifier has nothing in the engine that could be lost. What is drawn below a 2D one stays in the pictures.
static func _take_away(notifier: Node) -> void:
	if notifier is VisibleOnScreenNotifier3D:
		RenderingServer.instance_set_layer_mask(notifier.get_instance(), 0)
	else:
		RenderingServer.canvas_item_set_visibility_notifier(notifier.get_canvas_item(), false, Rect2(), Callable(), Callable())


static func _put_back(notifier: Node) -> void:
	if notifier is VisibleOnScreenNotifier3D:
		RenderingServer.instance_set_layer_mask(notifier.get_instance(), notifier.layers)
	else:
		# Godot's own setter tells the RenderingServer about the notifier again.
		notifier.rect = notifier.rect
