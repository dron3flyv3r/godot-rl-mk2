extends RefCounted
## Game time in physics ticks. Training speeds the game up through both engine settings, so both count. Preloaded, no
## class_name.

## Rounding errors below this share of a tick add no tick.
const TOLERANCE := 0.001


## The ticks that cover `seconds` of game time, at least one.
static func in_seconds(seconds: float) -> int:
	var time_scale := Engine.time_scale if Engine.time_scale > 0.0 else 1.0
	return maxi(ceili(seconds * Engine.physics_ticks_per_second / time_scale - TOLERANCE), 1)
