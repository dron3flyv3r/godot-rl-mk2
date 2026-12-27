@tool
extends RefCounted
## A picture of sharp pixels, row by row from the top left: colours as bytes (1, 3 or 4 channels), or numbers in the colours of the
## editor's theme. Its texture is made when it is first drawn, so pictures nobody scrolls to cost nothing. Preloaded, no class_name.

const RLColorScale := preload("res://addons/godot_rl/editor/ui/chart/color_scale.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const FORMATS := {1: Image.FORMAT_L8, 3: Image.FORMAT_RGB8, 4: Image.FORMAT_RGBA8}
## An outline is seen on any picture: a light line inside a dark one, whatever the theme.
const LINE := Color.WHITE
const LINE_EDGE := Color.BLACK
const AND_LESS := "%s and less"
const AND_MORE := "%s and more"

var size := Vector2i.ONE
## Of a picture of colours.
var pixels := PackedByteArray()
## Of a picture of numbers: with the kind of scale, and the numbers its first and last colour stand for.
var values := PackedFloat32Array()
var kind := RLColorScale.RLKind.SEQUENTIAL
var value_range := Vector2.ZERO
## Whether it has numbers beyond that range, drawn in the first or the last colour.
var has_less := false
var has_more := false
## In pixels of the picture; empty for none.
var outline := Rect2i()

var _texture: ImageTexture


func has_values() -> bool:
	return not values.is_empty()


## What the first colour stands for.
func low_text() -> String:
	return AND_LESS % NumberText.short(value_range.x) if has_less else NumberText.short(value_range.x)


## What the last colour stands for.
func high_text() -> String:
	return AND_MORE % NumberText.short(value_range.y) if has_more else NumberText.short(value_range.y)


## Whether `other` has the same pixels, so one texture serves both. (A NaN is never equal to itself, but its bytes are.)
func looks_like(other: RefCounted) -> bool:
	return size == other.size and kind == other.kind and value_range == other.value_range and outline == other.outline \
			and pixels == other.pixels and (values == other.values or values.to_byte_array() == other.values.to_byte_array())


## The theme changed: numbers get other colours.
func forget_colors() -> void:
	if has_values():
		_texture = null


func texture(control: Control) -> ImageTexture:
	if _texture == null:
		_texture = ImageTexture.create_from_image(_image(control))
	return _texture


func _image(control: Control) -> Image:
	if has_values():
		return RLColorScale.image_of(values, size, value_range, RLColorScale.colors(control, kind))
	@warning_ignore("integer_division")
	var channels := pixels.size() / (size.x * size.y)
	return Image.create_from_data(size.x, size.y, false, FORMATS[channels], pixels)


## The size the picture has in `room`, as large as fits.
func fitted(room: Vector2) -> Vector2:
	return Vector2(size) * minf(room.x / size.x, room.y / size.y)


## Draws the picture in `box` on `control`, whose texture_filter is NEAREST.
func draw(control: Control, box: Rect2) -> void:
	control.draw_rect(box, RLTheme.field(control))
	control.draw_texture_rect(texture(control), box, false)
	if outline.has_area():
		var pixel := box.size / Vector2(size)
		var line := Rect2(box.position + Vector2(outline.position) * pixel, Vector2(outline.size) * pixel)
		control.draw_rect(line.grow(1.0).intersection(box), LINE_EDGE, false)
		control.draw_rect(line.intersection(box), LINE, false)


## The value at a point of `box`, or NAN; for a picture of numbers.
func value_at(point: Vector2, box: Rect2) -> float:
	var at := Vector2i(((point - box.position) / box.size * Vector2(size)).floor())
	return values[at.y * size.x + at.x] if Rect2i(Vector2i.ZERO, size).has_point(at) and has_values() else NAN
