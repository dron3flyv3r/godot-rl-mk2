extends RefCounted
## Shows the RenderingServer where nodes are now, for a picture drawn in the middle of a physics tick (camera_batch.gd).
## Preloaded, no class_name.
##
## Godot tells the RenderingServer about a moved 3D node at the end of the tick, so until then it draws the node where it
## was the tick before. A 2D node's move is known at once. With physics interpolation on, both are drawn somewhere between
## the last two ticks. catch_up() puts all of them where the game has them now, and resume_smoothing() gives 2D nodes
## their interpolation back; the engine does so itself for 3D nodes, with the next frame.
##
## The nodes that matter are kept in node groups: calling a method on a group is one call into the engine, whatever the
## number of nodes, and does nothing for a node that did not move.

const NotifierMemory3D := preload("res://addons/godot_rl/runtime/sensors/notifier_memory_3d.gd")

## Nodes that move another node when they moved themselves: they go first.
const FOLLOWED := &"_rl_followed"
const DRAWN_3D := &"_rl_drawn_3d"
const DRAWN_2D := &"_rl_drawn_2d"
## Nodes that ask whether they are on screen (screen_notifiers.gd).
const NOTIFIERS_2D := &"_rl_screen_notifiers_2d"
const NOTIFIERS_3D := &"_rl_screen_notifiers_3d"
## The windows and viewports in which the game draws itself.
const VIEWS := &"_rl_views"
const FLUSH := &"force_update_transform"

## The tree whose nodes are in the groups; its new nodes join as they enter.
static var _tree: SceneTree


static func catch_up(tree: SceneTree) -> void:
	_follow(tree)
	tree.call_group(FOLLOWED, FLUSH)
	tree.call_group(DRAWN_3D, FLUSH)
	if not tree.physics_interpolation:
		return
	for node: Node3D in tree.get_nodes_in_group(DRAWN_3D):
		_place(node)
	_smooth_2d(tree, false)


static func resume_smoothing(tree: SceneTree) -> void:
	if tree.physics_interpolation:
		_smooth_2d(tree, true)


## With physics interpolation the engine places a 3D node only when it draws a frame. A soft body's points are in world
## space already.
static func _place(node: Node3D) -> void:
	if node is VisualInstance3D and node is not SoftBody3D:
		RenderingServer.instance_set_transform(node.get_instance(), node.global_transform)


static func _smooth_2d(tree: SceneTree, smooth: bool) -> void:
	for node: Node2D in tree.get_nodes_in_group(DRAWN_2D):
		if node.is_physics_interpolated_and_enabled():
			RenderingServer.canvas_item_set_interpolated(node.get_canvas_item(), smooth)


static func _follow(tree: SceneTree) -> void:
	if tree == _tree:
		return
	_tree = tree
	tree.node_added.connect(_sort_in)
	_sort_in_below(tree.root)


static func _sort_in_below(node: Node) -> void:
	_sort_in(node)
	for child in node.get_children(true):
		_sort_in_below(child)


static func _sort_in(node: Node) -> void:
	if node is VisualInstance3D or node is GridMap:
		node.add_to_group(DRAWN_3D)
	elif node is Node2D:
		node.add_to_group(DRAWN_2D)
	if node is RemoteTransform3D or node is RemoteTransform2D:
		node.add_to_group(FOLLOWED)
	elif node is VisibleOnScreenNotifier2D:
		node.add_to_group(NOTIFIERS_2D)
	elif node is VisibleOnScreenNotifier3D:
		node.add_to_group(NOTIFIERS_3D)
		NotifierMemory3D.follow(node)
	elif node is Viewport:
		node.add_to_group(VIEWS)
