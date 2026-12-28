@tool
extends "res://addons/godot_rl/editor/ui/chart/track_chart.gd"
## A full bar for each row, divided by how large each part is. Preloaded, no class_name.

const PART_GAP := 1.0

## For each row: how large each part is, and its colour.
var _sizes: Array[PackedFloat32Array] = []
var _colors: Array[PackedColorArray] = []


func show_shares(labels: PackedStringArray, sizes: Array[PackedFloat32Array], colors: Array[PackedColorArray], texts_: PackedStringArray) -> void:
	_sizes = sizes
	_colors = colors
	_show_rows(labels, texts_)


## A part's piece of the bar; no width for a part of nothing.
func part_rect(row: int, part: int) -> Rect2:
	var track := track_rect(row)
	var all := 0.0
	var before := 0.0
	for i in _sizes[row].size():
		all += _sizes[row][i]
		before += _sizes[row][i] if i < part else 0.0
	if all <= 0.0:
		return Rect2(track.position, Vector2(0.0, track.size.y))
	return Rect2(track.position.x + track.size.x * before / all, track.position.y, track.size.x * _sizes[row][part] / all, track.size.y)


func _draw_track(row: int, track: Rect2) -> void:
	for part in _sizes[row].size():
		var piece := part_rect(row, part)
		if piece.size.x > 0.0:
			if piece.end.x < track.end.x - PART_GAP:
				piece.size.x = maxf(piece.size.x - PART_GAP, PART_GAP)
			draw_rect(piece, _colors[row][part])
