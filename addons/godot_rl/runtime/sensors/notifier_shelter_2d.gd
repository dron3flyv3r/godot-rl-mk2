@tool
extends "res://addons/godot_rl/runtime/sensors/notifier_shelter.gd"
## The shelter of VisibleOnScreenNotifier2D nodes: a canvas of their own. What is drawn below a notifier goes there with it.
## Preloaded, no class_name.

var _canvas := RenderingServer.canvas_create()


func _init() -> void:
	super()
	RenderingServer.viewport_set_disable_3d(_viewport, true)
	RenderingServer.viewport_attach_canvas(_viewport, _canvas)
	RenderingServer.viewport_set_canvas_transform(_viewport, _canvas,
			Transform2D(0.0, Vector2.ONE * SIDE / (2.0 * REACH), 0.0, Vector2.ONE * SIDE / 2.0))


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		RenderingServer.free_rid(_canvas)


## The engine starts anew with this notifier: it tells nobody when it sees it here.
func take_in(notifier: VisibleOnScreenNotifier2D) -> void:
	var item := notifier.get_canvas_item()
	RenderingServer.canvas_item_set_parent(item, _canvas)
	RenderingServer.canvas_item_set_visible(item, true)
	RenderingServer.canvas_item_set_visibility_layer(item, 1)
	RenderingServer.canvas_item_set_modulate(item, Color.WHITE)
	RenderingServer.canvas_item_set_visibility_notifier(item, true, notifier.rect, Callable(), Callable())


static func bring_back(notifier: VisibleOnScreenNotifier2D) -> void:
	var item := notifier.get_canvas_item()
	RenderingServer.canvas_item_set_parent(item, _parent_of(notifier))
	RenderingServer.canvas_item_set_visible(item, notifier.is_visible_in_tree())
	RenderingServer.canvas_item_set_visibility_layer(item, notifier.visibility_layer)
	RenderingServer.canvas_item_set_modulate(item, notifier.modulate)


## The engine forgets the notifier. What is drawn below it stays where it is.
static func hide_away(notifier: VisibleOnScreenNotifier2D) -> void:
	RenderingServer.canvas_item_set_visibility_notifier(notifier.get_canvas_item(), false, Rect2(), Callable(), Callable())


## The engine tells the notifier again what it sees: Godot's own setter hands it over.
static func listen(notifier: VisibleOnScreenNotifier2D) -> void:
	notifier.rect = notifier.rect


static func _parent_of(notifier: VisibleOnScreenNotifier2D) -> RID:
	var parent := notifier.get_parent() as CanvasItem
	return notifier.get_canvas() if parent == null or notifier.top_level else parent.get_canvas_item()
