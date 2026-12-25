@tool
extends RefCounted
## Draws the pictures of every camera sensor that is about to observe in one go: one draw of the RenderingServer costs far
## more than one picture in it. A sensor queues its view when it is prepared; the first picture read draws the whole queue,
## and the others are then only read. Preloaded, no class_name.
##
## The draw happens in the middle of a physics tick. drawn_nodes.gd first moves what is drawn to where the game has put it
## this tick. The window sits it out, unless the game has nodes that ask whether they are on screen (screen_notifiers.gd).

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
	if ScreenNotifiers.are_in(tree):
		ScreenNotifiers.show_to_window_only(tree)
		RenderingServer.force_draw(false)
		ScreenNotifiers.show_to_all(tree)
	else:
		_draw_without_window(tree.root.get_viewport_rid())
	DrawnNodes.resume_smoothing(tree)


static func _draw_without_window(window: RID) -> void:
	var mode := RenderingServer.viewport_get_update_mode(window)
	RenderingServer.viewport_set_update_mode(window, RenderingServer.VIEWPORT_UPDATE_DISABLED)
	RenderingServer.force_draw(false)
	RenderingServer.viewport_set_update_mode(window, mode)
