@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## A sentence. One that is good news, a warning or a problem has the editor's colour and icon for it.

const TextResult := preload("res://addons/godot_rl/editor/tools/results/text_result.gd")
const ToneColor := preload("res://addons/godot_rl/editor/tools/results/tone_color.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const ICONS := {TextResult.RLTextTone.GOOD: &"StatusSuccess", TextResult.RLTextTone.WARNING: &"StatusWarning", TextResult.RLTextTone.PROBLEM: &"StatusError"}

var _tone := TextResult.RLTextTone.NORMAL
var _icon := TextureRect.new()
var _label := Label.new()


func _init() -> void:
	var row := HBoxContainer.new()
	add_child(row)
	_icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	_icon.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	row.add_child(_icon)
	_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_label.custom_minimum_size.x = 1.0
	_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(_label)


func _show_tree() -> void:
	_label.text = tree[TextResult.RLKeys.VALUE]
	_tone = tree[TextResult.RLKeys.TONE]
	_show_tone()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_show_tone()


func _show_tone() -> void:
	var color := ToneColor.of(self, _tone, RLTheme.text(self))
	if _label.get_theme_color(&"font_color") != color:
		_label.add_theme_color_override(&"font_color", color)
	_icon.texture = RLTheme.icon_or_null(self, ICONS.get(_tone, &""))
	_icon.visible = _icon.texture != null
	if _icon.visible:
		_icon.custom_minimum_size.y = get_theme_stylebox(&"normal", &"Label").get_minimum_size().y + RLTheme.line_height(self)


## Still easy to read when small.
func narrowest_em() -> float:
	return NARROWEST_EM * 0.5
