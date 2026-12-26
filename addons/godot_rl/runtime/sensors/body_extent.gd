extends RefCounted
## How far a body's shapes reach from its origin, and so how far a turn or a new scale moves them. For 2D and 3D bodies.
## Preloaded, no class_name.


## Unscaled, in the body's own units.
static func of(body: Node) -> float:
	var extent := 0.0
	for owner: int in body.get_shape_owners():
		var place: Variant = body.shape_owner_get_transform(owner)
		for index: int in body.shape_owner_get_shape_count(owner):
			var bounds: Variant = place * _bounds_of(body.shape_owner_get_shape(owner, index))
			extent = maxf(extent, bounds.position.abs().max(bounds.end.abs()).length())
	return extent


## No point one unit from the origin moves further than this when a body goes from `from` to `to`, moves of the origin aside.
static func turn_between(from: Variant, to: Variant) -> float:
	if from is Transform2D:
		return sqrt(from.x.distance_squared_to(to.x) + from.y.distance_squared_to(to.y))
	return sqrt(from.basis.x.distance_squared_to(to.basis.x) + from.basis.y.distance_squared_to(to.basis.y)
			+ from.basis.z.distance_squared_to(to.basis.z))


## A Rect2 or an AABB. Godot keeps the debug mesh of a 3D shape until the shape changes.
static func _bounds_of(shape: Resource) -> Variant:
	return shape.get_rect() if shape is Shape2D else shape.get_debug_mesh().get_aabb()
