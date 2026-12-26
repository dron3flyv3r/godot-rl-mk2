@tool
extends PanelContainer
## A section's title bar, drawn like the Inspector's category rows (the editor's EditorInspectorCategory style): the
## title, an optional editor icon before it, an optional hint after it and optional tools (a menu button) at its end. The hint never widens the header: it ends in
## an ellipsis when there is no room, and its tooltip holds all of it. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

var title := "":
	set(value):
		title = value
		if _title != null:
			_title.text = value
			if _title.clip_text:
				_title.tooltip_text = value
## An editor icon's name; empty for none.
var icon_name := &"":
	set(value):
		icon_name = value
		_update_icon()
## Dim text at the right end ("mean per episode, smoothed").
var hint := "":
	set(value):
		hint = value
		if _hint != null:
			_hint.text = value
			_hint.tooltip_text = value
			_hint.visible = not value.is_empty()

var _icon: TextureRect
var _title: Label
var _hint: Label


func _init(title_ := "") -> void:
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	add_child(row)
	_icon = TextureRect.new()
	_icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	_icon.visible = false
	row.add_child(_icon)
	_title = Label.new()
	_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	row.add_child(_title)
	_hint = Label.new()
	_hint.visible = false
	_hint.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_hint.clip_text = true
	_hint.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_hint.mouse_filter = Control.MOUSE_FILTER_PASS
	row.add_child(_hint)
	title = title_


func title_label() -> Label:
	return _title


func hint_label() -> Label:
	return _hint


## The title fills the header and ends in an ellipsis where the room ends; its tooltip holds all of it.
func trim_title() -> void:
	_title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_title.clip_text = true
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_title.mouse_filter = Control.MOUSE_FILTER_PASS
	_title.tooltip_text = title


## Puts `tool` (a menu button) at the header's right end.
func add_tool(tool: Control) -> void:
	_title.get_parent().add_child(tool)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var background := get_theme_stylebox(&"bg", &"EditorInspectorCategory")
		if get_theme_stylebox(&"panel") != background:   # an override of its own sends another theme change
			add_theme_stylebox_override(&"panel", background)
		_title.add_theme_font_override(&"font", RLTheme.bold_font(self))
		_hint.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		_update_icon()


func _update_icon() -> void:
	if _icon == null:
		return
	_icon.visible = not icon_name.is_empty()
	if _icon.visible and is_inside_tree():
		_icon.texture = RLTheme.icon(self, icon_name)
