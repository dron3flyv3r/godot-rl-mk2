@tool
extends "res://addons/godot_rl/runtime/sensors/notifier_shelter.gd"
## The shelter of VisibleOnScreenNotifier3D nodes: a world of their own. Preloaded, no class_name.

var _scenario := RenderingServer.scenario_create()
var _camera := RenderingServer.camera_create()


func _init() -> void:
	super()
	RenderingServer.viewport_set_disable_2d(_viewport, true)
	RenderingServer.viewport_set_scenario(_viewport, _scenario)
	RenderingServer.viewport_attach_camera(_viewport, _camera)
	RenderingServer.camera_set_orthogonal(_camera, 2.0 * REACH, 1.0, 2.0 * REACH)
	RenderingServer.camera_set_transform(_camera, Transform3D(Basis.IDENTITY, Vector3.BACK * REACH))


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		RenderingServer.free_rid(_camera)
		RenderingServer.free_rid(_scenario)


func take_in(notifier: VisibleOnScreenNotifier3D) -> void:
	var instance := notifier.get_instance()
	RenderingServer.instance_set_scenario(instance, _scenario)
	RenderingServer.instance_set_visible(instance, true)
	RenderingServer.instance_set_layer_mask(instance, 1)


## Out of every world, where nothing sees it.
static func hide_away(notifier: VisibleOnScreenNotifier3D) -> void:
	RenderingServer.instance_set_scenario(notifier.get_instance(), RID())


## Back out of the tree, as the shelter found it.
static func send_away(notifier: VisibleOnScreenNotifier3D) -> void:
	hide_away(notifier)
	RenderingServer.instance_set_layer_mask(notifier.get_instance(), notifier.layers)


static func bring_back(notifier: VisibleOnScreenNotifier3D) -> void:
	var instance := notifier.get_instance()
	RenderingServer.instance_set_scenario(instance, notifier.get_world_3d().scenario)
	RenderingServer.instance_set_visible(instance, notifier.is_visible_in_tree())
	RenderingServer.instance_set_layer_mask(instance, notifier.layers)
