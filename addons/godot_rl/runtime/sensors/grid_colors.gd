@tool
extends RefCounted
## The colors a grid sensor's debug drawing uses, in 2D and 3D. Preloaded, no class_name.

const LINES := Color(0.3, 0.9, 0.4, 0.35)
const FRONT := Color(0.3, 0.9, 0.4)


## A color of its own for each channel, red for the first.
static func of_channel(channel: int, channel_count: int) -> Color:
	return Color.from_hsv(float(channel) / channel_count, 0.8, 1.0, 0.45)
