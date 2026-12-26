@tool
extends RefCounted
## Which way a 2D sensor's picture lies in the world, shared by the grid and the camera. Preloaded, no class_name.


## The way the sensor points (x), its right-hand side (y) and its place, without its scale. A flipped sensor (a negative
## scale, as a platformer turns its character) has its right-hand side on the other side, so its picture is mirrored. A
## sensor that does not turn keeps the world's directions.
static func of(sensor: Node2D, turns: bool) -> Transform2D:
	if not turns:
		return Transform2D(0.0, sensor.global_position)
	var place := sensor.global_transform
	var ahead := place.x.normalized()
	var side := Vector2(-ahead.y, ahead.x)
	return Transform2D(ahead, side if place.determinant() >= 0.0 else -side, place.origin)
