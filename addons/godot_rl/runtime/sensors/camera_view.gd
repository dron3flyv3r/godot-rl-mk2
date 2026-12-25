@abstract
extends RefCounted
## The off-screen viewport of one camera sensor, made straight on the RenderingServer: it has no node in the game's tree
## and takes nothing from the window (stretch, anti-aliasing, scaling, debanding), so the picture depends on the scene
## and the sensor only. It draws when camera_batch.gd asks for it and never by itself. Preloaded, no class_name.

## The layers a sensor can see. The bits above are not a game's (screen_notifiers.gd uses one).
const LAYERS := 0xFFFFF
## Room for the shadows of lamps and spots, in pixels: plenty for a small picture, and a quarter of a SubViewport's.
const SHADOW_ATLAS_SIZE := 1024
## How many shadows share each quarter of that room, as in a SubViewport.
const SHADOW_ATLAS_QUARTERS: Array[int] = [4, 4, 16, 64]

## The picture's width and height.
var size := Vector2i.ZERO:
	set(value):
		if value == size:
			return
		size = value
		RenderingServer.viewport_set_size(_viewport, size.x, size.y)

var _viewport := RenderingServer.viewport_create()
## The physics tick of a drawn picture nobody read yet; -1 when there is none.
var _unread_since := -1


func _init() -> void:
	RenderingServer.viewport_set_update_mode(_viewport, RenderingServer.VIEWPORT_UPDATE_DISABLED)
	RenderingServer.viewport_set_positional_shadow_atlas_size(_viewport, SHADOW_ATLAS_SIZE, true)
	for quarter in SHADOW_ATLAS_QUARTERS.size():
		RenderingServer.viewport_set_positional_shadow_atlas_quadrant_subdivision(_viewport, quarter, SHADOW_ATLAS_QUARTERS[quarter])
	RenderingServer.viewport_set_active(_viewport, true)


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		RenderingServer.free_rid(_viewport)


## Points the camera where its sensor is now, in the sensor's world.
@abstract func aim() -> void


## The next draw of the RenderingServer draws this picture, once.
func draw_next() -> void:
	RenderingServer.viewport_set_update_mode(_viewport, RenderingServer.VIEWPORT_UPDATE_ONCE)
	_unread_since = Engine.get_physics_frames()


## Whether a picture of this physics tick waits to be read.
func has_picture() -> bool:
	return _unread_since == Engine.get_physics_frames()


## The picture last drawn, top row first.
func take_picture() -> Image:
	_unread_since = -1
	return RenderingServer.texture_2d_get(RenderingServer.viewport_get_texture(_viewport))
