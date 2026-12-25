@tool
extends RefCounted
## What RLCameraSensor2D and RLCameraSensor3D share: they differ only in their view (camera_view_2d.gd,
## camera_view_3d.gd). It asks for the picture, keeps the last ones, and writes them. Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const CameraBatch := preload("res://addons/godot_rl/runtime/sensors/camera_batch.gd")
const RLCameraView := preload("res://addons/godot_rl/runtime/sensors/camera_view.gd")
const RLPictureStack := preload("res://addons/godot_rl/runtime/sensors/picture_stack.gd")

## Error: A camera sensor is used in a game that draws nothing (headless), so every picture it writes is black.
## Fix: Run the game with a window: start training with Train, not with Train headless or --headless. On a computer without a
## screen, start it inside a virtual display such as Xvfb.
const NO_RENDERING := &"camera.no_rendering"
const NO_EPISODE := -1

## The biggest picture side. Networks take small pictures: 64 to 128 pixels is common.
const MAX_SIDE := 1024

var _sensor: Node
var _new_view: Callable
var _view: RLCameraView
var _stack: RLPictureStack
var _episode := NO_EPISODE


## `new_view` makes the view of `sensor` when the first picture is asked for.
func _init(sensor: Node, new_view: Callable) -> void:
	_sensor = sensor
	_new_view = new_view


static func declare(declaration: RLObservationDeclaration, size: Vector2i, color: RLPictureStack.RLPictureColor, frames: int) -> void:
	declaration.add(RLPictureStack.key_for(size, color, frames))


static func clamped(size: Vector2i) -> Vector2i:
	return size.clampi(1, MAX_SIDE)


## Asks for a picture with those of every other camera about to observe.
func prepare(size: Vector2i) -> void:
	if CameraBatch.can_draw():
		CameraBatch.queue(_view_of(size))


func write(obs: RLObservationWriter, size: Vector2i, color: RLPictureStack.RLPictureColor, frames: int) -> void:
	if _stack == null or not _stack.is_for(size, color, frames):
		_stack = RLPictureStack.new(size, color, frames)
	if not CameraBatch.can_draw():
		_write_black(obs)
		return
	var episode := _episode_of(obs.agent)
	if episode != _episode:
		_stack.clear()
	_episode = episode
	_stack.add(CameraBatch.picture_of(_view_of(size), _sensor.get_tree()))
	obs.add(_stack.key, _stack.values())


## The last picture written; null before the first one, and in a game that draws nothing.
func newest() -> Image:
	return _stack.newest() if _stack != null else null


## The sensor left the tree: its viewport goes, and is made again when it is needed.
func close() -> void:
	CameraBatch.forget(_view)
	_view = null


func _view_of(size: Vector2i) -> RLCameraView:
	if _view == null:
		_view = _new_view.call()
	_view.size = size
	return _view


func _write_black(obs: RLObservationWriter) -> void:
	if RLLog.is_new(NO_RENDERING):
		RLLog.report(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NO_RENDERING, str(_sensor.get_path()),
				"The game runs headless and draws nothing, so camera sensors write black pictures."))
	var black := PackedFloat32Array()
	black.resize(_stack.key.size)
	obs.add(_stack.key, black)


static func _episode_of(agent: Node) -> int:
	if agent == null or not agent.has_method(RLContract.RLAgentContract.CORE):
		return NO_EPISODE
	return agent.call(RLContract.RLAgentContract.CORE).episode_count()
