extends RefCounted
## The physics spaces of stand-in bodies (stand_in_bodies.gd), one for each space of the game that has some. Making one is
## dear, so an empty one waits a while for the next world that needs one before it is freed. Preloaded, no class_name.

## Spaces that were empty for this many ticks are freed.
const KEEP_TICKS := 600

## PhysicsServer2D or PhysicsServer3D.
var _server: Object
## A space of the game -> the space of its stand-ins.
var _of_game: Dictionary[RID, RID] = {}
## A space of the game -> how many stand-ins it has.
var _counts: Dictionary[RID, int] = {}
## An empty space -> the tick it became so.
var _empty_since: Dictionary[RID, int] = {}


func _init(server: Object) -> void:
	_server = server


func size() -> int:
	return _of_game.size() + _empty_since.size()


## `game_space` has one more stand-in.
func enter(game_space: RID) -> void:
	if not _of_game.has(game_space):
		_of_game[game_space] = _empty_space()
	_counts[game_space] = _counts.get(game_space, 0) + 1


## A stand-in that entered is gone.
func leave(game_space: RID) -> void:
	_counts[game_space] -= 1
	if _counts[game_space] == 0:
		_empty_since[_of_game[game_space]] = Engine.get_physics_frames()
		_of_game.erase(game_space)
		_counts.erase(game_space)


## The space of the stand-ins for `game_space`; an invalid RID when it has none.
func of(game_space: RID) -> RID:
	return _of_game.get(game_space, RID())


func free_unused() -> void:
	for space: RID in _empty_since.keys():
		if Engine.get_physics_frames() - _empty_since[space] > KEEP_TICKS:
			_server.free_rid(space)
			_empty_since.erase(space)


func clear() -> void:
	for space: RID in _of_game.values() + _empty_since.keys():
		_server.free_rid(space)
	_of_game.clear()
	_counts.clear()
	_empty_since.clear()


func _empty_space() -> RID:
	if _empty_since.is_empty():
		return _server.space_create()
	var space: RID = _empty_since.keys()[0]
	_empty_since.erase(space)
	return space
