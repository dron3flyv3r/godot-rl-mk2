extends "res://addons/godot_rl/runtime/sensors/camera_view.gd"
## What an RLCameraSensor3D sees: the 3D world the sensor is in, from where it is, as a Camera3D there would show it.
## Preloaded, no class_name.

var _sensor: RLCameraSensor3D
var _camera := RenderingServer.camera_create()
var _scenario: RID


func _init(sensor: RLCameraSensor3D) -> void:
	super()
	_sensor = sensor
	RenderingServer.viewport_set_disable_2d(_viewport, true)
	RenderingServer.viewport_attach_camera(_viewport, _camera)


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		RenderingServer.free_rid(_camera)


func aim() -> void:
	_enter(_sensor.get_world_3d().scenario)
	RenderingServer.camera_set_perspective(_camera, _sensor.fov, _sensor.near, _sensor.far)
	RenderingServer.camera_set_cull_mask(_camera, _sensor.cull_mask & LAYERS)
	RenderingServer.camera_set_transform(_camera, _sensor.global_transform.orthonormalized())


func _enter(scenario: RID) -> void:
	if scenario == _scenario:
		return
	_scenario = scenario
	RenderingServer.viewport_set_scenario(_viewport, scenario)
