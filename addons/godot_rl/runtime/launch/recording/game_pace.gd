extends RefCounted
## How fast a recorded game runs: as fast as the computer can, or at normal speed also in a process that was started with
## a fixed frame step (--fixed-fps), which waits for nothing. Preloaded, no class_name.
##
## Fast means more physics ticks for each frame. The tick rate and the time scale rise together, so a tick stays as long as it was.

const TICKS_AT_ONCE := 20

var _real_time: bool
var _started := false
var _own_ticks := 0
var _own_scale := 0.0
var _own_steps := 0
var _ticks_since_frame := 0
var _due_usec := 0


func _init(real_time: bool) -> void:
	_real_time = real_time


## Every physics tick. The first one raises the speed, so what the game sets as it starts counts.
func ticked() -> void:
	_ticks_since_frame += 1
	if not _started:
		_started = true
		_due_usec = Time.get_ticks_usec()
		if not _real_time:
			_speed_up()


## Every frame: waits until its ticks have taken as long as they do at normal speed.
func frame_ended() -> void:
	if not _real_time or not _started:
		return
	var now := Time.get_ticks_usec()
	@warning_ignore("integer_division")
	_due_usec = maxi(_due_usec + _ticks_since_frame * 1_000_000 / Engine.physics_ticks_per_second, now)
	_ticks_since_frame = 0
	OS.delay_usec(_due_usec - now)


## The game's own speed again; a value the game changed meanwhile stays.
func restore() -> void:
	if _own_ticks == 0:
		return
	if Engine.physics_ticks_per_second == _own_ticks * TICKS_AT_ONCE:
		Engine.physics_ticks_per_second = _own_ticks
	if Engine.time_scale == _own_scale * TICKS_AT_ONCE:
		Engine.time_scale = _own_scale
	if Engine.max_physics_steps_per_frame == _own_steps * TICKS_AT_ONCE:
		Engine.max_physics_steps_per_frame = _own_steps
	_own_ticks = 0


func _speed_up() -> void:
	_own_ticks = Engine.physics_ticks_per_second
	_own_scale = Engine.time_scale
	_own_steps = Engine.max_physics_steps_per_frame
	Engine.physics_ticks_per_second = _own_ticks * TICKS_AT_ONCE
	Engine.time_scale = _own_scale * TICKS_AT_ONCE
	Engine.max_physics_steps_per_frame = _own_steps * TICKS_AT_ONCE
