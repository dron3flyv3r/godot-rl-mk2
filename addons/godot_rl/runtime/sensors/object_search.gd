@tool
extends RefCounted
## Asks a physics space, 2D or 3D, for everything in an area. The engine gives at most as many results as it is asked for
## and does not say that it left some out, so a full answer is asked again with twice the room. Preloaded, no class_name.

## Warning: A grid sensor found more objects than the physics engine can report at once, so some may be missing from its
## picture.
## Fix: Make the grid smaller, or give the objects it should see a collision layer of their own and set the sensor's
## collision_mask to it.
const TOO_MANY_OBJECTS := &"grid.too_many_objects"

## The engine looks at no more objects than this in one search.
const MOST := 2048

var _room := 32


## The results of `space`.intersect_shape(`query`), none left out up to MOST. `asker` is named when there are more.
func find(space: Object, query: RefCounted, asker: Node) -> Array[Dictionary]:
	var found: Array[Dictionary] = space.intersect_shape(query, _room)
	while found.size() >= _room and _room < MOST:
		_room *= 2
		found = space.intersect_shape(query, _room)
	if found.size() >= MOST:
		RLLog.warn_once(TOO_MANY_OBJECTS, "The grid covers %d or more objects; some may be missing." % MOST, str(asker.get_path()))
	return found
