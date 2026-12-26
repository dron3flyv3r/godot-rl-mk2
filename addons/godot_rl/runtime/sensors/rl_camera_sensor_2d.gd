@tool
class_name RLCameraSensor2D
extends RLSensor2D
## A camera that shows the agent a small picture of the 2D game around it, for a network that learns from pixels.
##
## The sensor is in the middle of the picture, and it writes one image, `picture`. The picture shows the game as it is in
## the physics tick the agent decides in. It never shows in the game's window, and window settings do not change it. It sees
## what is drawn in the sensor's own canvas: a CanvasLayer, such as the user interface, is not in it.
##
## The game must run with a window: a headless game draws nothing (`camera.no_rendering`).
##
## Godot redraws a 2D node's own drawing (a new sprite, another texture, queue_redraw()) at the end of the tick, so such a
## change is in the next picture. Moving, showing, hiding and coloring (modulate) a node that was visible before is in
## this one.
##
## To hide the agent's own body, give the body a visibility layer of its own (CanvasItem.visibility_layer) and turn that
## layer off in `cull_mask`.

const CameraPictures := preload("res://addons/godot_rl/runtime/sensors/camera_pictures.gd")
const CameraView2D := preload("res://addons/godot_rl/runtime/sensors/camera_view_2d.gd")
const RLPictureColor := preload("res://addons/godot_rl/runtime/sensors/picture_stack.gd").RLPictureColor
const MIN_ZOOM := 0.001

## The picture's width and height in pixels. Small pictures train much faster: 64 x 64 is enough for many games.
@export var image_size := Vector2i(64, 64):
	set(value):
		image_size = CameraPictures.clamped(value)
## What each pixel holds: RGB (three numbers) or grayscale (one number, a third of the data).
@export var color := RLPictureColor.RGB
## How many pictures the agent sees at once: this one and the ones of its last decisions, the oldest first.
##
## One picture does not show how things move; two or more do. At the start of an episode the first picture fills every place.
@export_range(1, 8) var stacked_frames := 1:
	set(value):
		stacked_frames = clampi(value, 1, 8)
## How close the camera is. At 1, one picture pixel is one game pixel; 0.1 shows an area ten times as wide and as high.
@export_custom(PROPERTY_HINT_LINK, "") var zoom := Vector2(0.1, 0.1):
	set(value):
		zoom = value.max(Vector2(MIN_ZOOM, MIN_ZOOM))
## Turn the picture with the sensor, so the way it points (+X) is always to the right. Off: the picture stays upright.
@export var rotates_with_agent := true
## The visibility layers the camera sees.
@export_flags_2d_render var cull_mask := 0xFFFFF

var _pictures := CameraPictures.new(self, func() -> RefCounted: return CameraView2D.new(self))


func _notification(what: int) -> void:
	if what == NOTIFICATION_EXIT_TREE:
		_pictures.close()


## The picture the agent saw at its last decision, to show it to a person. With stacked frames it is the newest one.
##
## Null before the first decision, and in a headless game.
func get_picture() -> Image:
	return _pictures.newest()


# docs: internal
func _needs_rendering() -> bool:
	return true


func _prepare() -> void:
	_pictures.prepare(image_size)


func _write(obs: RLObservationWriter) -> void:
	_pictures.write(obs, image_size, color, stacked_frames)


## The key _write() writes for the settings of now.
func _declare(declaration: RLObservationDeclaration) -> void:
	CameraPictures.declare(declaration, image_size, color, stacked_frames)
