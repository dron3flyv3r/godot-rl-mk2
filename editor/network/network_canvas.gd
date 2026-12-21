@tool
extends Control
## The network view's drawing: a NetworkLayout's boxes, open modules' frames and arrows, in the editor's theme. Inputs
## are pills, a closed module has a ▸ and opens on a click, an open module's header closes it, a layer the plugin added
## is dashed, a memory layer has a loop mark, the selected layer is drawn in the accent and the layer a problem names in
## the error colour. Drag to move the drawing, scroll to zoom; it starts at its own size (show_actual_size()), fit() shows
## all of it. A legend sits at the bottom. The
## texts are shaped once per layout or theme, so drawing makes nothing new. Preloaded, no class_name.

signal node_clicked(node: NetworkNode)
## A closed module was clicked (open it) or an open module's header (close it).
signal group_clicked(group: ModuleGroup)
## The editor's font size changed: a layout made before has the old sizes.
signal metrics_changed()

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const NetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const NetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const ModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")
const NetworkLayout := preload("res://addons/godot_rl/editor/network/network_layout.gd")
const LayoutBox := preload("res://addons/godot_rl/editor/network/layout_box.gd")
const LayoutFrame := preload("res://addons/godot_rl/editor/network/layout_frame.gd")
const LayoutMetrics := preload("res://addons/godot_rl/editor/network/layout_metrics.gd")
const NetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")

const ZOOM_MIN := 0.2
const ZOOM_MAX := 2.0
const ZOOM_STEP := 1.15
## In font sizes.
const PADDING_EM := 0.8
const ICON_EM := 0.9
const DASH_EM := 0.35
const ARROW_EM := 0.4
const LINE_WIDTH_EM := 0.11
const LEGEND_GAP_EM := 1.3
const SWATCH_EM := Vector2(1.3, 0.75)
## How much of the accent tints the selected box, and how much lighter a module box is than a layer box.
const SELECTED_TINT := 0.18
const MODULE_LIGHTEN := 0.05
const DIM_LINE_DARKEN := 0.35

const LEGEND: Array[String] = ["input", "module, click to open", "added by the plugin", "memory, kept between decisions"]
enum Swatch { INPUT, MODULE, ADDED, MEMORY }

var layout: NetworkLayout
var document: NetworkDocument
var selected: NetworkNode
## The layer a problem names; drawn in the error colour.
var marked: NetworkNode
var zoom := 1.0
var offset := Vector2.ZERO

var _metrics: LayoutMetrics
## LayoutBox or LayoutFrame -> [name TextLine, kind TextLine, detail TextLine]
var _texts := {}
var _legend: Array[TextLine] = []
var _arrow_heads: Array[PackedVector2Array] = []
var _dragging := false
var _colors := {}
var _boxes := {}


enum Tone { CANVAS, BOX, MODULE, INPUT, FRAME, LINE, DIM_LINE, TEXT, DIM_TEXT, ACCENT, ERROR, MEMORY }
enum Look { BOX, MODULE, INPUT, FRAME, SELECTED, ADDED }


func _init() -> void:
	clip_contents = true
	focus_mode = Control.FOCUS_CLICK
	mouse_filter = Control.MOUSE_FILTER_STOP


## The sizes the layout is made at: they follow the editor's font size.
func metrics() -> LayoutMetrics:
	if _metrics == null:
		_metrics = LayoutMetrics.for_font_size(RLTheme.font_size(self) if is_inside_tree() else 14)
	return _metrics


func show_layout(next: NetworkLayout, document_: NetworkDocument) -> void:
	layout = next
	document = document_
	_shape_texts()
	queue_redraw()


## The drawing at its own size, so its texts are the editor's sizes: its top at the top, centred across when it is
## narrower than the view, else its left edge at the left. Drag or zoom to see the rest; fit() shows all of it.
func show_actual_size() -> void:
	if layout == null or size.x <= 0.0:
		return
	zoom = 1.0
	offset = Vector2(maxf(roundf((size.x - layout.size.x) * 0.5), 0.0), 0.0)
	queue_redraw()


## Zooms so the whole drawing shows (never above its own size), its top at the top, centred across.
func fit() -> void:
	if layout == null or size.x <= 0.0 or size.y <= 0.0:
		return
	var room := size - Vector2(0.0, _legend_height())
	zoom = clampf(minf(room.x / layout.size.x, room.y / layout.size.y), ZOOM_MIN, 1.0)
	offset = Vector2(roundf((size.x - layout.size.x * zoom) * 0.5), 0.0)
	queue_redraw()


## Where a point of the drawing is on the control.
func screen_point(point: Vector2) -> Vector2:
	return offset + point * zoom


func drawing_point(at: Vector2) -> Vector2:
	return (at - offset) / zoom


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var before := _metrics.font_size if _metrics != null else -1
		_metrics = null
		_restyle()
		_shape_texts()
		if metrics().font_size != before:
			metrics_changed.emit()


func _restyle() -> void:
	if not is_inside_tree():
		return
	var base := RLTheme.color(self, &"base_color")
	var field := RLTheme.field(self)
	var accent := RLTheme.accent(self)
	_colors = {
		Tone.CANVAS: field, Tone.BOX: base, Tone.MODULE: base.lightened(MODULE_LIGHTEN), Tone.INPUT: field.darkened(0.2),
		Tone.FRAME: field.lerp(base, 0.5), Tone.LINE: RLTheme.grid(self), Tone.DIM_LINE: RLTheme.dim_text(self).darkened(DIM_LINE_DARKEN),
		Tone.TEXT: RLTheme.text(self), Tone.DIM_TEXT: RLTheme.dim_text(self), Tone.ACCENT: accent,
		Tone.ERROR: RLTheme.error(self), Tone.MEMORY: RLTheme.memory(self),
	}
	var height := metrics().box_size.y
	var radius := roundi(metrics().font_size * 0.3)
	_boxes = {
		Look.BOX: _box_style(_colors[Tone.BOX], _colors[Tone.LINE], radius),
		Look.MODULE: _box_style(_colors[Tone.MODULE], _colors[Tone.LINE], radius),
		Look.INPUT: _box_style(_colors[Tone.INPUT], _colors[Tone.LINE], roundi(height * 0.5)),
		Look.FRAME: _box_style(_colors[Tone.FRAME], Color.TRANSPARENT, radius * 2),
		Look.SELECTED: _box_style(base.lerp(accent, SELECTED_TINT), accent, radius),
		Look.ADDED: _box_style(_colors[Tone.BOX], Color.TRANSPARENT, radius),
	}
	queue_redraw()


static func _box_style(fill: Color, border: Color, radius: int) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = fill
	box.border_color = border
	box.set_border_width_all(1 if border.a > 0.0 else 0)
	box.set_corner_radius_all(radius)
	box.anti_aliasing = true
	return box


func _shape_texts() -> void:
	_texts.clear()
	_arrow_heads.clear()
	if not is_inside_tree():
		return
	if _colors.is_empty():
		_restyle()
	var m := metrics()
	_legend.clear()
	for words in LEGEND:
		_legend.append(_line(words, RLTheme.font(self), m.name_font_size, -1.0))
	if layout == null:
		return
	var room := m.box_size.x - m.font_size * (PADDING_EM * 2.0)
	for box in layout.boxes:
		_texts[box] = _lines(words_of(box), room - (_icon_room() if _has_icon(box) else 0.0))
	for frame in layout.frames:
		var words: NetworkWords.BoxWords = NetworkWords.of_group(frame.group, document)
		var source := frame.group.source_node()
		words.kind = words.kind if source == null else words.kind + NetworkWords.SEPARATOR + NetworkWords.source(source.source_file, source.source_line)
		words.detail = ""
		_texts[frame] = _lines(words, frame.rect.size.x - _icon_room() - m.font_size * PADDING_EM * 2.0)
	for edge in layout.edges:
		_arrow_heads.append(_arrow_head(edge))


func _lines(words: NetworkWords.BoxWords, room: float) -> Array[TextLine]:
	var m := metrics()
	var title := _line(words.name, RLTheme.bold_font(self), m.name_font_size, room)
	var kind_room := room - title.get_size().x
	var kind := _line(NetworkWords.SEPARATOR + words.kind if not words.kind.is_empty() else "", RLTheme.font(self), m.name_font_size,
			maxf(kind_room, 0.0))
	return [title, kind, _line(words.detail, RLTheme.font(self), m.detail_font_size, room)]


func _line(text: String, font: Font, font_size: int, width: float) -> TextLine:
	var line := TextLine.new()
	line.add_string(text, font, font_size)
	if width >= 0.0:
		line.width = width
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	return line


func _arrow_head(edge: PackedVector2Array) -> PackedVector2Array:
	var tip := edge[edge.size() - 1]
	var direction := (tip - edge[edge.size() - 2]).normalized()
	var length := metrics().font_size * ARROW_EM
	var back := tip - direction * length
	var side := Vector2(-direction.y, direction.x) * length * 0.55
	return PackedVector2Array([tip, back + side, back - side])


func _draw() -> void:
	if _colors.is_empty():
		return
	draw_rect(Rect2(Vector2.ZERO, size), _colors[Tone.CANVAS])
	if layout == null:
		return
	draw_set_transform(offset, 0.0, Vector2(zoom, zoom))
	for frame in layout.frames:
		_draw_frame(frame)
	var line_width := metrics().font_size * LINE_WIDTH_EM
	for i in layout.edges.size():
		draw_polyline(layout.edges[i], _colors[Tone.DIM_LINE], line_width, true)
		if i < _arrow_heads.size():
			draw_colored_polygon(_arrow_heads[i], _colors[Tone.DIM_LINE])
	for box in layout.boxes:
		_draw_box(box)
	draw_set_transform(Vector2.ZERO)
	_draw_legend()


func _draw_frame(frame: LayoutFrame) -> void:
	draw_style_box(_boxes[Look.FRAME], frame.rect)
	_draw_dashed_rect(frame.rect, _colors[Tone.LINE])
	var m := metrics()
	var header := frame.header_rect()
	var at := header.position + Vector2(m.font_size * PADDING_EM, 0.0)
	_draw_chevron(at + Vector2(m.font_size * 0.3, header.size.y * 0.5), true)
	var lines: Array = _texts.get(frame, [])
	if lines.is_empty():
		return
	var text_at := at + Vector2(_icon_room(), (header.size.y - (lines[0] as TextLine).get_size().y) * 0.5)
	(lines[0] as TextLine).draw(get_canvas_item(), text_at, _colors[Tone.TEXT])
	(lines[1] as TextLine).draw(get_canvas_item(), text_at + Vector2((lines[0] as TextLine).get_size().x, 0.0), _colors[Tone.DIM_TEXT])


func _draw_box(box: LayoutBox) -> void:
	var node := box.node()
	draw_style_box(_boxes[look_of(box)], box.rect)
	if is_dashed(box):
		_draw_dashed_rect(box.rect, _colors[Tone.DIM_LINE])
	if node != null and node == marked:
		draw_rect(box.rect, _colors[Tone.ERROR], false, metrics().font_size * LINE_WIDTH_EM * 1.5)
	var m := metrics()
	var at := box.rect.position + Vector2(m.font_size * PADDING_EM, 0.0)
	if box.is_group():
		_draw_chevron(at + Vector2(m.font_size * 0.3, box.rect.size.y * 0.5), false)
		at.x += _icon_room()
	elif has_loop(box):
		_draw_loop(at + Vector2(m.font_size * ICON_EM * 0.5, box.rect.size.y * 0.5), m.font_size * ICON_EM * 0.42)
		at.x += _icon_room()
	var lines: Array = _texts.get(box, [])
	if lines.is_empty():
		return
	var title: TextLine = lines[0]
	var detail: TextLine = lines[2]
	var text_height := title.get_size().y + detail.get_size().y
	var top := box.rect.position.y + (box.rect.size.y - text_height) * 0.5
	title.draw(get_canvas_item(), Vector2(at.x, top), _colors[Tone.TEXT])
	(lines[1] as TextLine).draw(get_canvas_item(), Vector2(at.x + title.get_size().x, top), _colors[Tone.TEXT])
	detail.draw(get_canvas_item(), Vector2(at.x, top + title.get_size().y), _colors[Tone.DIM_TEXT])


## What `box` says: its name, kind and the line under them.
func words_of(box: LayoutBox) -> NetworkWords.BoxWords:
	return NetworkWords.of_group(box.group(), document) if box.is_group() else NetworkWords.of_node(box.node(), box.label(), document)


## How `box` is drawn: a pill for an input, the module look for a closed module, the accent for the selected layer, no
## border of its own (then dashed) for what the plugin added.
func look_of(box: LayoutBox) -> Look:
	if box.node() != null and box.node() == selected:
		return Look.SELECTED
	if _is_added(box):
		return Look.ADDED
	if box.is_group():
		return Look.MODULE
	return Look.INPUT if box.node().is_input() else Look.BOX


## Added by the plugin (a head, the preprocessing) and not selected: a dashed border.
func is_dashed(box: LayoutBox) -> bool:
	return look_of(box) == Look.ADDED


## A memory layer: a loop mark before its name.
func has_loop(box: LayoutBox) -> bool:
	return not box.is_group() and box.node().is_memory()


func _draw_legend() -> void:
	if _legend.is_empty():
		return
	var m := metrics()
	var height := _legend_height()
	var top := size.y - height
	draw_rect(Rect2(0.0, top, size.x, height), _colors[Tone.CANVAS])
	var x := m.font_size * PADDING_EM * 2.0
	var middle := top + height * 0.5
	for i in _legend.size():
		var swatch := Rect2(Vector2(x, middle - m.font_size * SWATCH_EM.y * 0.5), m.font_size * SWATCH_EM)
		_draw_swatch(i, swatch)
		x += swatch.size.x + m.font_size * 0.4
		_legend[i].draw(get_canvas_item(), Vector2(x, middle - _legend[i].get_size().y * 0.5), _colors[Tone.DIM_TEXT])
		x += _legend[i].get_size().x + m.font_size * LEGEND_GAP_EM


func _draw_swatch(kind: int, rect: Rect2) -> void:
	match kind:
		Swatch.INPUT:
			var pill: StyleBoxFlat = _boxes[Look.INPUT]
			draw_rect(rect, pill.bg_color)
			draw_rect(rect, pill.border_color, false)
		Swatch.MODULE:
			draw_rect(rect, _colors[Tone.MODULE])
			draw_rect(rect, _colors[Tone.LINE], false)
		Swatch.ADDED:
			_draw_dashed_rect(rect, _colors[Tone.DIM_LINE])
		Swatch.MEMORY:
			_draw_loop(rect.get_center(), rect.size.y * 0.6)


func _draw_dashed_rect(rect: Rect2, color: Color) -> void:
	var dash := metrics().font_size * DASH_EM
	var top_right := Vector2(rect.end.x, rect.position.y)
	var bottom_left := Vector2(rect.position.x, rect.end.y)
	draw_dashed_line(rect.position, top_right, color, 1.0, dash)
	draw_dashed_line(top_right, rect.end, color, 1.0, dash)
	draw_dashed_line(rect.end, bottom_left, color, 1.0, dash)
	draw_dashed_line(bottom_left, rect.position, color, 1.0, dash)


func _draw_chevron(center: Vector2, open: bool) -> void:
	var half := metrics().font_size * 0.22
	var color: Color = _colors[Tone.TEXT]
	var width := metrics().font_size * LINE_WIDTH_EM
	if open:
		draw_line(center + Vector2(-half, -half * 0.5), center + Vector2(0.0, half * 0.5), color, width, true)
		draw_line(center + Vector2(0.0, half * 0.5), center + Vector2(half, -half * 0.5), color, width, true)
	else:
		draw_line(center + Vector2(-half * 0.5, -half), center + Vector2(half * 0.5, 0.0), color, width, true)
		draw_line(center + Vector2(half * 0.5, 0.0), center + Vector2(-half * 0.5, half), color, width, true)


## A loop with an arrow at its end: state carried from one decision to the next.
func _draw_loop(center: Vector2, radius: float) -> void:
	var color: Color = _colors[Tone.MEMORY]
	var width := metrics().font_size * LINE_WIDTH_EM
	draw_arc(center, radius, -PI * 0.35, PI * 1.55, 24, color, width, true)
	var end := center + Vector2.from_angle(-PI * 0.35) * radius
	draw_line(end, end + Vector2(0.0, -radius * 0.7), color, width, true)
	draw_line(end, end + Vector2(-radius * 0.7, 0.0), color, width, true)


func _legend_height() -> float:
	return metrics().font_size * 2.4


func _icon_room() -> float:
	return metrics().font_size * (ICON_EM + 0.4)


func _has_icon(box: LayoutBox) -> bool:
	return box.is_group() or has_loop(box)


static func _is_added(box: LayoutBox) -> bool:
	return box.group().is_added() if box.is_group() else box.node().is_added()


func _gui_input(event: InputEvent) -> void:
	var button := event as InputEventMouseButton
	if button != null:
		match button.button_index:
			MOUSE_BUTTON_LEFT:
				if button.pressed:
					_press(button.position)
				else:
					_dragging = false
			MOUSE_BUTTON_MIDDLE:
				_dragging = button.pressed
			MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN:
				if button.pressed:
					_zoom_at(button.position, ZOOM_STEP if button.button_index == MOUSE_BUTTON_WHEEL_UP else 1.0 / ZOOM_STEP)
					accept_event()
		return
	var motion := event as InputEventMouseMotion
	if motion != null and _dragging:
		offset += motion.relative
		queue_redraw()
		accept_event()


func _press(at: Vector2) -> void:
	if layout == null:
		return
	var point := drawing_point(at)
	var box := layout.box_at(point)
	if box != null:
		if box.is_group():
			group_clicked.emit(box.group())
		else:
			node_clicked.emit(box.node())
		accept_event()
		return
	var frame := layout.frame_at(point)
	if frame != null:
		group_clicked.emit(frame.group)
		accept_event()
		return
	_dragging = true


func _zoom_at(at: Vector2, factor: float) -> void:
	var point := drawing_point(at)
	zoom = clampf(zoom * factor, ZOOM_MIN, ZOOM_MAX)
	offset = at - point * zoom
	queue_redraw()


func _get_tooltip(at: Vector2) -> String:
	if layout == null:
		return ""
	var box := layout.box_at(drawing_point(at))
	return words_of(box).whole() if box != null else ""
