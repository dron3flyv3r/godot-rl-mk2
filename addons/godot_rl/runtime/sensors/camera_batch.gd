@tool
extends RefCounted
## Draws the pictures of every camera sensor that is about to observe in one go: one draw of the RenderingServer costs far
## more than one picture in it. A sensor queues its view when it is prepared; the first picture read draws the whole queue,
## and the others are then only read. Preloaded, no class_name.
##
## The draw happens in the middle of a physics tick. drawn_nodes.gd first moves what is drawn to where the game has put it
## this tick. The game's own windows and viewports sit it out, and so do its nodes that ask whether they are on screen
## (screen_notifiers.gd): the player and the game see only what the next frame draws.

const RLCameraView := preload("res://addons/godot_rl/runtime/sensors/camera_view.gd")
const DrawnNodes := preload("res://addons/godot_rl/runtime/sensors/drawn_nodes.gd")
const ScreenNotifiers := preload("res://addons/godot_rl/runtime/sensors/screen_notifiers.gd")

## The views the next draw draws (a set).
static var _queue: Dictionary[RLCameraView, bool] = {}


## False in a headless game, which draws nothing.
static func can_draw() -> bool:
	return DisplayServer.get_name() != "headless"


## The view's picture is drawn with the next draw.
static func queue(view: RLCameraView) -> void:
	_queue[view] = true


## The view's sensor went away.
static func forget(view: RLCameraView) -> void:
	_queue.erase(view)


## What the view sees now. Draws the queue when the view is in it, or was not prepared in this tick.
static func picture_of(view: RLCameraView, tree: SceneTree) -> Image:
	if _queue.has(view) or not view.has_picture():
		queue(view)
		_draw(tree)
	return view.take_picture()


static func _draw(tree: SceneTree) -> void:
	DrawnNodes.catch_up(tree)
	for view in _queue:
		view.aim()
		view.draw_next()
	_queue.clear()
	var views := tree.get_nodes_in_group(DrawnNodes.VIEWS)
	var update_modes := views.map(_pause)
	ScreenNotifiers.draw_past(tree)
	for i in views.size():
		if is_instance_valid(views[i]):
			RenderingServer.viewport_set_update_mode(views[i].get_viewport_rid(), update_modes[i])
	DrawnNodes.resume_smoothing(tree)


## The next draw leaves the viewport out. Returns when it is drawn otherwise.
static func _pause(viewport: Viewport) -> RenderingServer.ViewportUpdateMode:
	var view := viewport.get_viewport_rid()
	var update_mode := RenderingServer.viewport_get_update_mode(view)
	RenderingServer.viewport_set_update_mode(view, RenderingServer.VIEWPORT_UPDATE_DISABLED)
	return update_mode
