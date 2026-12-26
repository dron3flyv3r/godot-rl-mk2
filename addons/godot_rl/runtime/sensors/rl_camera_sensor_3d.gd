@tool
class_name RLCameraSensor3D
extends RLSensor3D
## A camera that shows the agent a small picture of the 3D world, for a network that learns from pixels.
##
## It looks along its forward direction (-Z), as a Camera3D does, and writes one image, `picture`. The picture shows the
## world as it is in the physics tick the agent decides in. It never shows in the game's window, and window settings do
## not change it. It sees the 3D world only: no user interface and no 2D nodes.
##
## The game must run with a window: a headless game draws nothing (`camera.no_rendering`).
##
## To hide the agent's own body, put the body's meshes on a render layer of their own (VisualInstance3D.layers) and turn
## that layer off in `cull_mask`.

const CameraPictures := preload("res://addons/godot_rl/runtime/sensors/camera_pictures.gd")
const CameraView3D := preload("res://addons/godot_rl/runtime/sensors/camera_view_3d.gd")
const RLPictureColor := preload("res://addons/godot_rl/runtime/sensors/picture_stack.gd").RLPictureColor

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
## The angle the camera sees from bottom to top, in degrees.
@export_range(1.0, 179.0, 0.1, "degrees") var fov := 75.0
## Things nearer than this are not drawn, in meters.
@export_range(0.001, 10.0, 0.001, "or_greater", "exp", "suffix:m") var near := 0.05
## Things farther than this are not drawn, in meters.
@export_range(0.01, 4000.0, 0.01, "or_greater", "exp", "suffix:m") var far := 4000.0
## The render layers the camera sees.
@export_flags_3d_render var cull_mask := 0xFFFFF

var _pictures := CameraPictures.new(self, func() -> RefCounted: return CameraView3D.new(self))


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
