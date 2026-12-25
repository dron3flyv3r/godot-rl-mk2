@tool
extends PanelContainer
## A titled box of text lines drawn on the editor's darker panel colour: what an Inspector section says about the
## object around the properties ("In this scene", "What the agents send"). set_lines() changes only the lines that
## differ, so a section may call it on every update. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

enum RLTone { NORMAL, DIM, MONO, SUCCESS, WARNING, ERROR }


class RLLine:
	extends RefCounted
	var text := ""
	var tone := RLTone.NORMAL

	static func of(text_: String, tone_ := RLTone.NORMAL) -> RLLine:
		var line := RLLine.new()
		line.text = text_
		line.tone = tone_
		return line


var title := "":
	set(value):
		title = value
		if _title != null:
			_title.text = value
			_title.visible = not value.is_empty()

## Whether a long line goes on below. A window that opens as small as its content needs it off: a line that wraps does
## not know its height before it has a width.
var wraps := true

var _title: Label
var _body: VBoxContainer
var _lines: Array[RLLine] = []
var _background := StyleBoxFlat.new()


func _init(title_ := "") -> void:
	var column := VBoxContainer.new()
	add_child(column)
	_title = Label.new()
	column.add_child(_title)
	_body = VBoxContainer.new()
	column.add_child(_body)
	title = title_


## Shows `lines`, changing only the rows that differ from the ones shown.
func set_lines(lines: Array[RLLine]) -> void:
	for i in lines.size():
		if i >= _lines.size():
			_body.add_child(_make_label())
		var label := _body.get_child(i) as Label
		if i >= _lines.size() or _lines[i].text != lines[i].text:
			label.text = lines[i].text
		if i >= _lines.size() or _lines[i].tone != lines[i].tone:
			_style(label, lines[i].tone)
	while _body.get_child_count() > lines.size():
		var surplus := _body.get_child(_body.get_child_count() - 1)
		_body.remove_child(surplus)
		surplus.queue_free()
	_lines = lines.duplicate()


func line_texts() -> PackedStringArray:
	var texts := PackedStringArray()
	for line in _lines:
		texts.append(line.text)
	return texts


func line_label(index: int) -> Label:
	return _body.get_child(index) as Label


func title_label() -> Label:
	return _title


func _make_label() -> Label:
	var label := Label.new()
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART if wraps else TextServer.AUTOWRAP_OFF
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	return label


func _style(label: Label, tone: RLTone) -> void:
	label.remove_theme_color_override(&"font_color")
	label.remove_theme_font_override(&"font")
	if not is_inside_tree():
		return
	match tone:
		RLTone.DIM:
			label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		RLTone.MONO:
			label.add_theme_font_override(&"font", RLTheme.mono_font(self))
		RLTone.SUCCESS:
			label.add_theme_color_override(&"font_color", RLTheme.success(self))
		RLTone.WARNING:
			label.add_theme_color_override(&"font_color", RLTheme.warning(self))
		RLTone.ERROR:
			label.add_theme_color_override(&"font_color", RLTheme.error(self))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_ENTER_TREE:
		_update_background()
		if get_theme_stylebox(&"panel") != _background:
			add_theme_stylebox_override(&"panel", _background)
		for i in _lines.size():
			_style(_body.get_child(i) as Label, _lines[i].tone)


## A stylebox announces every change, and the override's change is a theme change: set only what differs.
func _update_background() -> void:
	var color := RLTheme.color(self, &"dark_color_2")
	var radius := get_theme_constant(&"corner_radius", &"Button")
	var margin := float(get_theme_constant(&"separation", &"BoxContainer") + 4)
	if _background.bg_color != color:
		_background.bg_color = color
	if _background.corner_radius_top_left != radius:
		_background.set_corner_radius_all(radius)
	if _background.content_margin_left != margin:
		_background.set_content_margin_all(margin)
