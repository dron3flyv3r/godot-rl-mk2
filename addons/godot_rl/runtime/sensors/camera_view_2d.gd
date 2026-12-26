extends "res://addons/godot_rl/runtime/sensors/camera_view.gd"
## What an RLCameraSensor2D sees: the canvas the sensor is drawn in (its 2D world, or the CanvasLayer it is under), with
## the sensor in the middle. Preloaded, no class_name.

const SensorAxes2D := preload("res://addons/godot_rl/runtime/sensors/sensor_axes_2d.gd")
## Textures without a filter of their own look as they do in the viewport the sensor is in.
const FILTERS: Dictionary[Viewport.DefaultCanvasItemTextureFilter, RenderingServer.CanvasItemTextureFilter] = {
	Viewport.DEFAULT_CANVAS_ITEM_TEXTURE_FILTER_NEAREST: RenderingServer.CANVAS_ITEM_TEXTURE_FILTER_NEAREST,
	Viewport.DEFAULT_CANVAS_ITEM_TEXTURE_FILTER_LINEAR: RenderingServer.CANVAS_ITEM_TEXTURE_FILTER_LINEAR,
	Viewport.DEFAULT_CANVAS_ITEM_TEXTURE_FILTER_LINEAR_WITH_MIPMAPS: RenderingServer.CANVAS_ITEM_TEXTURE_FILTER_LINEAR_WITH_MIPMAPS,
	Viewport.DEFAULT_CANVAS_ITEM_TEXTURE_FILTER_NEAREST_WITH_MIPMAPS: RenderingServer.CANVAS_ITEM_TEXTURE_FILTER_NEAREST_WITH_MIPMAPS,
}

var _sensor: RLCameraSensor2D
var _canvas: RID


func _init(sensor: RLCameraSensor2D) -> void:
	super()
	_sensor = sensor
	RenderingServer.viewport_set_disable_3d(_viewport, true)


func aim() -> void:
	_enter(_sensor.get_canvas())
	RenderingServer.viewport_set_canvas_cull_mask(_viewport, _sensor.cull_mask & LAYERS)
	RenderingServer.viewport_set_default_canvas_item_texture_filter(_viewport,
			FILTERS.get(_sensor.get_viewport().canvas_item_default_texture_filter, RenderingServer.CANVAS_ITEM_TEXTURE_FILTER_LINEAR))
	RenderingServer.viewport_set_canvas_transform(_viewport, _canvas, _canvas_to_picture())


func _enter(canvas: RID) -> void:
	if canvas == _canvas:
		return
	if _canvas.is_valid():
		RenderingServer.viewport_remove_canvas(_viewport, _canvas)
	_canvas = canvas
	RenderingServer.viewport_attach_canvas(_viewport, canvas)


func _canvas_to_picture() -> Transform2D:
	var picture_to_canvas := SensorAxes2D.of(_sensor, _sensor.rotates_with_agent).scaled_local(Vector2.ONE / _sensor.zoom)
	return picture_to_canvas.translated_local(-Vector2(size) / 2.0).affine_inverse()
