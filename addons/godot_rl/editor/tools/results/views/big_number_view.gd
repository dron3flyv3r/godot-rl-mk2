@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## One number written large, and beside it what it is made of.

const BigNumberResult := preload("res://addons/godot_rl/editor/tools/results/big_number_result.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")

const SIZE := 1.7
## A longer number is cut off, and whole in its tooltip.
const WIDEST_EM := 16.0

var number := Label.new()
var note := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)


func _init() -> void:
	var row := HBoxContainer.new()
	add_child(row)
	number.mouse_filter = Control.MOUSE_FILTER_PASS
	row.add_child(number)
	note.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(note)


func _show_tree() -> void:
	number.text = tree[BigNumberResult.RLKeys.VALUE]
	note.say(tree[BigNumberResult.RLKeys.NOTE])
	_fit()


func _fit() -> void:
	var widest := RLTheme.font_size(self) * WIDEST_EM
	var width := number.get_theme_font(&"font").get_string_size(number.text, HORIZONTAL_ALIGNMENT_LEFT, -1, number.get_theme_font_size(&"font_size")).x
	var is_long := width > widest
	number.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS if is_long else TextServer.OVERRUN_NO_TRIMMING
	number.custom_minimum_size.x = widest if is_long else 0.0
	number.tooltip_text = number.text if is_long else ""


func csv() -> String:
	return tree[BigNumberResult.RLKeys.VALUE]


## Still easy to read when small.
func narrowest_em() -> float:
	return NARROWEST_EM * 0.75


func _notification(what: int) -> void:
	if what != NOTIFICATION_THEME_CHANGED:
		return
	var large := roundi(RLTheme.font_size(self) * SIZE)
	if number.get_theme_font_size(&"font_size") != large:
		number.add_theme_font_size_override(&"font_size", large)
	if number.get_theme_font(&"font") != RLTheme.bold_font(self):
		number.add_theme_font_override(&"font", RLTheme.bold_font(self))
	_fit()
