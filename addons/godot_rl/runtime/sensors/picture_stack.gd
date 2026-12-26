@tool
extends RefCounted
## The last pictures of a camera sensor as one observation: each picture's channels after another, the oldest first.
## Preloaded, no class_name.
##
## The pictures are kept as images one pixel wide, all their pixels below each other. Copied side by side into one image,
## its rows then hold each pixel's channels of every picture, which is the order the network reads: no loop over pixels.

## What the pictures hold for each pixel.
enum RLPictureColor {
	## Red, green and blue: three numbers.
	RGB,
	## How bright the pixel is: one number.
	GRAYSCALE,
}

const CHANNELS: Dictionary[RLPictureColor, int] = {RLPictureColor.RGB: 3, RLPictureColor.GRAYSCALE: 1}
## The image format a person sees them in.
const SHOWN_FORMATS: Dictionary[RLPictureColor, Image.Format] = {
	RLPictureColor.RGB: Image.FORMAT_RGB8,
	RLPictureColor.GRAYSCALE: Image.FORMAT_L8,
}
## The image format that holds those channels as numbers from 0 to 1.
const FORMATS: Dictionary[RLPictureColor, Image.Format] = {
	RLPictureColor.RGB: Image.FORMAT_RGBF,
	RLPictureColor.GRAYSCALE: Image.FORMAT_RF,
}

var key: RLObservationKey
var _size: Vector2i
var _color: RLPictureColor
var _count: int
var _pictures: Array[Image] = []


func _init(size: Vector2i, color: RLPictureColor, count: int) -> void:
	_size = size
	_color = color
	_count = count
	key = key_for(size, color, count)


static func key_for(size: Vector2i, color: RLPictureColor, count: int) -> RLObservationKey:
	return RLObservationKey.image(&"picture", size.y, size.x, CHANNELS[color] * count)


func is_for(size: Vector2i, color: RLPictureColor, count: int) -> bool:
	return size == _size and color == _color and count == _count


## A new episode: its first picture takes every place.
func clear() -> void:
	_pictures.clear()


func add(picture: Image) -> void:
	if _color == RLPictureColor.GRAYSCALE:
		picture.convert(Image.FORMAT_L8)
	picture.convert(FORMATS[_color])
	var column := Image.create_from_data(1, _size.x * _size.y, false, FORMATS[_color], picture.get_data())
	if _pictures.is_empty():
		_pictures.resize(_count)
		_pictures.fill(column)
		return
	_pictures.remove_at(0)
	_pictures.append(column)


## The last picture as an image to show; null when there is none.
func newest() -> Image:
	if _pictures.is_empty():
		return null
	var picture := Image.create_from_data(_size.x, _size.y, false, FORMATS[_color], _pictures[-1].get_data())
	picture.convert(SHOWN_FORMATS[_color])
	return picture


## Every pixel's numbers, row by row.
func values() -> PackedFloat32Array:
	if _count == 1:
		return _pictures[0].get_data().to_float32_array()
	var stacked := Image.create_empty(_count, _size.x * _size.y, false, FORMATS[_color])
	var column := Rect2i(0, 0, 1, _size.x * _size.y)
	for i in _count:
		stacked.blit_rect(_pictures[i], column, Vector2i(i, 0))
	return stacked.get_data().to_float32_array()
