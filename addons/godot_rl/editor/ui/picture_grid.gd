@tool
extends "res://addons/godot_rl/editor/ui/pick_area.gd"
## Small pictures beside each other in one line, or in as many as they need, each with a label and optionally a value and a bar.
## Preloaded, no class_name.

const RLPixelPicture := preload("res://addons/godot_rl/editor/ui/pixel_picture.gd")
const RLColorScale := preload("res://addons/godot_rl/editor/ui/chart/color_scale.gd")
const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")

## In text lines: how wide a picture is in one line and in a grid, and how tall at most as a share of that.
const ROW_PICTURE_LINES := 5.0
const GRID_PICTURE_LINES := 6.2
const TALLEST_SHARE := 1.5
const FRAME_LINES := 0.2
const GAP_LINES := 0.3
const TEXT_LINES := 1.2
const BAR_LINES := 0.22

## In as many lines as they need, else in one.
var wraps := false

var _pictures: Array[RLPixelPicture] = []
var _labels := PackedStringArray()
## How each value reads; empty for one without.
var _texts := PackedStringArray()
## How long each bar is, from 0 to 1; empty without bars.
var _shares := PackedFloat32Array()
var _has_text := false


func _init() -> void:
	super()
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST


## A picture that is the same as the one before at its place keeps its texture.
func show_pictures(shown: Array[RLPixelPicture], labels: PackedStringArray, texts: PackedStringArray, shares: PackedFloat32Array) -> void:
	var is_same_shape := shown.size() == _pictures.size() and shares.is_empty() == _shares.is_empty()
	for i in shown.size():
		if i < _pictures.size() and _pictures[i].looks_like(shown[i]):
			shown[i] = _pictures[i]
		else:
			is_same_shape = is_same_shape and shown[i].size == _pictures[i].size
	if is_same_shape and shown == _pictures and labels == _labels and texts == _texts and shares == _shares:
		return
	_pictures = shown
	_labels = labels
	_texts = texts
	_shares = shares
	var has_text := labels.count("") < labels.size() or texts.count("") < texts.size()
	if is_same_shape and has_text == _has_text:
		queue_redraw()
	else:
		_has_text = has_text
		_items_changed()


func pictures() -> Array[RLPixelPicture]:
	return _pictures


func item_text(index: int) -> String:
	return ": ".join([_labels[index], _texts[index]].filter(func(text: String) -> bool: return not text.is_empty()))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		for one in _pictures:
			one.forget_colors()


func _lay_out(width: float) -> Vector2:
	_rects.clear()
	if _pictures.is_empty():
		return Vector2.ZERO
	var line := RLTheme.line_height(self)
	var cell := (_picture_box() + Vector2.ONE * 2.0 * line * FRAME_LINES + Vector2(0.0, line * (TEXT_LINES if _has_text else 0.0))
			+ Vector2(0.0, line * 2.0 * BAR_LINES if not _shares.is_empty() else 0.0)).ceil()
	var step := cell + Vector2.ONE * ceilf(line * GAP_LINES)
	_a_line = clampi(floori((width + step.x - cell.x) / step.x), 1, _pictures.size()) if wraps else _pictures.size()
	for i in _pictures.size():
		@warning_ignore("integer_division")
		_rects.append(Rect2(Vector2(i % _a_line, i / _a_line) * step, cell))
	return Vector2(cell.x if wraps else _rects.back().end.x, _rects.back().end.y)


## The room of one picture: as tall as the tallest needs.
func _picture_box() -> Vector2:
	var width := RLTheme.line_height(self, GRID_PICTURE_LINES if wraps else ROW_PICTURE_LINES)
	var height := 0.0
	for one in _pictures:
		height = maxf(height, width * one.size.y / one.size.x)
	return Vector2(width, minf(height, width * TALLEST_SHARE))


func _draw_item(index: int, rect: Rect2) -> void:
	var line := RLTheme.line_height(self)
	var ink := _draw_frame(index, rect)
	var room := Rect2(rect.position + Vector2.ONE * line * FRAME_LINES, _picture_box())
	var size_ := _pictures[index].fitted(room.size)
	_pictures[index].draw(self, Rect2((room.position + (room.size - size_) * 0.5).round(), size_.round()))
	var top := room.end.y + line * (TEXT_LINES - 1.0)
	_draw_text(index, Vector2(room.position.x, top), room.size.x, ink)
	if not _shares.is_empty():
		draw_rect(bar_rect(index, 1.0), RLTheme.field(self))
		draw_rect(bar_rect(index, _shares[index]), bar_color(index))


## The room of an item's bar, or `share` of it.
func bar_rect(index: int, share: float) -> Rect2:
	var line := RLTheme.line_height(self)
	var rect := _rects[index]
	return Rect2(rect.position.x + line * FRAME_LINES, rect.end.y - line * (FRAME_LINES + BAR_LINES), _picture_box().x * share, line * BAR_LINES)


## The accent and the bars are the same colour in many themes, so on a frame of the accent a bar is drawn as text is.
func bar_color(index: int) -> Color:
	return RLTheme.text(self) if _is_on_accent(index) else RLTheme.run(self, 0)


func _is_on_accent(index: int) -> bool:
	return index == chosen and not _pictures[index].has_values()


## Marks the chosen item and the one under the mouse, and gives the colour its text is read in. The accent is a colour of the numbers
## too, so pictures of numbers are marked as a pressed button is.
func _draw_frame(index: int, rect: Rect2) -> Color:
	if _is_on_accent(index):
		draw_rect(rect, RLTheme.accent(self))
		return RLColorScale.readable_on(RLTheme.accent(self), PackedColorArray([RLTheme.text(self), RLTheme.field(self)]))
	if index == chosen or is_hovered(index):
		draw_style_box(get_theme_stylebox(&"pressed" if index == chosen else &"hover", &"Button"), rect)
	return RLTheme.text(self)


## The label left and the value right, or the only one of them in the middle.
func _draw_text(index: int, at: Vector2, width: float, ink: Color) -> void:
	var value := _texts[index]
	var label := _labels[index]
	if value.is_empty() or label.is_empty():
		var only := ChartText.fitted(self, label + value, width)
		ChartText.draw(self, at + Vector2((width - ChartText.width(self, only)) * 0.5, 0.0), only, ink)
		return
	var value_width := ChartText.width(self, value)
	ChartText.draw(self, at + Vector2(width - value_width, 0.0), value, ink)
	ChartText.draw(self, at, ChartText.fitted(self, label, width - value_width - RLTheme.line_height(self, GAP_LINES)), ink)
