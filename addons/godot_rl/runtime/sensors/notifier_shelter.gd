@tool
@abstract
extends RefCounted
## Where on-screen notifiers are while a sensor's picture is drawn (screen_notifiers.gd): a place of their own that is seen
## whole, whatever hides them in the game. Preloaded, no class_name.

## Notifiers further from the origin than this fall out of view.
const REACH := 1e7
const SIDE := 2

var _viewport := RenderingServer.viewport_create()


func _init() -> void:
	RenderingServer.viewport_set_update_mode(_viewport, RenderingServer.VIEWPORT_UPDATE_DISABLED)
	RenderingServer.viewport_set_size(_viewport, SIDE, SIDE)
	RenderingServer.viewport_set_active(_viewport, true)


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		RenderingServer.free_rid(_viewport)


## The next draw of the RenderingServer sees who is in here.
func be_seen() -> void:
	RenderingServer.viewport_set_update_mode(_viewport, RenderingServer.VIEWPORT_UPDATE_ONCE)
