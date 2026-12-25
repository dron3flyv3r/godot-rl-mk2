extends RefCounted
## Keeps the pictures of camera sensors away from VisibleOnScreenNotifier2D and 3D nodes: "on screen" goes on meaning the
## player's window. Preloaded, no class_name.
##
## The engine decides at every draw which of them are on screen, whoever draws. A draw of pictures alone would tell each
## notifier in the window that it left the screen (many games free a node then), and each one a sensor sees that it
## came. So a game that has notifiers draws its window along with the pictures, and they are on a layer that only the window sees.

## A layer above the 20 a game and a camera sensor can choose.
const WINDOW_LAYER := 1 << 31
const DrawnNodes := preload("res://addons/godot_rl/runtime/sensors/drawn_nodes.gd")


static func are_in(tree: SceneTree) -> bool:
	return tree.get_node_count_in_group(DrawnNodes.NOTIFIERS) > 0


## Before a draw of pictures.
static func show_to_window_only(tree: SceneTree) -> void:
	var camera := tree.root.get_camera_3d()
	if camera != null:
		RenderingServer.camera_set_cull_mask(camera.get_camera_rid(), camera.cull_mask | WINDOW_LAYER)
	for node in tree.get_nodes_in_group(DrawnNodes.NOTIFIERS):
		if node is VisualInstance3D:
			var seen: bool = camera != null and node.layers & camera.cull_mask != 0
			RenderingServer.instance_set_layer_mask(node.get_instance(), WINDOW_LAYER if seen else 0)
		elif node is CanvasItem:
			var seen: bool = node.visibility_layer & tree.root.canvas_cull_mask != 0
			RenderingServer.canvas_item_set_visibility_layer(node.get_canvas_item(), WINDOW_LAYER if seen else 0)


## After it.
static func show_to_all(tree: SceneTree) -> void:
	var camera := tree.root.get_camera_3d()
	if camera != null:
		RenderingServer.camera_set_cull_mask(camera.get_camera_rid(), camera.cull_mask)
	for node in tree.get_nodes_in_group(DrawnNodes.NOTIFIERS):
		if node is VisualInstance3D:
			RenderingServer.instance_set_layer_mask(node.get_instance(), node.layers)
		elif node is CanvasItem:
			RenderingServer.canvas_item_set_visibility_layer(node.get_canvas_item(), node.visibility_layer)
